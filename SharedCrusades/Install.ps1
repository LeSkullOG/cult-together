param(
    [string]$GameDir = 'M:\Steam\steamapps\common\Cult of the Lamb'
)
$ErrorActionPreference = 'Stop'
$workspaceDir = Split-Path -Parent $PSScriptRoot
$gameRoot = (Resolve-Path -LiteralPath $GameDir).Path.TrimEnd('\')
if (-not (Test-Path -LiteralPath (Join-Path $gameRoot 'Cult Of The Lamb.exe'))) { throw 'Game executable not found.' }
if (Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like '*Cult*Lamb*' }) {
    throw 'Close Cult of the Lamb before installing.'
}
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$backupRoot = Join-Path $workspaceDir "installation-backups\$stamp"
$plan = [System.Collections.Generic.List[object]]::new()
function Add-Tree([string]$Source, [string]$RelativeTarget) {
    $sourceRoot = (Resolve-Path -LiteralPath $Source).Path
    foreach ($file in Get-ChildItem -LiteralPath $sourceRoot -Recurse -File -Force) {
        $relative = [System.IO.Path]::GetRelativePath($sourceRoot, $file.FullName)
        if ($RelativeTarget) { $relative = Join-Path $RelativeTarget $relative }
        $destination = [System.IO.Path]::GetFullPath((Join-Path $gameRoot $relative))
        if (-not $destination.StartsWith($gameRoot + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Destination escaped the game directory.' }
        $plan.Add([pscustomobject]@{
            Source = $file.FullName
            Relative = $relative
            Destination = $destination
            SHA256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
            Existed = Test-Path -LiteralPath $destination
        })
    }
}
$loaderRoot = Join-Path $workspaceDir 'dependencies\BepInEx_win_x64_5.4.23.5'
if (-not (Test-Path -LiteralPath $loaderRoot)) { $loaderRoot = Join-Path $workspaceDir 'BepInEx' }
$loaderBytes = [System.IO.File]::ReadAllBytes((Join-Path $loaderRoot 'winhttp.dll'))
$peOffset = [BitConverter]::ToInt32($loaderBytes,60)
if ([BitConverter]::ToUInt16($loaderBytes,$peOffset+4) -ne 0x8664) {
    throw 'The loader must be Windows x64. The originally supplied loader is x86; use the official BepInEx_win_x64_5.4.23.5 package under dependencies.'
}
Add-Tree $loaderRoot ''
Add-Tree (Join-Path $workspaceDir 'xhayper\plugins\io.github.xhayper.COTL_API') 'BepInEx\plugins\io.github.xhayper.COTL_API'
Add-Tree (Join-Path $workspaceDir 'Flock\BepInEx\plugins\Flock') 'BepInEx\plugins\Flock'
Add-Tree (Join-Path $workspaceDir 'dist\SharedCrusades-0.1.2-experimental\BepInEx\plugins\FlockSharedCrusades') 'BepInEx\plugins\FlockSharedCrusades'
$configDestination = Join-Path $gameRoot 'BepInEx\config\BepInEx.cfg'
$configText = if (Test-Path -LiteralPath $configDestination) { Get-Content -LiteralPath $configDestination -Raw } else { "[Chainloader]`r`nHideManagerGameObject = true`r`n" }
if ($configText -match '(?m)^HideManagerGameObject\s*=') {
    $configText = $configText -replace '(?m)^HideManagerGameObject\s*=.*$', 'HideManagerGameObject = true'
} elseif ($configText -match '(?m)^\[Chainloader\]\s*$') {
    $configText = $configText -replace '(?m)^\[Chainloader\]\s*$', "[Chainloader]`r`nHideManagerGameObject = true"
} else {
    $configText += "`r`n[Chainloader]`r`nHideManagerGameObject = true`r`n"
}
$generatedConfigDir = Join-Path $workspaceDir '.inspection\install-config'
New-Item -ItemType Directory -Force -Path $generatedConfigDir | Out-Null
$generatedConfig = Join-Path $generatedConfigDir 'BepInEx.cfg'
[System.IO.File]::WriteAllText($generatedConfig, $configText)
$plan.Add([pscustomobject]@{
    Source = $generatedConfig
    Relative = 'BepInEx\config\BepInEx.cfg'
    Destination = $configDestination
    SHA256 = (Get-FileHash -LiteralPath $generatedConfig -Algorithm SHA256).Hash
    Existed = Test-Path -LiteralPath $configDestination
})
if (($plan | Group-Object Destination | Where-Object Count -gt 1)) { throw 'Duplicate installation destinations.' }
$companion = $plan | Where-Object Relative -eq 'BepInEx\plugins\FlockSharedCrusades\Flock.SharedCrusades.dll'
$validation = Get-Content -LiteralPath (Join-Path $workspaceDir 'dist\SharedCrusades-0.1.2-experimental\VALIDATION.txt') -Raw
if (-not $companion -or $validation -notmatch ('Companion SHA-256: ' + $companion.SHA256)) { throw 'Companion does not match its validation record.' }
$exeBefore = (Get-FileHash -LiteralPath (Join-Path $gameRoot 'Cult Of The Lamb.exe') -Algorithm SHA256).Hash
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
$saveDir = Join-Path $env:USERPROFILE 'AppData\LocalLow\Massive Monster\Cult Of The Lamb\saves'
$saveCount = 0
if (Test-Path -LiteralPath $saveDir) {
    Copy-Item -LiteralPath $saveDir -Destination $backupRoot -Recurse -Force
    foreach ($save in Get-ChildItem -LiteralPath $saveDir -Recurse -File -Force) {
        $relativeSave = [System.IO.Path]::GetRelativePath($saveDir, $save.FullName)
        $copy = Join-Path (Join-Path $backupRoot 'saves') $relativeSave
        if ((Get-FileHash -LiteralPath $save.FullName).Hash -ne (Get-FileHash -LiteralPath $copy).Hash) { throw 'Save backup verification failed.' }
        ++$saveCount
    }
}
foreach ($entry in $plan | Where-Object Existed) {
    if (-not (Test-Path -LiteralPath $entry.Destination -PathType Leaf)) { throw "Expected a file: $($entry.Destination)" }
    $backupFile = Join-Path (Join-Path $backupRoot 'existing-game-files') $entry.Relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $backupFile) -Force | Out-Null
    Copy-Item -LiteralPath $entry.Destination -Destination $backupFile -Force
}
$written = [System.Collections.Generic.List[object]]::new()
try {
    foreach ($entry in $plan) {
        New-Item -ItemType Directory -Path (Split-Path -Parent $entry.Destination) -Force | Out-Null
        $written.Add($entry)
        Copy-Item -LiteralPath $entry.Source -Destination $entry.Destination -Force
        if ((Get-FileHash -LiteralPath $entry.Destination -Algorithm SHA256).Hash -ne $entry.SHA256) { throw "Installed file verification failed: $($entry.Relative)" }
    }
    if ((Get-FileHash -LiteralPath (Join-Path $gameRoot 'Cult Of The Lamb.exe') -Algorithm SHA256).Hash -ne $exeBefore) { throw 'The game executable changed during installation.' }
} catch {
    for ($index = $written.Count - 1; $index -ge 0; --$index) {
        $entry = $written[$index]
        if ($entry.Existed) {
            Copy-Item -LiteralPath (Join-Path (Join-Path $backupRoot 'existing-game-files') $entry.Relative) -Destination $entry.Destination -Force
        } elseif (Test-Path -LiteralPath $entry.Destination -PathType Leaf) {
            Remove-Item -LiteralPath $entry.Destination -Force
        }
    }
    throw
}
$receipt = [pscustomobject]@{
    InstalledUtc = (Get-Date).ToUniversalTime().ToString('o')
    GameDirectory = $gameRoot
    BackupDirectory = $backupRoot
    SaveFilesBackedUp = $saveCount
    Versions = @{ BepInEx = '5.4.23.5'; COTL_API = '0.3.4'; Flock = '0.1.33'; SharedCrusades = '0.1.2 experimental' }
    Files = @($plan | Select-Object Relative,SHA256,Existed)
    RuntimeTest = 'Not launched; installation hashes verified only.'
}
$receipt | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $backupRoot 'installation-receipt.json') -Encoding utf8
Write-Output "Installed and verified $($plan.Count) files in $gameRoot"
Write-Output "Backed up and verified $saveCount save files. Backup: $backupRoot"
Write-Output "Existing installation files replaced: $(($plan | Where-Object Existed | Measure-Object).Count)"
Write-Output 'Game executable unchanged. Game not launched.'
