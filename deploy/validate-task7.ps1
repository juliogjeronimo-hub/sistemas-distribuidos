$ErrorActionPreference = 'Continue'
$kc = 'http://localhost:8180/realms/agrolens/protocol/openid-connect'
$redirect = 'http://localhost:5000/app/'
$out = @()

function Get-UserToken($user, $pass) {
    $bytes = New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $verifier = [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
    $sha = [Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::ASCII.GetBytes($verifier))
    $challenge = [Convert]::ToBase64String($sha).TrimEnd('=').Replace('+', '-').Replace('/', '_')
    $jar = Join-Path $env:TEMP "kc-$user.jar"
    if (Test-Path $jar) { [IO.File]::Delete($jar) }
    $scope = [uri]::EscapeDataString('openid images.read images.write')
    $authUrl = "$kc/auth?client_id=agrolens-web&response_type=code&scope=$scope&redirect_uri=$([uri]::EscapeDataString($redirect))&code_challenge=$challenge&code_challenge_method=S256"
    $html = curl.exe -s -c $jar -b $jar $authUrl
    $m = [regex]::Match(($html -join "`n"), 'action="([^"]+)"')
    if (-not $m.Success) { return $null }
    $action = [Net.WebUtility]::HtmlDecode($m.Groups[1].Value)
    $headers = curl.exe -s -i -c $jar -b $jar -X POST --data-urlencode "username=$user" --data-urlencode "password=$pass" $action
    $loc = [regex]::Match(($headers -join "`n"), '(?im)^location:\s*(\S+)')
    if (-not $loc.Success) { return $null }
    $code = [regex]::Match($loc.Groups[1].Value, 'code=([^&\s]+)').Groups[1].Value
    $resp = curl.exe -s -X POST -d "grant_type=authorization_code&client_id=agrolens-web&code=$code&redirect_uri=$redirect&code_verifier=$verifier" "$kc/token"
    return ($resp | ConvertFrom-Json).access_token
}

function Status($url, $token) {
    if ($token) { return curl.exe -s -o NUL -w "%{http_code}" -H "Authorization: Bearer $token" $url }
    return curl.exe -s -o NUL -w "%{http_code}" $url
}

$alice = Get-UserToken 'alice' 'alice123'
$bob = Get-UserToken 'bob' 'bob123'
$out += "alice token: $([bool]$alice) ; bob token: $([bool]$bob)"
$out += "alice GET 5000/images/v1/images: $(Status 'http://localhost:5000/images/v1/images' $alice)"
$out += "bob   GET 5000/images/v1/images: $(Status 'http://localhost:5000/images/v1/images' $bob)"
$out += "anon  GET 5000/images/v1/images: $(Status 'http://localhost:5000/images/v1/images' $null)"
$out += "anon  GET 5001/v1/images: $(Status 'http://localhost:5001/v1/images' $null)"
$out += "anon  GET 5000/me: $(Status 'http://localhost:5000/me' $null)"
$out += "alice GET 5001/v1/images: $(Status 'http://localhost:5001/v1/images' $alice)"
$out += "bob   GET 5001/v1/images: $(Status 'http://localhost:5001/v1/images' $bob)"
$out += "alice /me: " + (curl.exe -s -H "Authorization: Bearer $alice" http://localhost:5000/me)
$out += "bob   /me: " + (curl.exe -s -H "Authorization: Bearer $bob" http://localhost:5000/me)
$p = $alice.Split('.')[1].Replace('-', '+').Replace('_', '/'); while ($p.Length % 4) { $p += '=' }
$out += "alice payload: " + [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($p))
$out | Set-Content -Encoding utf8 (Join-Path $PSScriptRoot 'validate-task7.out')
