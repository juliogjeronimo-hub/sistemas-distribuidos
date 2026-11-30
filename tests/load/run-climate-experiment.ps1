param(
    [ValidateSet('resilient', 'none')][string]$Mode = 'resilient',
    [string]$OutDir = "$PSScriptRoot\results"
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\..\.."
$deploy = Join-Path $root 'deploy'
$compose = @('compose', '--profile', 'dev', '-f', 'docker-compose.yml', '-f', 'docker-compose.override.yml', '-f', 'docker-compose.services.yml')
New-Item -ItemType Directory -Force $OutDir | Out-Null
$out = Join-Path $OutDir $Mode
New-Item -ItemType Directory -Force $out | Out-Null

$env:INFLUX_RESILIENCE_ENABLED = if ($Mode -eq 'none') { 'false' } else { 'true' }
Push-Location $deploy
docker @compose up -d --build --force-recreate --no-deps climate
Pop-Location

for ($i = 0; $i -lt 40; $i++) {
    $status = docker inspect -f '{{.State.Health.Status}}' agrolens-climate
    if ($status -eq 'healthy') { break }
    Start-Sleep 3
}
if ($status -ne 'healthy') { throw "climate not healthy: $status" }

function Get-UserToken($user, $pass) {
    $kc = 'http://localhost:8180/realms/agrolens/protocol/openid-connect'
    $redirect = 'http://localhost:5000/app/'
    $bytes = New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $verifier = [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
    $sha = [Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::ASCII.GetBytes($verifier))
    $challenge = [Convert]::ToBase64String($sha).TrimEnd('=').Replace('+', '-').Replace('/', '_')
    $jar = Join-Path $env:TEMP "kc-$user.jar"
    if (Test-Path $jar) { [IO.File]::Delete($jar) }
    $scope = [uri]::EscapeDataString('openid climate.read')
    $authUrl = "$kc/auth?client_id=agrolens-web&response_type=code&scope=$scope&redirect_uri=$([uri]::EscapeDataString($redirect))&code_challenge=$challenge&code_challenge_method=S256"
    $html = curl.exe -s -c $jar -b $jar $authUrl
    $action = [Net.WebUtility]::HtmlDecode([regex]::Match(($html -join "`n"), 'action="([^"]+)"').Groups[1].Value)
    $headers = curl.exe -s -i -c $jar -b $jar -X POST --data-urlencode "username=$user" --data-urlencode "password=$pass" $action
    $loc = [regex]::Match(($headers -join "`n"), '(?im)^location:\s*(\S+)').Groups[1].Value
    $code = [regex]::Match($loc, 'code=([^&\s]+)').Groups[1].Value
    $resp = curl.exe -s -X POST -d "grant_type=authorization_code&client_id=agrolens-web&code=$code&redirect_uri=$redirect&code_verifier=$verifier" "$kc/token"
    return ($resp | ConvertFrom-Json).access_token
}

$token = Get-UserToken 'alice' 'alice123'

$to = (Get-Date).ToUniversalTime()
$from = $to.AddDays(-30)
$fromText = $from.ToString('yyyy-MM-ddTHH:mm:ssZ')
$toText = $to.ToString('yyyy-MM-ddTHH:mm:ssZ')

$warm = curl.exe -s -o NUL -w '%{http_code}' -H "Authorization: Bearer $token" "http://localhost:5000/climate/v1/temperatures?from=$fromText&to=$toText"
"warmup status: $warm" | Tee-Object -FilePath (Join-Path $out 'warmup.txt')
if ($warm -ne '200') { throw "warmup failed: $warm" }

$k6 = Start-Process -FilePath docker -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $out 'k6.log') -ArgumentList @(
    'run', '--rm', '-v', "${out}:/out", '-v', "$PSScriptRoot\climate-influx-failure.js:/script.js:ro",
    '-e', 'BASE_URL=http://host.docker.internal:5000', '-e', "TOKEN=$token", '-e', "FROM=$fromText", '-e', "TO=$toText",
    'grafana/k6', 'run', '/script.js')

Start-Sleep 60
(Get-Date).ToUniversalTime().ToString('o') | Out-File (Join-Path $out 'pause.txt')
docker pause agrolens-influxdb
Start-Sleep 30
docker unpause agrolens-influxdb
(Get-Date).ToUniversalTime().ToString('o') | Out-File (Join-Path $out 'unpause.txt')

$k6.WaitForExit()
docker logs agrolens-climate --tail 60 *> (Join-Path $out 'climate.log')
'done' | Out-File (Join-Path $out 'done.txt')
