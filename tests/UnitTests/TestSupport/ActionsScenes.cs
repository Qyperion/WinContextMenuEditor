using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>A Windows that has the submenu "AI actions", as the updates of the end of 2026 leave it.</summary>
internal static class ActionsScenes
{
    /// <summary>Its number is that of the United States.</summary>
    public const string Region = @"HKLM\Software\Microsoft\Windows\CurrentVersion\Control Panel\DeviceRegion";

    public const string Family = "MicrosoftWindows.Client.CBS_cw5n1h2txyewy";
    public const string Text = @"\SystemApps\MicrosoftWindows.Client.FileExp_cw5n1h2txyewy\resources.pri?ms-resource://MicrosoftWindows.Client.FileExp/FileExplorerExtensions/Resources/SmartActionsButtonText}";

    public const string Manifest = """<Package><Applications><Application Id="ActionRuntime" Executable="AppActions.exe"><Extensions><ComServer><ExeServer Executable="AppActions.exe" DisplayName="ActionFX COM Server"><Class Id="C36FEF7E-35F3-4192-9F2C-AF1FD425FB85" DisplayName="ActionFXRuntime" /></ExeServer></ComServer></Extensions></Application></Applications></Package>""";

    /// <summary>The policy as the file of Windows has it, beside another one.</summary>
    public const string Policies = """
        { "$schema": "x", "version": "1.0", "policies": [
          { "$comment": "Manage Recall", "guid": "{12c807e4-a5a4-4965-b980-531c108eb39e}", "defaultState": "disabled", "conditions": { "region": { "enabled": ["US"] } } },
          { "$comment": "Recommended actions show in File Explorer and Desktop", "guid": "{f3a8c2d4-5b7e-4c9a-8f3d-1e2b3c4d5e6f}", "defaultState": "enabled", "conditions": { "region": { "disabled": ["AT", "CH", "PL"] } } } ] }
        """;

    public static readonly string PoliciesFile = Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\IntegratedServicesRegionPolicySet.json");

    /// <param name="letters">Those of the region the computer was set up for.</param>
    public static FakeSystem WithActions(this FakeSystem system, string letters = "US", string policies = Policies, string manifest = Manifest, string family = Family)
    {
        system.Registry.Add(Region, ("DeviceRegion", 244));
        system.Regions[244] = letters;
        return system.WithOnDisk(PoliciesFile, text: policies)
            .WithPackage(new InstalledPackage { FullName = "MicrosoftWindows.Client.CBS_1", FamilyName = family, DisplayName = "Windows Feature Experience Pack" }, manifest);
    }

    /// <summary>The same with the text that Windows itself has for it.</summary>
    public static FakeSystem WithTextOfActions(this FakeSystem system, string text) => system.WithText(Environment.ExpandEnvironmentVariables("@{%SystemRoot%") + Text, text);
}
