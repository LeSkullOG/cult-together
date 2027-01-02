param([string]$GameFolder = 'M:\Steam\steamapps\common\Cult of the Lamb', [string]$SigningThumbprint, [string]$SignTool)
$ErrorActionPreference = 'Stop'
$workspaceDir = Split-Path -Parent $PSScriptRoot
& dotnet build (Join-Path $workspaceDir 'COTLMenuFix\COTLMenuFix.csproj') -c Release --nologo "-p:GameFolder=$GameFolder"
if ($LASTEXITCODE -ne 0) { throw 'Menu compatibility fix build failed.' }
$entries = [System.Collections.Generic.List[object]]::new()
function Add-PayloadTree([string]$Source, [string]$Prefix) {
    $root = (Resolve-Path -LiteralPath $Source).Path
    foreach ($file in Get-ChildItem -LiteralPath $root -Recurse -File -Force) {
        if ($file.Extension -eq '.pdb') { continue }
        $relative = [IO.Path]::GetRelativePath($root, $file.FullName)
        if ($Prefix) { $relative = Join-Path $Prefix $relative }
        $entries.Add([pscustomobject]@{Path=$relative.Replace('\','/');Source=$file.FullName;SHA256=(Get-FileHash -LiteralPath $file.FullName).Hash;Size=$file.Length})
    }
}
Add-PayloadTree (Join-Path $workspaceDir 'dependencies\BepInEx_win_x64_5.4.23.5') ''
Add-PayloadTree (Join-Path $workspaceDir 'xhayper\plugins\io.github.xhayper.COTL_API') 'BepInEx\plugins\io.github.xhayper.COTL_API'
Add-PayloadTree (Join-Path $workspaceDir 'lookinto\COTL_MP_Steam') 'BepInEx\plugins\COTL_MP_Steam'
Add-PayloadTree (Join-Path $workspaceDir 'COTLMenuFix\bin\Release\net472') 'BepInEx\plugins\CultTogetherMenuFix'
if ($entries | Group-Object Path | Where-Object Count -gt 1) { throw 'Duplicate payload entries.' }
Add-Type -AssemblyName System.IO.Compression
$payloadFile = Join-Path $PSScriptRoot 'payload.zip'
$zipStream = [IO.File]::Open($payloadFile, [IO.FileMode]::Create)
$zip = [IO.Compression.ZipArchive]::new($zipStream,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in $entries) {
        $zipEntry = $zip.CreateEntry($file.Path, [IO.Compression.CompressionLevel]::Optimal)
        $inputStream = [IO.File]::OpenRead($file.Source)
        $outputStream = $zipEntry.Open()
        try { $inputStream.CopyTo($outputStream) } finally { $outputStream.Dispose(); $inputStream.Dispose() }
    }
} finally { $zip.Dispose(); $zipStream.Dispose() }
$installedCompanion = Join-Path $GameFolder 'BepInEx\plugins\COTL_MP_Steam\COTL_MP_Steam.dll'
$companion = $entries | Where-Object Path -eq 'BepInEx/plugins/COTL_MP_Steam/COTL_MP_Steam.dll'
if ($companion.SHA256 -ne 'DD3BEC04E6CE9E025E6E11AD3BD2EB6EFE27E85EDDA8F056B02F1055ED00E390') { throw 'The inspected COTL MP Steam DLL changed.' }
if ((Test-Path -LiteralPath $installedCompanion) -and $companion.SHA256 -ne (Get-FileHash -LiteralPath $installedCompanion).Hash) { throw 'Installer companion differs from the installed host companion.' }
$manifest = [pscustomobject]@{
    ProfileId='cotl-mp-steam'
    PublicRedistributionAuthorized=$false
    GameVersion='1.5.26.1060'
    GameAssemblySHA256=(Get-FileHash -LiteralPath (Join-Path $GameFolder 'Cult Of The Lamb_Data\Managed\Assembly-CSharp.dll')).Hash
    CompanionSHA256=$companion.SHA256
    SetupFingerprint=([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes((@($entries | Sort-Object Path | ForEach-Object { $_.Path + ':' + $_.SHA256 }) -join "`n")))))
    Files=@($entries | Select-Object Path,SHA256,Size)
}
$manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'bundle.json') -Encoding utf8
& (Join-Path $PSScriptRoot 'Build-Icon.ps1')
& dotnet build (Join-Path $PSScriptRoot 'FriendInstaller.csproj') -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }
$built = Join-Path $PSScriptRoot 'bin\Release\net472\Cult-Together-Setup.exe'
if ($SigningThumbprint) { & (Join-Path $PSScriptRoot 'Sign.ps1') -Thumbprint $SigningThumbprint -File $built -SignTool $SignTool }
$dist = Join-Path $workspaceDir 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$destination = Join-Path $dist 'Cult-Together-Setup.exe'
Copy-Item -LiteralPath $built -Destination $destination -Force
Write-Output "Single-file installer: $destination"
