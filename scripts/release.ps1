# Makes the files of a release from this checkout: for each processor an archive to unpack anywhere and an installer, then their SHA-256
# sums, the manifests for winget and the notes of the release. The version is VersionPrefix in Directory.Build.props. It installs, registers
# and sends nothing.
#
#   scripts\release.ps1                               unsigned: the modern menu then needs Windows in developer mode
#   scripts\release.ps1 -Certificate C:\my.pfx        signs the programs, the package for the modern menu and the installer. The password
#                                                     of the file is read from the environment variable SIGNING_PASSWORD
#   scripts\release.ps1 -Architecture x64             only for that processor, to try it. To link for ARM64, Visual Studio or its build tools
#                                                     need "MSVC C++ ARM64/ARM64EC build tools".
param(
    [string]$Output,

    [ValidateSet('x64', 'arm64')]
    [string[]]$Architecture = @('x64', 'arm64'),

    # A file (.pfx) with a certificate for code signing and its RSA key. The certificate goes into no store of Windows. The key is kept
    # for the user under a name of its own for as long as this runs, since the tool that signs takes it from nowhere else.
    [string]$Certificate,

    # Who confirms the time of a signature; empty for nobody.
    [string]$Timestamp = 'http://timestamp.digicert.com',

    # Goes on from the last publish, to sign it or to try what comes after it.
    [switch]$NoPublish)

$ErrorActionPreference = 'Stop'

# None of the programs below needs the password, and those that build run code of the packages the app is made of.
$password = $env:SIGNING_PASSWORD
$env:SIGNING_PASSWORD = $null
trap { $env:SIGNING_PASSWORD = $password; break }

$repo = Split-Path -Parent $PSScriptRoot
if (-not $Output) { $Output = Join-Path $repo 'artifacts\release' }
$Output = [IO.Path]::GetFullPath($Output)
$name = 'WinContextMenuEditor'
$page = 'https://github.com/Qyperion/WinContextMenuEditor'
$work = Join-Path $Output 'work'

# What is made for each processor: the app is in a folder of its own name, since that is what the archive holds.
$editions = @($Architecture.ToLowerInvariant() | ForEach-Object {
    $own = Join-Path $work $_
    [pscustomobject]@{ Processor = $_; Work = $own; App = Join-Path $own $name; Package = Join-Path $own "$name\ModernMenu"; Archive = $null; Setup = $null; Count = 0 }
})

function Invoke-Tool([string]$what, [scriptblock]$run) {
    & $run
    if ($LASTEXITCODE -ne 0) { throw "$what failed with exit code $LASTEXITCODE" }
}

function Get-Properties([string]$project, [string[]]$names) {
    $found = Invoke-Tool 'Reading the project' { dotnet msbuild "$repo\$project" ($names | ForEach-Object { "-getProperty:$_" }) }
    ($found | Out-String | ConvertFrom-Json).Properties
}

# Asked before anything is deleted or built: the last of the programs is linked minutes later.
function Assert-Linker([string]$processor) {
    # The edition for ARM64 has a program for x64 too.
    $components = @{ x64 = @('x86.x64'); arm64 = 'x86.x64', 'ARM64' }[$processor]
    $finder = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    foreach ($component in $components | ForEach-Object { "Microsoft.VisualStudio.Component.VC.Tools.$_" }) {
        if (-not (Test-Path $finder) -or -not (& $finder -latest -prerelease -products * -requires $component -property installationPath)) {
            throw "To make the edition for $processor, Visual Studio or its build tools need the component $component$(if ($component -like '*.ARM64') { '. Without it: -Architecture x64' })"
        }
    }
}

# Explorer loads no library of another processor, and Windows takes a package without looking into it: nobody would see why nothing is shown.
function Assert-Processor($edition) {
    $numbers = @{ x64 = 0x8664; arm64 = 0xAA64 }
    $forX64 = "$name.Look.x64.exe"
    foreach ($file in Get-ChildItem $edition.App -Recurse -Include *.exe, *.dll) {
        $wanted = if ($file.Name -eq $forX64) { 'x64' } else { $edition.Processor }
        $bytes = [IO.File]::ReadAllBytes($file.FullName)
        $machine = [BitConverter]::ToUInt16($bytes, [BitConverter]::ToInt32($bytes, 60) + 4)
        if ($machine -ne $numbers[$wanted]) { throw ('{0} is for another processor than {1}: 0x{2:X4}' -f $file.FullName, $wanted, $machine) }
        if ($file.Name -in "$name.Elevation.exe", "$name.ExplorerCommand.dll" -and (Get-LoadFlags $bytes) -ne 0x800) { throw "$($file.FullName) would load libraries of Windows from other folders than its own" }
    }

    if ((Test-Path "$($edition.App)\$forX64") -ne ($edition.Processor -eq 'arm64')) { throw "$forX64 belongs to the edition for ARM64, and to no other" }
    [xml]$manifest = Get-Content "$($edition.Package)\AppxManifest.xml" -Encoding UTF8
    if ($manifest.Package.Identity.ProcessorArchitecture -ne $edition.Processor) { throw "The package says it is for $($manifest.Package.Identity.ProcessorArchitecture), not $($edition.Processor)" }
}

# What the linker was told with /DEPENDENTLOADFLAG, from the load configuration of a 64-bit program.
function Get-LoadFlags([byte[]]$bytes) {
    $header = [BitConverter]::ToInt32($bytes, 60) + 24
    $address = [BitConverter]::ToUInt32($bytes, $header + 112 + 10 * 8)
    $sections = $header + [BitConverter]::ToUInt16($bytes, $header - 4)
    for ($i = 0; $i -lt [BitConverter]::ToUInt16($bytes, $header - 18); $i++) {
        $start, $length, $place = 12, 16, 20 | ForEach-Object { [BitConverter]::ToUInt32($bytes, $sections + 40 * $i + $_) }
        if ($address -ge $start -and $address -lt $start + $length) { return [BitConverter]::ToUInt16($bytes, $address - $start + $place + 78) }
    }
    0
}

function Write-Text([string]$path, [string]$text) {
    [IO.File]::WriteAllText($path, ($text -replace "`r?`n", "`r`n"), (New-Object Text.UTF8Encoding $false))
}

# --- What there is to work with
Invoke-Tool 'Getting the tools' { dotnet restore "$repo\installer\Installer.csproj" --nologo --verbosity quiet }
$tools = Get-Properties 'installer\Installer.csproj' 'VersionPrefix', 'PkgTools_InnoSetup', 'PkgMicrosoft_Windows_SDK_BuildTools'
$version = $tools.VersionPrefix
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "VersionPrefix is '$version', not a version such as 1.2.3" }
$sdk = (Get-ChildItem "$($tools.PkgMicrosoft_Windows_SDK_BuildTools)\bin\*\x64\makeappx.exe" | Select-Object -Last 1).DirectoryName

# --- The app, without its symbols
if (-not $NoPublish) {
    foreach ($edition in $editions) { Assert-Linker $edition.Processor }
    if (Test-Path $Output) { Remove-Item $Output -Recurse -Force }
    foreach ($edition in $editions) {
        $runtime = "-p:AppRuntime=win-$($edition.Processor)"
        Invoke-Tool "The publish for $($edition.Processor)" { dotnet publish "$repo\src\Desktop\Desktop.csproj" --configuration Release $runtime --nologo --verbosity quiet --output "$($edition.Work)\publish" }

        # The program that the manifest of the package names. Only a signed one needs it, but once there is a key nothing is built any more.
        Invoke-Tool 'The publish of the program in the package' { dotnet publish "$repo\installer\Menu\Menu.csproj" --configuration Release $runtime --nologo --verbosity quiet --output "$($edition.Work)\menu" }
    }
}

foreach ($edition in $editions) {
    $app = $edition.App
    foreach ($made in $app, "$($edition.Work)\symbols") {
        if (Test-Path $made) { Remove-Item $made -Recurse -Force }
        [void](New-Item $made -ItemType Directory)
    }
    Copy-Item "$($edition.Work)\publish\*" $app -Recurse
    Get-ChildItem $app -Recurse -Filter *.pdb | Move-Item -Destination "$($edition.Work)\symbols"

    $shown = [Diagnostics.FileVersionInfo]::GetVersionInfo("$app\$name.exe").FileVersion
    if ([version]$shown -ne [version]"$version.0") { throw "The app is of version $shown, not $version" }
    Assert-Processor $edition
}

# Whatever becomes a part of the app has a license to pass on. These are tools, or are named without a version: they come with the SDK.
$assets = Get-Content "$repo\src\Desktop\obj\project.assets.json" -Raw | ConvertFrom-Json
$notices = Get-Content "$repo\THIRD-PARTY-NOTICES.md" -Raw
$ofBuild = '^(Meziantou\.Analyzer|Microsoft\.NET\.ILLink\.Tasks|Microsoft\.Windows\.SDK\.BuildTools(\.MSIX)?|(runtime\.win-(x64|arm64)\.)?Microsoft\.DotNet\.ILCompiler)/'
$parts = $assets.libraries.PSObject.Properties | Where-Object { $_.Value.type -eq 'package' -and $_.Name -notmatch $ofBuild } | ForEach-Object Name
$parts += "Inno Setup/$(Split-Path -Leaf $tools.PkgTools_InnoSetup)"
$missing = $parts | Where-Object { -not $notices.Contains("| $($_ -replace '/', ' | ') |") }
if ($missing) { throw "THIRD-PARTY-NOTICES.md does not name $($missing -join ', ')" }

# --- The signatures
$signer = $null
$key = $null

function Open-Signer {
    $flags = [Security.Cryptography.X509Certificates.X509KeyStorageFlags]'EphemeralKeySet, Exportable'
    $script:signer = New-Object Security.Cryptography.X509Certificates.X509Certificate2 (Resolve-Path $Certificate).Path, $password, $flags
    $rsa = [Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($signer)
    if (-not $rsa) { throw "$Certificate has no RSA key" }

    # A key from a file may leave only encrypted unless it is told otherwise.
    $rsa.Key.SetProperty((New-Object Security.Cryptography.CngProperty 'Export Policy', ([BitConverter]::GetBytes([int][Security.Cryptography.CngExportPolicies]'AllowExport, AllowPlaintextExport')), 'None'))
    $format = 'RSAFULLPRIVATEBLOB'
    $settings = New-Object Security.Cryptography.CngKeyCreationParameters
    $settings.Provider = [Security.Cryptography.CngProvider]::MicrosoftSoftwareKeyStorageProvider
    $settings.ExportPolicy = 'None'
    $settings.Parameters.Add((New-Object Security.Cryptography.CngProperty $format, $rsa.Key.Export((New-Object Security.Cryptography.CngKeyBlobFormat $format)), 'None'))
    $rsa.Dispose()
    $script:key = [Security.Cryptography.CngKey]::Create([Security.Cryptography.CngAlgorithm]::Rsa, "$name.Signing.$([guid]::NewGuid().ToString('N'))", $settings)

    [IO.File]::WriteAllBytes("$work\signer.cer", $signer.Export('Cert'))
    ($env:SIGNING_TOOL, $env:SIGNING_CERTIFICATE, $env:SIGNING_KEY, $env:SIGNING_TIMESTAMP) = "$sdk\signtool.exe", "$work\signer.cer", $key.KeyName, $Timestamp
}

function Close-Signer {
    if ($key) { $key.Delete() }
    ($env:SIGNING_TOOL, $env:SIGNING_CERTIFICATE, $env:SIGNING_KEY, $env:SIGNING_TIMESTAMP) = $null, $null, $null, $null
}

function Add-Signature([string]$file) {
    Invoke-Tool "Signing $file" { powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$repo\installer\sign.ps1" $file }
    Assert-Signature $file
}

function Assert-Signature([string]$file) {
    $signature = Get-AuthenticodeSignature $file
    if ($signature.SignerCertificate.Thumbprint -ne $signer.Thumbprint -or $signature.Status -in 'NotSigned', 'HashMismatch') { throw "$file is not signed: $($signature.StatusMessage)" }
}

function Add-Signatures($edition) {
    $app = $edition.App
    $package = $edition.Package
    Add-Signature "$app\$name.exe"
    Add-Signature "$app\$name.Elevation.exe"
    Add-Signature "$app\$name.Look.exe"
    if ($edition.Processor -eq 'arm64') { Add-Signature "$app\$name.Look.x64.exe" }
    Add-Signature "$package\$name.ExplorerCommand.dll"

    # The publisher of a package has to be the subject of its certificate, to the letter.
    $manifest = New-Object Xml.XmlDocument
    $manifest.PreserveWhitespace = $true
    $manifest.Load("$package\AppxManifest.xml")
    $manifest.Package.Identity.SetAttribute('Publisher', $signer.Subject)
    $manifest.Save("$package\AppxManifest.xml")

    Copy-Item "$($edition.Work)\menu\Menu.exe" $package
    Add-Signature "$package\Menu.exe"
    $packed = "$($edition.Work)\$name.msix"
    Invoke-Tool 'Making the package for the modern menu' { & "$sdk\makeappx.exe" pack /o /d $package /p $packed | Out-Null }
    Add-Signature $packed

    # The library is in the package now. The manifest stays beside it: the app reads there what the package is.
    Get-ChildItem $package -Exclude AppxManifest.xml | Remove-Item
    Move-Item $packed $package
}

# --- The archive. Its entries have slashes, which Compress-Archive of Windows PowerShell gets wrong.
function New-Archive($edition) {
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $edition.Archive = "$Output\$name-$version-$($edition.Processor)-portable.zip"
    if (Test-Path $edition.Archive) { Remove-Item $edition.Archive }
    $zip = [IO.Compression.ZipFile]::Open($edition.Archive, 'Create')
    try {
        foreach ($file in Get-ChildItem $edition.App -Recurse -File | Sort-Object FullName) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $file.FullName.Substring($edition.Work.Length + 1).Replace('\', '/'), 'Optimal')
        }
    }
    finally { $zip.Dispose() }
}

# --- The installer. Microsoft asks that whoever gets its parts agrees to its terms.
function New-Installer($edition) {
    $app = $edition.App
    $terms = "$($edition.Work)\terms.txt"
    Write-Text $terms (@(
        (Get-Content "$app\LICENSE.txt" -Raw).Trim()
        '-' * 80
        "Beside the app this installs parts of the Microsoft Windows App SDK, which stay under these terms of Microsoft. The licenses of all others whose work is in the app are in THIRD-PARTY-NOTICES.txt beside it."
        (Get-Content "$app\licenses\windows-app-sdk-license.txt" -Raw -Encoding UTF8).Trim()) -join "`n`n")
    $setup = "$Output\$name-$version-$($edition.Processor)-setup"
    $edition.Setup = "$setup.exe"
    $list = "$($edition.Work)\installer-files.txt"
    $defines = "/DApp=$app", "/DVersion=$version", "/DProcessor=$($edition.Processor)", "/DTerms=$terms", "/DOutput=$setup", "/DList=$list"
    if ($signer) { $defines += '/DSigned', "/Ssign=powershell.exe -NoProfile -ExecutionPolicy Bypass -File `$q$repo\installer\sign.ps1`$q `$f" }
    Invoke-Tool 'Making the installer' { & "$($tools.PkgTools_InnoSetup)\tools\ISCC.exe" /Qp @defines "$repo\installer\setup.iss" }
    if ($signer) { Assert-Signature $edition.Setup }

    # What the compiler says it put in is what the archive has.
    $inside = Get-Content $list -Encoding UTF8 | ConvertFrom-Csv -Delimiter "`t" | ForEach-Object { '{0} {1}' -f $_.SHA256Sum, ($_.SourceFilename -replace '^\\\\\?\\') }
    $published = Get-ChildItem $app -Recurse -File | ForEach-Object { '{0} {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.FullName }
    $apart = @(Compare-Object @($inside) @($published))
    if ($apart) { throw "The installer and the archive differ in $($apart.Count) files, such as $($apart[0].InputObject)" }
    $edition.Count = @($published).Count
}

try {
    if ($Certificate) {
        Open-Signer
        foreach ($edition in $editions) { Add-Signatures $edition }
    }
    foreach ($edition in $editions) {
        New-Archive $edition
        New-Installer $edition
    }
}
finally { Close-Signer }

# --- The sums, the manifests and the notes
$made = Get-Item ($editions | ForEach-Object { $_.Archive, $_.Setup })
$sums = $made | ForEach-Object { '{0} *{1}' -f (Get-FileHash $_ -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name }
# "sha256sum -c" takes the end of a line of Windows for a part of the name.
[IO.File]::WriteAllText("$Output\SHA256SUMS.txt", (($sums -join "`n") + "`n"))
& "$repo\installer\winget.ps1" -Version $version -Installers $editions -Page $page -Output "$Output\winget"

$changes = [regex]::Match((Get-Content "$repo\CHANGELOG.md" -Raw -Encoding UTF8), "(?ms)^## $([regex]::Escape($version))\b[^\n]*\n(.*?)(?=^## |\z)").Groups[1].Value.Trim()
if (-not $changes) { throw "CHANGELOG.md tells nothing of version $version" }
# The page of a release breaks a line at every line end.
$changes = $changes -replace '(?<=\S)\r?\n *(?![-*#\s])', ' '
$onSignature = if ($signer) { "The files are signed by ``$($signer.Subject)``." } else {
    'The files have no signature: Windows warns before it starts them, and shows your commands in the modern menu only in developer mode. ' +
    "Compare them with ``SHA256SUMS.txt``. [How to check and start them]($page/blob/v$version/docs/install.md#windows-warns-about-the-file)." }
$onProcessor = if ($editions.Count -gt 1) { "Files with ``x64`` in their names are for an Intel or AMD processor, those with ``arm64`` for Windows on ARM. [Which one do I have?]($page/blob/v$version/docs/install.md#what-you-need)`n`n" }
Write-Text "$Output\release-notes.md" "$changes`n`n$onProcessor$onSignature`n"

foreach ($file in $made) { '{0}  {1:N1} MB, {2} files' -f $file.Name, ($file.Length / 1MB), ($editions | Where-Object { $file.FullName -in $_.Archive, $_.Setup }).Count }
if ($signer) { 'SIGNED: the programs, the package for the modern menu and the installer' } else { 'NOT SIGNED: no certificate was given. The modern menu needs Windows in developer mode' }
$env:SIGNING_PASSWORD = $password
"RELEASE OK: $version in $Output"
