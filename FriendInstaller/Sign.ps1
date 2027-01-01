param(
    [Parameter(Mandatory)][ValidatePattern('^[A-Fa-f0-9]{40}$')][string]$Thumbprint,
    [Parameter(Mandatory)][string]$File,
    [string]$SignTool,
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)
$ErrorActionPreference = 'Stop'
$certificate = Get-Item -LiteralPath ("Cert:\CurrentUser\My\" + $Thumbprint) -ErrorAction Stop
if (-not $certificate.HasPrivateKey -or $certificate.NotAfter -lt (Get-Date) -or $certificate.NotBefore -gt (Get-Date)) { throw 'The signing certificate must be valid and have an accessible private key.' }
if (-not ($certificate.EnhancedKeyUsageList.ObjectId.Value -contains '1.3.6.1.5.5.7.3.3')) { throw 'The certificate must permit code signing.' }
$chain = [Security.Cryptography.X509Certificates.X509Chain]::new()
try { if (-not $chain.Build($certificate)) { throw 'The signing certificate must chain to a trusted issuer.' } } finally { $chain.Dispose() }
if (-not $SignTool) {
    $command = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if ($command) { $SignTool = $command.Source }
    else { $SignTool = Get-ChildItem -LiteralPath 'C:\Program Files (x86)\Windows Kits\10\bin' -Filter signtool.exe -Recurse -ErrorAction SilentlyContinue | Where-Object FullName -Match '\\x64\\signtool.exe$' | Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName }
}
if (-not $SignTool) { throw 'Install SignTool from the Windows SDK, or pass -SignTool with its path.' }
& $SignTool sign /sha1 $Thumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 /d 'Cult Together' $File
if ($LASTEXITCODE -ne 0) { throw 'Code signing failed.' }
& $SignTool verify /pa /v $File
if ($LASTEXITCODE -ne 0) { throw 'The Authenticode signature could not be verified.' }
if ((Get-AuthenticodeSignature -LiteralPath $File).Status -ne 'Valid') { throw 'Windows did not accept the signature.' }
Write-Output 'Trusted, timestamped Authenticode signature verified. Run the installer self-tests after signing, before publishing.'
