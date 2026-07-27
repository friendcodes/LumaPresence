# Windows code signing

A normal installer registers the application and uninstaller, but a trusted Authenticode certificate is what identifies a verified publisher to Windows.

## Certificate options

- Buy an OV or EV code-signing certificate from a recognised certificate authority.
- For internal deployments, use an organisation certificate trusted by managed devices.
- Do not commit `.pfx` files or passwords to Git.

## GitHub secrets

1. Convert the certificate to base64:

   ```powershell
   [Convert]::ToBase64String([IO.File]::ReadAllBytes('publisher.pfx')) | Set-Clipboard
   ```

2. In the GitHub repository, open **Settings -> Secrets and variables -> Actions**.
3. Add `WINDOWS_CERTIFICATE_BASE64` and `WINDOWS_CERTIFICATE_PASSWORD`.
4. Push a version tag. The release workflow signs `LumaPresence.exe` and the generated installer with SHA-256 and a public timestamp.

Signing does not instantly remove every SmartScreen warning; reputation is built through consistent signed releases.
