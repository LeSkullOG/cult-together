param(
    [Parameter(Mandatory)][ValidatePattern('^v\d+\.\d+\.\d+$')][string]$Tag,
    [Parameter(Mandatory)][string]$NotesFile
)
$ErrorActionPreference = 'Stop'
$workspaceDir = Split-Path -Parent $PSScriptRoot
$installer = Join-Path $workspaceDir 'dist\Cult-Together-Setup.exe'
$bundle = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'bundle.json') -Raw | ConvertFrom-Json
if ($bundle.ProfileId -eq 'cotl-mp-steam' -and -not $bundle.PublicRedistributionAuthorized) { throw 'This is a local COTL MP Steam test bundle. Obtain the mod author''s redistribution permission before publishing it.' }
$report = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'self-test-results.json') -Raw | ConvertFrom-Json
$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash
if (-not $report.Passed -or $report.InstallerSHA256 -ne $hash) { throw 'Run the self-tests on the exact release EXE first.' }
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($installer).FileVersion
if ([version]$version -ne [version]($Tag.Substring(1) + '.0')) { throw 'Release tag must match the installer version.' }
$notes = Get-Content -LiteralPath $NotesFile -Raw
if (git -C $workspaceDir status --porcelain) { throw 'Commit project source before publishing.' }
$commit = git -C $workspaceDir rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw 'Cannot read the release commit.' }
$checksum = Join-Path $workspaceDir 'dist\SHA256SUMS.txt'
[IO.File]::WriteAllText($checksum, ($hash.ToLowerInvariant() + '  Cult-Together-Setup.exe' + "`n"))
$credentialLines = "protocol=https`nhost=github.com`n`n" | git -c credential.interactive=never credential fill 2>$null
$credentials = @{}
foreach ($line in $credentialLines) { if ($line -match '^([^=]+)=(.*)$') { $credentials[$Matches[1]] = $Matches[2] } }
if (-not $credentials.password) { throw 'Sign into GitHub through Git Credential Manager first.' }
$headers = @{ Authorization = 'Bearer ' + $credentials.password; Accept = 'application/vnd.github+json'; 'User-Agent' = 'CultTogether-Release' }
$base = 'https://api.github.com/repos/LeSkullOG/cult-together'
try {
    $body = @{ tag_name = $Tag; target_commitish = $commit.Trim(); name = 'Cult Together ' + $Tag; body = $notes; draft = $true; prerelease = $false } | ConvertTo-Json
    $release = Invoke-RestMethod -Method Post -Uri "$base/releases" -Headers $headers -ContentType 'application/json' -Body $body
    foreach ($asset in @($installer, $checksum)) {
        $name = [Uri]::EscapeDataString([IO.Path]::GetFileName($asset))
        $upload = 'https://uploads.github.com/repos/LeSkullOG/cult-together/releases/' + $release.id + '/assets?name=' + $name
        $null = Invoke-RestMethod -Method Post -Uri $upload -Headers $headers -ContentType 'application/octet-stream' -InFile $asset
    }
    $published = Invoke-RestMethod -Method Patch -Uri "$base/releases/$($release.id)" -Headers $headers -ContentType 'application/json' -Body '{"draft":false,"make_latest":"true"}'
    Write-Output ('Published: ' + $published.html_url)
} catch {
    throw ('Release publishing failed (HTTP ' + [int]$_.Exception.Response.StatusCode + '). Any created draft was left for review.')
} finally { $credentials.Clear(); $headers.Clear(); $credentialLines = $null }
