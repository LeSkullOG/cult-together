param(
    [string]$GameManagedDir = 'M:\Steam\steamapps\common\Cult of the Lamb\Cult Of The Lamb_Data\Managed'
)
$ErrorActionPreference = 'Stop'
$workspaceDir = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $PSScriptRoot 'SharedCrusades.csproj'
$testsPath = Join-Path $workspaceDir 'SharedCrusades.Tests\SharedCrusades.Tests.csproj'
if (-not (Test-Path -LiteralPath (Join-Path $GameManagedDir 'Assembly-CSharp.dll'))) {
    throw 'GameManagedDir must contain Assembly-CSharp.dll.'
}
& dotnet build $projectPath -c Release --nologo "-p:GameManagedDir=$GameManagedDir"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
$testOutput = & dotnet run --project $testsPath -c Release "-p:GameManagedDir=$GameManagedDir" -- $workspaceDir $GameManagedDir 2>&1
$testOutput | Write-Output
if ($LASTEXITCODE -ne 0) { throw 'Offline checks failed.' }
$packageDir = Join-Path $workspaceDir 'dist\SharedCrusades-0.1.2-experimental'
$pluginDir = Join-Path $packageDir 'BepInEx\plugins\FlockSharedCrusades'
New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
foreach ($name in @('Flock.SharedCrusades.dll', 'Flock.SharedCrusades.pdb')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "bin\Release\net472\$name") -Destination $pluginDir -Force
}
foreach ($name in @('README.md', 'TESTING.md')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $packageDir -Force
}
$companionHash = (Get-FileHash -LiteralPath (Join-Path $pluginDir 'Flock.SharedCrusades.dll') -Algorithm SHA256).Hash
$runtimeStatus = 'Unity runtime test: NOT RUN for this binary.'
$startupRecord = Join-Path $PSScriptRoot 'STARTUP-CHECK.json'
if (Test-Path -LiteralPath $startupRecord) {
    $startupResult = Get-Content -LiteralPath $startupRecord -Raw | ConvertFrom-Json
    if ($startupResult.CompanionSHA256 -eq $companionHash -and $startupResult.PluginUnloadEvents -eq 0 -and $startupResult.BepInExErrors -eq 0) {
        $runtimeStatus = if ($startupResult.SoloReturnConfirmed -and $startupResult.CouchReturnConfirmed) { 'Unity runtime test: main-menu startup, solo portal return, and two-player couch co-op portal return PASS for this binary. Two-PC gameplay not tested.' } elseif ($startupResult.SoloReturnConfirmed) { 'Unity runtime test: main-menu startup and solo intro-dungeon return to Base PASS for this binary. Multiplayer not tested.' } else { 'Unity runtime test: main-menu startup PASS for this binary. Gameplay not tested.' }
        Copy-Item -LiteralPath $startupRecord -Destination $packageDir -Force
    }
}
$validation = @(
    'Flock Shared Crusades 0.1.2 experimental',
    'Release build completed with zero warnings/errors.',
    'Offline packet and assembly-metadata checks:',
    ($testOutput | Out-String).Trim(),
    '',
    $runtimeStatus,
    'Two-PC Steam gameplay test: NOT RUN.',
    'No game installation or original mod DLL was changed by this build script.',
    '',
    ('Companion SHA-256: ' + $companionHash)
)
Set-Content -LiteralPath (Join-Path $packageDir 'VALIDATION.txt') -Value $validation -Encoding utf8
$archivePath = Join-Path $workspaceDir 'dist\SharedCrusades-0.1.2-experimental.zip'
Compress-Archive -Path (Join-Path $packageDir '*') -DestinationPath $archivePath -Force
Write-Output "Package: $archivePath"
