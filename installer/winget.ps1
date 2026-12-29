# Writes the manifests by which winget finds the installers of a release. Nothing is sent: they go to microsoft/winget-pkgs as a pull
# request, once the release is public. Those with one installer only are for a try: whoever has the other edition would get no update.
#   -Installers  for each edition its Processor, x64 or arm64, and its Setup, the file
param([Parameter(Mandatory)][string]$Version, [Parameter(Mandatory)][object[]]$Installers, [Parameter(Mandatory)][string]$Page, [Parameter(Mandatory)][string]$Output)

$ErrorActionPreference = 'Stop'
$id = 'Qyperion.WinContextMenuEditor'
$schema = '1.28.0'
$product = [regex]::Match((Get-Content "$PSScriptRoot\setup.iss" -Raw -Encoding UTF8), '#define Id "(\{[^"]+\})"').Groups[1].Value
$tag = "v$Version"

$entries = foreach ($installer in $Installers) {
    $file = Get-Item $installer.Setup
    "- Architecture: $($installer.Processor)"
    "  InstallerUrl: $Page/releases/download/$tag/$($file.Name)"
    "  InstallerSha256: $((Get-FileHash $file -Algorithm SHA256).Hash)"

    # It refuses such a computer. An update would get that edition again where it was installed before, unless winget is told.
    if ($installer.Processor -eq 'x64') { "  UnsupportedOSArchitectures:`n  - arm64" }
}

function Write-Manifest([string]$kind, [string]$suffix, [string]$body) {
    $text = "# yaml-language-server: `$schema=https://aka.ms/winget-manifest.$kind.$schema.schema.json`n`nPackageIdentifier: $id`nPackageVersion: $Version`n$body`nManifestType: $kind`nManifestVersion: $schema`n"
    [IO.File]::WriteAllText("$Output\$id$suffix.yaml", $text.Replace("`r`n", "`n"), (New-Object Text.UTF8Encoding $false))
}

if (Test-Path $Output) { Remove-Item $Output -Recurse -Force }
[void](New-Item $Output -ItemType Directory)
Write-Manifest 'version' '' 'DefaultLocale: en-US'
Write-Manifest 'installer' '.installer' @"
Platform:
- Windows.Desktop
MinimumOSVersion: 10.0.22000.0
InstallerType: inno
Scope: machine
InstallModes:
- interactive
- silent
- silentWithProgress
UpgradeBehavior: install
ElevationRequirement: elevatesSelf
ProductCode: '$($product)_is1'
ReleaseDate: $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd'))
Installers:
$($entries -join "`n")
"@
Write-Manifest 'defaultLocale' '.locale.en-US' @"
PackageLocale: en-US
Publisher: Qyperion
PublisherUrl: https://github.com/Qyperion
PublisherSupportUrl: $Page/issues
PackageName: WinContextMenuEditor
PackageUrl: $Page
License: MIT
LicenseUrl: $Page/blob/$tag/LICENSE
Copyright: Copyright (c) 2026 Qyperion
ShortDescription: An editor for the right-click menus of Windows 11, the modern one, the classic one and the special ones.
Description: |-
  Shows every item of the modern and the classic context menu, and of New, Send to, Open with and Win+X, in one window. Turns items on
  and off, adds your own commands to both menus, keeps a history in which changes can be undone, and copies all menus to one file.
Tags:
- context-menu
- explorer
- right-click
- shell-extension
- windows-11
ReleaseNotesUrl: $Page/releases/tag/$tag
"@
