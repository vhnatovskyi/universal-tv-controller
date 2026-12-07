param([string]$BaseUrl = 'http://localhost:8080')
$ErrorActionPreference = 'Stop'
if (-not $env:TVREMOTE_ACCESS_TOKEN) { throw 'Set TVREMOTE_ACCESS_TOKEN to the running server token.' }
$base = $BaseUrl.TrimEnd('/')
$headers = @{ 'X-Remote-Token' = $env:TVREMOTE_ACCESS_TOKEN }
Add-Type -AssemblyName System.Net.Http
function Assert-Status($Path, $Method, $Expected, $Body, $RequestHeaders) {
    $client = New-Object System.Net.Http.HttpClient
    $request = New-Object System.Net.Http.HttpRequestMessage -ArgumentList $Method, "$base$Path"
    try {
        foreach ($key in $RequestHeaders.Keys) { $null = $request.Headers.TryAddWithoutValidation($key, $RequestHeaders[$key]) }
        if ($Body) { $request.Content = New-Object System.Net.Http.StringContent -ArgumentList $Body, ([Text.Encoding]::UTF8), 'application/json' }
        $response = $client.SendAsync($request).GetAwaiter().GetResult()
        try {
            if ([int]$response.StatusCode -ne $Expected) { throw "$Method $Path expected $Expected, got $($response.StatusCode)" }
            return @{ StatusCode = [int]$response.StatusCode; Content = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult() }
        } finally { $response.Dispose() }
    } finally { $request.Dispose(); $client.Dispose() }
}
$null = Assert-Status '/healthz' 'GET' 200 $null @{}
$page = Assert-Status '/' 'GET' 200 $null @{}
if ($page.Content -notmatch '/assets/[^"\s]+\.js') { throw 'Built Vue UI not served. Run the frontend build.' }
$route = Assert-Status '/tvs/00000000-0000-0000-0000-000000000001/remote' 'GET' 200 $null @{}
if ($route.Content -notmatch 'id="app"') { throw 'SPA history fallback not served.' }
$null = Assert-Status '/api/does-not-exist' 'GET' 404 $null $headers
$null = Assert-Status '/api/tvs' 'GET' 401 $null @{}
$null = Assert-Status '/api/tvs' 'GET' 401 $null @{ 'X-Remote-Token' = 'incorrect' }
$profiles = Assert-Status '/api/tvs' 'GET' 200 $null $headers
if ($profiles.Content -match 'certificate|fingerprint') { throw 'Pairing secrets exposed.' }
$null = Assert-Status '/api/tvs' 'GET' 403 $null @{ 'X-Remote-Token' = $env:TVREMOTE_ACCESS_TOKEN; Origin = 'https://other.example' }
foreach ($address in @('127.0.0.1', '8.8.8.8', '169.254.1.1', 'localhost', '::1', 'invalid')) {
    $body = @{ name = 'Smoke test'; address = $address } | ConvertTo-Json
    $null = Assert-Status '/api/pairings' 'POST' 400 $body $headers
}
$null = Assert-Status '/api/tvs/00000000-0000-0000-0000-000000000000/commands' 'POST' 404 '{"action":"up"}' $headers
Write-Output 'PASS: UI, health, authentication, origin guard, LAN address validation, missing-profile response, secret-free DTOs.'
