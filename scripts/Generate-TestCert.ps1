$cert = New-SelfSignedCertificate `
    -Type Custom `
    -Subject "CN=Big Hat Group, O=Big Hat Group, C=US" `
    -KeyUsage DigitalSignature `
    -FriendlyName "AutopilotHashUploader Dev" `
    -CertStoreLocation "Cert:\CurrentUser\My" `
    -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3")

Export-PfxCertificate -Cert $cert `
    -FilePath ".\dev-signing.pfx" `
    -Password (ConvertTo-SecureString -String "devpass" -Force -AsPlainText)

Write-Host "Certificate created and exported to dev-signing.pfx"
Write-Host "Thumbprint: $($cert.Thumbprint)"
