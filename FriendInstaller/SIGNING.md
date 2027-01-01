# Signing Cult Together

The installer currently has no trusted publisher signature. No usable code-signing certificate was installed on the development PC when checked.

Obtain a code-signing certificate from a trusted issuer, or set up a cloud code-signing service. Issuance generally requires identity verification; the publisher name comes from that verified identity. A self-signed certificate does not establish a trusted publisher on recipients' PCs.

For a code-signing certificate available in the Windows Current User certificate store with an accessible private key, install SignTool from the Windows SDK, then build:

```powershell
.\FriendInstaller\Build.ps1 -SigningThumbprint '<certificate thumbprint>' -SignTool '<path to signtool.exe>'
```

The build invokes `Sign.ps1`, uses SHA-256, requests a timestamp, and verifies Authenticode trust before copying the EXE to dist. Hardware-backed or cloud certificates may require their provider's signing client and identity-verification setup; follow that provider's instructions.

Run the self-tests on the signed EXE before publishing. Signing changes the file hash; publishing refuses a report from a different binary. The release publisher generates fresh SHA256SUMS.txt after signing.

Do not commit certificates, private keys, credentials or signing tokens. The repository ignores common private-key file formats.

Reference: https://learn.microsoft.com/en-us/windows/win32/seccrypto/signtool
