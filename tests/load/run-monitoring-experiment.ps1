param(
    [ValidateSet('sequential', 'parallel', 'fault')][string]$Mode = 'parallel',
    [int]$Photos = 20,
    [string]$OutDir = "$PSScriptRoot\results\monitoring"
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\..\.."
$deploy = Join-Path $root 'deploy'
$compose = @('compose', '--profile', 'dev', '-f', 'docker-compose.yml', '-f', 'docker-compose.override.yml', '-f', 'docker-compose.services.yml')
$gateway = 'http://localhost:5000'
$out = Join-Path $OutDir $Mode
New-Item -ItemType Directory -Force $out | Out-Null

$env:MONITORING_PARALLEL_FETCH = if ($Mode -eq 'sequential') { 'false' } else { 'true' }
Push-Location $deploy
docker @compose up -d --force-recreate --no-deps monitoring
Pop-Location

for ($i = 0; $i -lt 40; $i++) {
    $status = docker inspect -f '{{.State.Health.Status}}' agrolens-monitoring
    if ($status -eq 'healthy') { break }
    Start-Sleep 3
}
if ($status -ne 'healthy') { throw "monitoring not healthy: $status" }
docker exec agrolens-monitoring printenv Monitoring:ParallelFetch *> (Join-Path $out 'parallel-fetch.txt')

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
    $scope = [uri]::EscapeDataString('openid')
    $authUrl = "$kc/auth?client_id=agrolens-web&response_type=code&scope=$scope&redirect_uri=$([uri]::EscapeDataString($redirect))&code_challenge=$challenge&code_challenge_method=S256"
    $html = curl.exe -s -c $jar -b $jar $authUrl
    $action = [Net.WebUtility]::HtmlDecode([regex]::Match(($html -join "`n"), 'action="([^"]+)"').Groups[1].Value)
    $headers = curl.exe -s -i -c $jar -b $jar -X POST --data-urlencode "username=$user" --data-urlencode "password=$pass" $action
    $loc = [regex]::Match(($headers -join "`n"), '(?im)^location:\s*(\S+)').Groups[1].Value
    $code = [regex]::Match($loc, 'code=([^&\s]+)').Groups[1].Value
    $resp = curl.exe -s -X POST -d "grant_type=authorization_code&client_id=agrolens-web&code=$code&redirect_uri=$redirect&code_verifier=$verifier" "$kc/token"
    return ($resp | ConvertFrom-Json).access_token
}

# The window is the last day of the synthetic InfluxDB sample, so it always has 144 readings.
$sample = Get-Content (Join-Path $deploy 'influxdb\sample\temperatures.lp') -Tail 1
$to = [DateTimeOffset]::FromUnixTimeSeconds([long]$sample.Split(' ')[-1] / 1000000000)
$from = $to.AddDays(-1)
$fromText = $from.ToString('yyyy-MM-ddTHH:mm:ssZ')
$toText = $to.ToString('yyyy-MM-ddTHH:mm:ssZ')
"from=$fromText to=$toText" | Out-File (Join-Path $out 'window.txt')

$alice = Get-UserToken 'alice' 'alice123'

function Get-WindowImages {
    $json = curl.exe -s -H "Authorization: Bearer $alice" "$gateway/images/v1/images?from=$fromText&to=$toText&pageSize=100"
    return ($json | ConvertFrom-Json)
}

$existing = Get-WindowImages
$missing = $Photos - $existing.totalCount
if ($missing -gt 0) {
    $bob = Get-UserToken 'bob' 'bob123'
    $fixtures = Get-ChildItem (Join-Path $root 'tests\fixtures') -Filter '*.jpg'
    $step = [TimeSpan]::FromTicks(($to - $from).Ticks / ($missing + 1))
    for ($n = 1; $n -le $missing; $n++) {
        $capturedAt = $from.Add([TimeSpan]::FromTicks($step.Ticks * $n)).AddSeconds(97).ToString('yyyy-MM-ddTHH:mm:ssZ')
        $file = $fixtures[($n - 1) % $fixtures.Count].FullName
        $code = curl.exe -s -o NUL -w '%{http_code}' -H "Authorization: Bearer $bob" -F "file=@$file;type=image/jpeg" -F "capturedAt=$capturedAt" "$gateway/images/v1/images"
        "upload $n capturedAt=$capturedAt status=$code" | Out-File -Append (Join-Path $out 'seed.txt')
        if ($code -ne '202') { throw "upload failed: $code" }
    }
}

for ($i = 0; $i -lt 60; $i++) {
    $page = Get-WindowImages
    $pending = @($page.items | Where-Object { $_.status -in 'Pending', 'Processing' }).Count
    if ($pending -eq 0) { break }
    Start-Sleep 3
}
"images in window: $($page.totalCount), pending: $pending" | Tee-Object -FilePath (Join-Path $out 'images.txt')

$warm = curl.exe -s -H "Authorization: Bearer $alice" "$gateway/monitoring/v1/timeline?from=$fromText&to=$toText" | ConvertFrom-Json
"warmup sources: climate=$($warm.sources.climate) images=$($warm.sources.images) temperatures=$($warm.temperatures.Count) images=$($warm.images.Count)" |
    Tee-Object -FilePath (Join-Path $out 'warmup.txt')
if ($warm.sources.climate -ne 'ok' -or $warm.sources.images -ne 'ok') { throw 'warmup failed' }

$k6Args = @(
    'run', '--rm', '-v', "${out}:/out", '-v', "$PSScriptRoot\monitoring-timeline.js:/script.js:ro",
    '-e', "BASE_URL=http://host.docker.internal:5000", '-e', "TOKEN=$alice", '-e', "FROM=$fromText", '-e', "TO=$toText")
if ($Mode -eq 'fault') { $k6Args += @('-e', 'FAULT_START_S=60', '-e', 'FAULT_END_S=90') }
$k6Args += @('grafana/k6', 'run', '/script.js')

docker stats --no-stream --format '{{.Name}} cpu={{.CPUPerc}} mem={{.MemUsage}}' *> (Join-Path $out 'stats-before.txt')

$k6 = Start-Process -FilePath docker -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $out 'k6.log') -ArgumentList $k6Args

if ($Mode -eq 'fault') {
    try {
        Start-Sleep 60
        (Get-Date).ToUniversalTime().ToString('o') | Out-File (Join-Path $out 'pause.txt')
        docker pause agrolens-climate
        Start-Sleep 30
    }
    finally {
        docker unpause agrolens-climate
        (Get-Date).ToUniversalTime().ToString('o') | Out-File (Join-Path $out 'unpause.txt')
    }
}

$k6.WaitForExit()
docker stats --no-stream --format '{{.Name}} cpu={{.CPUPerc}} mem={{.MemUsage}}' *> (Join-Path $out 'stats-after.txt')
docker logs agrolens-monitoring --tail 60 *> (Join-Path $out 'monitoring.log')
'done' | Out-File (Join-Path $out 'done.txt')
