# Publishes the app as a release does, starts it and looks into its window for the texts, the items of the menus with their
# switches, the details of one of them, the page for one file, the menus of a file type and "Send to", the suggestions, how long all menus wait, the page for leftovers, the
# ready-made commands, the form of a new command, the page for new items, the history, the page for copies and the settings, and starts it once more meanwhile: a publish without the compiled XAML,
# the resources or the code behind a binding builds without an error and fails only here. All that is in English, whatever Windows speaks, and
# after it the window opens once in every other language there are texts in, and in that of Windows when the user has chosen none. Then the icon
# in the notification area looks at the menus once and ends, the program for looks asks an extension of Windows what it adds to a menu, the
# window talks to the helper for changes for all users, which refuses everybody else, and the library for the modern menu is asked for its
# commands as Explorer asks.
# Nothing is switched and nothing is registered, and what the app keeps goes to a temporary folder.
# -NoPublish checks the last publish again, and -Folder the app in another one, such as an unpacked release.
param([switch]$NoPublish, [string]$Folder)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$output = if ($Folder) { (Resolve-Path $Folder).Path } else { Join-Path $repo 'artifacts\publish' }

if (-not $NoPublish -and -not $Folder) {
    if (Test-Path $output) { Remove-Item $output -Recurse -Force }
    dotnet publish "$repo\src\Desktop\Desktop.csproj" --configuration Release --nologo --verbosity quiet --output $output
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

# An edition can only be tried on the Windows it is for, by a PowerShell for the same processor: that one loads the library for the modern menu.
[xml]$manifest = Get-Content "$output\ModernMenu\AppxManifest.xml" -Encoding UTF8
$processor = $manifest.Package.Identity.ProcessorArchitecture
$own = @{ AMD64 = 'x64'; ARM64 = 'arm64' }[$env:PROCESSOR_ARCHITECTURE]
if ($processor -ne $own) { throw "$output is for $processor, and this is a process for $own" }

function Get-Texts([string]$language) {
    [xml]$resources = Get-Content "$repo\src\Desktop\Strings\$language\Resources.resw" -Encoding UTF8
    $found = @{}
    foreach ($entry in $resources.root.data) { $found[$entry.name] = $entry.value }
    $found
}

$texts = Get-Texts 'en-US'

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$automation = [System.Windows.Automation.AutomationElement]
$descendants = [System.Windows.Automation.TreeScope]::Descendants

function Find-Named([string]$name) {
    $script:window.FindFirst($descendants, (New-Object System.Windows.Automation.PropertyCondition $automation::NameProperty, $name))
}

# The lines of the list by the keys they were read from, which the app gives as their ids.
function Find-Items {
    $lines = New-Object System.Windows.Automation.PropertyCondition $automation::ControlTypeProperty, ([System.Windows.Automation.ControlType]::ListItem)
    $script:window.FindAll($descendants, $lines) | Where-Object { $_.Current.AutomationId -like 'HK*\Software\Classes\*' -and $_.Current.Name }
}

function Wait-For([string]$what, [scriptblock]$condition) {
    $deadline = (Get-Date).AddSeconds(30)
    while ((Get-Date) -lt $deadline) {
        if ($app.HasExited) { throw ('The app ended with 0x{0:X8} before it showed {1}' -f $app.ExitCode, $what) }
        $found = & $condition
        if ($found) { return $found }
        Start-Sleep -Milliseconds 200
    }
    throw "The app did not show $what within 30 seconds"
}

$data = Join-Path ([IO.Path]::GetTempPath()) "WinContextMenuEditor.Smoke.$([guid]::NewGuid().ToString('N'))"

# Without a language it starts as for somebody new, who has no settings yet.
function Start-App([string]$language) {
    [void](New-Item $data -ItemType Directory)
    if ($language) { [IO.File]::WriteAllText("$data\settings.json", "{ `"Language`": `"$language`" }") }
    $env:WINCONTEXTMENUEDITOR_DATA = $data
    $script:app = Start-Process "$output\WinContextMenuEditor.exe" -PassThru
    $script:window = Wait-For "a window '$($texts.AppName)'" {
        # MainWindowHandle may be a helper window that Windows or another program opens in the process.
        $automation::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, (New-Object System.Windows.Automation.AndCondition `
            (New-Object System.Windows.Automation.PropertyCondition $automation::ProcessIdProperty, $app.Id), `
            (New-Object System.Windows.Automation.PropertyCondition $automation::NameProperty, $texts.AppName)))
    }
}

function Close-App {
    $window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    if (-not $app.WaitForExit(10000)) { throw 'The app did not end when its window was closed' }
    if ($app.ExitCode -ne 0) { throw ('The app ended with 0x{0:X8}' -f $app.ExitCode) }
}

function Clear-App {
    if ($app -and -not $app.HasExited) { $app.Kill(); $app.WaitForExit() }
    $env:WINCONTEXTMENUEDITOR_DATA = $null
    if (Test-Path $data) { Remove-Item $data -Recurse -Force }
}

try {
    Start-App 'en-US'
    [void](Wait-For "the text '$($texts.ClassicMenu)'" { Find-Named $texts.ClassicMenu })
    $items = @(Wait-For 'the items of the menus' { Find-Items })

    # Whoever starts it once more gets the window that is there.
    $second = Start-Process "$output\WinContextMenuEditor.exe" -PassThru
    if (-not $second.WaitForExit(15000)) { $second.Kill(); throw 'A second start opened a window of its own' }
    if ($second.ExitCode -ne 0) { throw ('The second start ended with 0x{0:X8}' -f $second.ExitCode) }

    $items[0].GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    $copyKey = $texts.CopyFieldFormat -f $texts.FieldKey
    [void](Wait-For "the details of '$($items[0].Current.Name)'" { Find-Named $copyKey })

    $switches = New-Object System.Windows.Automation.PropertyCondition $automation::ClassNameProperty, 'ToggleSwitch'
    foreach ($item in $items) {
        $switch = $item.FindFirst($descendants, $switches)
        if (-not $switch -or -not $switch.Current.Name) { throw "'$($item.Current.Name)' has no switch with a name" }
    }

    (Find-Named $texts.OneThing).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    [void](Wait-For 'the page for one file' { (Find-Named $texts.DropTitle) -and (Find-Named $texts.ChooseFile) })

    # The menus that are read apart from the others: of one type of file from other keys, "Send to" from the files of a folder.
    (Find-Named $texts.FileTypes).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    [void](Wait-For 'the menu of a file type' { (Find-Named $texts.FileTypesHint) -and @(Find-Items).Count -gt 0 })
    (Find-Named $texts.SendTo).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    [void](Wait-For 'the menu "Send to"' { (Find-Named $texts.SendToHint) -and (Find-Named $texts.DrivesInSendTo) })

    # Every Windows has something of its own that some have no use for.
    (Find-Named $texts.Suggestions).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    [void](Wait-For 'the suggestions' { (Find-Named $texts.OnlyIfUnused) -and (Find-Named $texts.SuggestedPrint) })

    # Whatever is installed, each menu asks something of Windows itself.
    (Find-Named $texts.Speed).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    (Wait-For 'the page for the speed' { Find-Named $texts.MeasureMenus }).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    foreach ($try in 1..4) { try { [void](Wait-For 'how long the menus wait' { Find-Named $texts.'SurveyedMenusTitle.Text' }); break } catch { if ($try -eq 4) { throw } } }

    (Find-Named $texts.Leftovers).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    [void](Wait-For 'the page for leftovers' { (Find-Named $texts.LeftoversHint) -and (Find-Named $texts.ShowTypes) })

    (Find-Named $texts.ReadyMadeCommands).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    [void](Wait-For 'the ready-made commands' { Find-Named $texts.ReadyMadePowerHint })

    (Find-Named $texts.Files).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    # A page has the same name.
    $newButton = New-Object System.Windows.Automation.AndCondition `
        (New-Object System.Windows.Automation.PropertyCondition $automation::NameProperty, $texts.'NewButton.Label'), `
        (New-Object System.Windows.Automation.PropertyCondition $automation::ControlTypeProperty, ([System.Windows.Automation.ControlType]::Button))
    (Wait-For 'the button for a new command' { $script:window.FindFirst($descendants, $newButton) }).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    $entry = Wait-For 'the kinds of new commands' {
        # A menu that opens is a window of its own.
        $ofApp = New-Object System.Windows.Automation.PropertyCondition $automation::ProcessIdProperty, $app.Id
        foreach ($top in $automation::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $ofApp)) {
            $found = $top.FindFirst($descendants, (New-Object System.Windows.Automation.PropertyCondition $automation::NameProperty, $texts.'NewCommandItem.Text'))
            if ($found) { return $found }
        }
    }
    $entry.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    [void](Wait-For 'the form of a new command' { Find-Named $texts.'ArgumentsHint.Text' })
    (Find-Named $texts.'CancelButton.Content').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()

    # The first time there is nothing to compare with.
    [void](Wait-For 'what it has seen of the menus' { Test-Path "$data\menus.json" })
    (Wait-For 'the menus again' { Find-Named $texts.News }).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    [void](Wait-For 'the page for new items' { (Find-Named $texts.NewsHint) -and (Find-Named $texts.NothingNew) })

    (Find-Named $texts.History).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    [void](Wait-For 'the history' { Find-Named $texts.'HistoryHint.Text' })

    (Find-Named $texts.Copies).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    [void](Wait-For 'the page for copies' { (Find-Named $texts.'MakeCopyHint.Text') -and (Find-Named $texts.'OpenCopyButton.Content') })

    # Nothing is asked of GitHub: the page is only looked at.
    $settings = New-Object System.Windows.Automation.AndCondition `
        (New-Object System.Windows.Automation.PropertyCondition $automation::NameProperty, $texts.'SettingsTitle.Text'), `
        (New-Object System.Windows.Automation.PropertyCondition $automation::ControlTypeProperty, ([System.Windows.Automation.ControlType]::ListItem))
    $window.FindFirst($descendants, $settings).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    [void](Wait-For 'the settings' { (Find-Named $texts.UpdateNotAsked) -and (Find-Named $texts.'RemovalCardTitle.Text') })
    foreach ($file in 'LICENSE.txt', 'THIRD-PARTY-NOTICES.txt') { if (-not (Test-Path "$output\$file")) { throw "The settings lead to $file, which is not there" } }

    Close-App
    if (-not (Test-Path "$data\window.json")) { throw 'The app did not keep where its window was' }
}
finally { Clear-App }

# What code sets, what the markup says, and a control of Windows that brings its own text have to be in the same language. Whoever has chosen none, or
# one there are no texts in any more, gets that of Windows, and English where there are none in that either.
$translations = @(Get-ChildItem "$repo\src\Desktop\Strings" -Directory | Where-Object Name -ne 'en-US' | ForEach-Object Name)
# The culture of PowerShell is no answer: its console falls back to English.
Add-Type -Name Languages -Namespace Smoke -MemberDefinition '[DllImport("kernel32.dll")] public static extern ushort GetUserDefaultUILanguage();'
$ofWindows = [Globalization.CultureInfo]::GetCultureInfo([int][Smoke.Languages]::GetUserDefaultUILanguage()).Name
if ($translations -notcontains $ofWindows) { $ofWindows = 'en-US' }
$expected = [ordered]@{ '' = $ofWindows; 'xx-XX' = $ofWindows }
foreach ($language in $translations) { $expected[$language] = $language }
foreach ($chosen in $expected.Keys) {
    $language = $expected[$chosen]
    $own = Get-Texts $language
    $others = @('en-US') + $translations | Where-Object { $_ -ne $language }
    try {
        Start-App $chosen
        [void](Wait-For "the menus in $language, with '$chosen' chosen" { (Find-Named $own.ClassicMenu) -and (Find-Named $own.'RefreshButton.Label') -and (Find-Named $own.'SettingsTitle.Text') })
        foreach ($other in $others) {
            $foreign = Get-Texts $other
            foreach ($key in 'ClassicMenu', 'RefreshButton.Label', 'SettingsTitle.Text') { if ($foreign[$key] -cne $own[$key] -and (Find-Named $foreign[$key])) { throw "The window in $language says '$($foreign[$key])' in $other" } }
        }
        Close-App
    }
    finally { Clear-App }
}

# The icon in the notification area, which is the same program without WinUI: it has to come up, look at the menus and end when it is told to,
# whether there is a taskbar for it or not. One that runs already stays, and then there is no room for another.
$checksIcon = -not (Get-CimInstance Win32_Process -Filter "Name='WinContextMenuEditor.exe'" | Where-Object { $_.CommandLine -like '*--icon*' })
if ($checksIcon) {
    $env:WINCONTEXTMENUEDITOR_DATA = $data
    $icon = Start-Process "$output\WinContextMenuEditor.exe" '--icon' -PassThru
    try {
        $deadline = (Get-Date).AddSeconds(40)
        while (-not (Test-Path "$data\menus.json")) {
            if ($icon.HasExited) { throw ('The icon ended with 0x{0:X8} before it had looked at the menus' -f $icon.ExitCode) }
            if ((Get-Date) -gt $deadline) { throw 'The icon did not look at the menus within 40 seconds' }
            Start-Sleep -Milliseconds 200
        }

        $code = (Start-Process "$output\WinContextMenuEditor.exe" '--end-icon' -PassThru -Wait).ExitCode
        if (-not $icon.WaitForExit(10000)) { throw "The icon did not end when it was told to: $code" }
        if ($icon.ExitCode -ne 0) { throw ('The icon ended with 0x{0:X8}' -f $icon.ExitCode) }
    }
    finally {
        if (-not $icon.HasExited) { $icon.Kill(); $icon.WaitForExit() }
        $env:WINCONTEXTMENUEDITOR_DATA = $null
        if (Test-Path $data) { Remove-Item $data -Recurse -Force }

        # What Windows writes down of an icon.
        Get-ChildItem 'HKCU:\Control Panel\NotifyIconSettings' -ErrorAction SilentlyContinue | Where-Object { $_.GetValue('ExecutablePath') -eq "$output\WinContextMenuEditor.exe" } | Remove-Item -Recurse
    }
}

# The program that the window has run the code of extensions.
function Start-Look([string]$file, [string]$question) {
    $look = [Diagnostics.ProcessStartInfo]::new("$output\$file", "extension $question")
    $look.UseShellExecute = $false
    $look.RedirectStandardInput = $look.RedirectStandardOutput = $true
    $look.StandardOutputEncoding = [Text.Encoding]::UTF8
    [Diagnostics.Process]::Start($look)
}

# It ends without an error also when it could load nothing, and says so.
function Read-Look([Diagnostics.Process]$looking) {
    $answer = $looking.StandardOutput.ReadToEndAsync()
    if (-not $looking.WaitForExit(30000)) { $looking.Kill(); throw 'The program for looks did not tell what an extension adds within 30 seconds' }
    $lines = @($answer.Result -split "`n" | Where-Object { $_ })
    if ($looking.ExitCode -ne 0 -or -not $lines) { throw ('The program for looks ended with 0x{0:X8}' -f $looking.ExitCode) }
    $told = $lines[-1] | ConvertFrom-Json
    if ($told.Error -or -not @($told.Lines | Where-Object Text)) { throw "The program for looks found nothing of an extension: $($lines[-1])" }
    $told.Lines
}

# "New" of Windows itself, which is only looked at. The program stays for as long as nobody reads what it writes.
$new = '{{D969A300-E7FF-11D0-A93B-00A0C90F2719}} Directory\Background "{0}"' -f $env:SystemRoot
$looking = Start-Look 'WinContextMenuEditor.Look.exe' $new

# On Windows for ARM64 there is another one, for the extensions of programs for x64. That of 7-Zip can be loaded by no other, where it is there.
if ($processor -eq 'arm64') {
    [void](Read-Look (Start-Look 'WinContextMenuEditor.Look.x64.exe' $new))
    $class = (Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Classes\*\shellex\ContextMenuHandlers\7-Zip' -ErrorAction SilentlyContinue).'(default)'
    $library = if ($class) { (Get-ItemProperty -LiteralPath "HKLM:\SOFTWARE\Classes\CLSID\$class\InprocServer32" -ErrorAction SilentlyContinue).'(default)' }
    if ($library -and (Test-Path -LiteralPath $library)) {
        $bytes = [IO.File]::ReadAllBytes($library)
        if ([BitConverter]::ToUInt16($bytes, [BitConverter]::ToInt32($bytes, 60) + 4) -eq 0x8664) { [void](Read-Look (Start-Look 'WinContextMenuEditor.Look.x64.exe' "$class * `"$PSCommandPath`"")) }
    }
}

# The helper answers to nobody but the window beside it. Whatever runs the code of others is refused like any other program.
$helper = "$output\WinContextMenuEditor.Elevation.exe"
$checksHelper = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if ($checksHelper) {
    foreach ($starter in $PID, $looking.Id) {
        $code = (Start-Process $helper "$starter $([guid]::NewGuid().ToString('N'))" -PassThru -Wait).ExitCode
        if ($code -ne 3) { throw "The helper ended with $code, not 3, when $((Get-Process -Id $starter).ProcessName) started it" }
    }
    if ($looking.HasExited) { throw 'The program for looks was gone before the helper could refuse it' }
}

if (-not (Read-Look $looking | Where-Object { $_.Text -and @($_.Entries).Count -gt 0 })) { throw 'The program for looks did not find the entries of the submenu for new files' }

if ($checksHelper) {
    $code = (Start-Process "$output\WinContextMenuEditor.exe" '--check-helper' -PassThru -Wait).ExitCode
    if ($code -ne 0) { throw "The window and the helper did not understand each other: $code" }
    if (Get-Process WinContextMenuEditor.Elevation -ErrorAction SilentlyContinue | Where-Object Path -eq $helper) { throw 'The helper stayed after the window had ended' }
}

# The package for the modern menu, not registered: the library alone answers that there is nothing to show where nothing is clicked.
$package = "$output\ModernMenu"
$class = $manifest.GetElementsByTagName('com:Class')[0]
$version = [version]$manifest.Package.Identity.Version
$shown = [Diagnostics.FileVersionInfo]::GetVersionInfo("$output\WinContextMenuEditor.exe").FileVersion
if ($version -ne [version]$shown) { throw "The package is of version $version, the app of $shown" }
$unpacked = $null
if (Test-Path "$package\WinContextMenuEditor.msix") {
    # A signed package is one file.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $unpacked = Join-Path ([IO.Path]::GetTempPath()) "WinContextMenuEditor.Smoke.$([guid]::NewGuid().ToString('N'))"
    [IO.Compression.ZipFile]::ExtractToDirectory("$package\WinContextMenuEditor.msix", $unpacked)
    [xml]$inside = Get-Content "$unpacked\AppxManifest.xml" -Encoding UTF8
    if ($inside.Package.Identity.Publisher -ne $manifest.Package.Identity.Publisher -or $inside.Package.Identity.Version -ne $manifest.Package.Identity.Version) { throw 'The signed package is not the one its manifest tells of' }
    $package = $unpacked
}
foreach ($file in $class.Path, $manifest.Package.Properties.Logo) { if (-not (Test-Path "$package\$file")) { throw "The package has no $file" } }
Add-Type @'
using System;
using System.Runtime.InteropServices;

public static class MenuLibrary
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryW(string file);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr library, string name);
    delegate int GetClassObject(ref Guid classId, ref Guid interfaceId, out IntPtr factory);
    delegate int CreateInstance(IntPtr self, IntPtr outer, ref Guid interfaceId, out IntPtr made);
    delegate int GetState(IntPtr self, IntPtr items, int mayBeSlow, out uint state);

    public static uint StateOf(string file, Guid classId)
    {
        IntPtr library = LoadLibraryW(file), factory, command;
        if (library == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
        Guid factoryId = new Guid("00000001-0000-0000-C000-000000000046"), commandId = new Guid("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9");
        Marshal.ThrowExceptionForHR(((GetClassObject)Marshal.GetDelegateForFunctionPointer(GetProcAddress(library, "DllGetClassObject"), typeof(GetClassObject)))(ref classId, ref factoryId, out factory));
        Marshal.ThrowExceptionForHR(((CreateInstance)Method(factory, 3, typeof(CreateInstance)))(factory, IntPtr.Zero, ref commandId, out command));
        uint state;
        Marshal.ThrowExceptionForHR(((GetState)Method(command, 7, typeof(GetState)))(command, IntPtr.Zero, 1, out state));
        return state;
    }

    static Delegate Method(IntPtr instance, int index, Type type)
    {
        return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), index * IntPtr.Size), type);
    }
}
'@
$state = [MenuLibrary]::StateOf("$package\$($class.Path)", $class.Id)
if ($state -ne 2) { throw "The library for the modern menu answered with the state $state, not that it is hidden" }

if ($unpacked) {
    # This process holds the library until it ends, so another one tidies up after it.
    Start-Process powershell.exe "-NoProfile -Command Wait-Process $PID; Remove-Item '$unpacked' -Recurse" -WindowStyle Hidden
}

$aboutIcon = if ($checksIcon) { 'icon comes and goes' } else { 'icon NOT checked: one is there already' }
$size = (Get-ChildItem $output -Recurse -File | Where-Object Extension -ne '.pdb' | Measure-Object Length -Sum).Sum / 1MB
$aboutHelper = if ($checksHelper) { 'helper answers' } else { 'helper NOT checked: without administrator rights Windows would ask' }
$aboutLanguages = "texts in $((@('en-US') + $translations) -join ' and '), $ofWindows when none is chosen"
'SMOKE OK: {0} classic items in view, {1}, {2}, {3}, menu library answers, {4:N0} MB without symbols' -f $items.Count, $aboutLanguages, $aboutHelper, $aboutIcon, $size
