param([string]$GameFolder = 'M:\Steam\steamapps\common\Cult of the Lamb')
$ErrorActionPreference = 'Stop'
$workspaceDir = Split-Path -Parent $PSScriptRoot
Add-Type -Path (Join-Path $workspaceDir 'SharedCrusades.Tests\bin\Release\net9.0\Mono.Cecil.dll')
$modPath = Join-Path $GameFolder 'BepInEx\plugins\COTL_MP_Steam\COTL_MP_Steam.dll'
if ((Get-FileHash -LiteralPath $modPath).Hash -ne 'DD3BEC04E6CE9E025E6E11AD3BD2EB6EFE27E85EDDA8F056B02F1055ED00E390') { throw 'Different original multiplayer DLL.' }
$original = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($modPath)
$fix = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $PSScriptRoot 'bin\Release\net472\CultTogether.MenuFix.dll'))
try {
    $hub = $original.MainModule.Types | Where-Object FullName -eq 'COTL_MP_Steam.UI.MultiplayerHub'
    foreach ($name in @('_menu','_restore')) {
        $field = $hub.Fields | Where-Object Name -eq $name
        if (-not $field.IsStatic -or $field.FieldType.FullName -ne 'UnityEngine.CanvasGroup') { throw ('Wrong menu field: ' + $name) }
    }
    $close = $hub.Methods | Where-Object Name -eq 'Close'
    if (-not $close.IsStatic -or $close.Parameters.Count -ne 0 -or $close.ReturnType.FullName -ne 'System.Void') { throw 'Wrong Close method.' }
    if (-not ($close.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'stsfld' -and $_.Operand.Name -eq '_restore' })) { throw 'Original deferred menu restore was not found.' }
    $plugin = $fix.MainModule.Types | Where-Object FullName -eq 'CultTogether.MenuFix.Plugin'
    $before = $plugin.Methods | Where-Object Name -eq 'BeforeClose'
    if ($before.Parameters[0].Name -ne '__state' -or $before.Parameters[0].ParameterType.FullName -ne 'UnityEngine.CanvasGroup&') { throw 'Prefix does not capture the menu.' }
    $after = $plugin.Methods | Where-Object Name -eq 'AfterClose'
    if (-not ($after.Body.Instructions | Where-Object { $_.Operand.Name -eq 'set_interactable' })) { throw 'Postfix does not restore menu interaction.' }
    $update = $plugin.Methods | Where-Object Name -eq 'Update'
    if (-not ($update.Body.Instructions | Where-Object { $_.Operand.Name -eq 'GetKeyDown' })) { throw 'Escape fallback does not poll keyboard input.' }
    $hide = $hub.Methods | Where-Object Name -eq 'Hide'
    $showing = $hub.Properties | Where-Object Name -eq 'Showing'
    if (-not $hide.IsStatic -or $hide.Parameters.Count -ne 0 -or $showing.PropertyType.FullName -ne 'System.Boolean') { throw 'Wrong original Hide/Showing interface.' }
    if ($fix.MainModule.GetMemberReferences() | Where-Object { $_.DeclaringType.FullName -match 'SaveAndLoad|PlayerFarming|GameManager' }) { throw 'Unexpected save/player/scene modification.' }
    Write-Output 'PASS: original DLL hash, two menu fields, Close signature, deferred restore, state capture, interaction setter, Escape input and Hide/Showing interface, and absence of save/player/scene changes.'
} finally { $original.Dispose(); $fix.Dispose() }
