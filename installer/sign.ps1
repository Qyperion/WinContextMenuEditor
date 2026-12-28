# Signs one file for scripts/release.ps1, which has put the key of the certificate under a name for as long as it runs. The compiler of
# the installer calls this too. Given the file with the key instead, signtool would leave a copy of the key with the user each time.
param([Parameter(Mandatory)][string]$File)

$ErrorActionPreference = 'Stop'
$arguments = @('sign', '/q', '/fd', 'SHA256', '/f', $env:SIGNING_CERTIFICATE, '/csp', 'Microsoft Software Key Storage Provider', '/kc', $env:SIGNING_KEY)

# Without the time of a third party the signature would end with the certificate.
if ($env:SIGNING_TIMESTAMP) { $arguments += '/tr', $env:SIGNING_TIMESTAMP, '/td', 'SHA256' }
& $env:SIGNING_TOOL @arguments $File
exit $LASTEXITCODE
