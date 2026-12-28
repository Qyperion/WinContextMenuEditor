using AwesomeAssertions;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

/// <summary>An app of the Store that has a name to start it by gets the path of what was clicked, as any program.</summary>
public class StoreAppsTests
{
    private const string Folder = @"%LOCALAPPDATA%\Microsoft\WindowsApps\Tool_abc\";

    private readonly FakeSystem _system = new();

    /// <summary>As in the manifests of Notepad, Paint, Terminal, WSL and the like.</summary>
    [Theory]
    [InlineData(@"Tool\tool.exe", "", "tool.exe", "tool.exe")]
    [InlineData(@"Tool\tool.exe", @"Executable=""tool/TOOL.exe""", "other.exe", "other.exe")]
    [InlineData("wsl.exe", "", "bash.exe|wsl.exe", "wsl.exe")]
    [InlineData("tool.exe", "", "a.exe|b.exe", "a.exe")]
    [InlineData("Terminal.exe", @"Executable=""wt.exe""", "wt.exe", null)] // another program, which may want something else
    [InlineData("tool.exe", "", @"..\tool.exe", null)]
    [InlineData("tool.exe", "", "", null)]
    public void App_IsAProgram_WhereItHasANameOfItsOwn(string program, string of, string names, string? expected)
    {
        // Arrange
        AddPackage($"""
            <Application Id="Other" Executable="other.exe"><Extensions>{Alias("", "not-this.exe")}</Extensions></Application>
            <Application Id="App" Executable="{program}"><Extensions>{(names.Length > 0 ? Alias(of, names.Split('|')) : "")}<uap:Extension Category="windows.protocol"/></Extensions></Application>
            """);
        foreach (var name in names.Split('|'))
            _system.WithFile(Folder + name);

        // Act
        var app = AppsWith(@"shell:AppsFolder\Tool_abc!App").Single();

        // Assert
        app.Should().Be(new InstalledApp("Tool", expected is null ? @"shell:AppsFolder\Tool_abc!App" : Folder + expected, "") { IsStoreProgram = expected is not null });
        app.IsProgram.Should().Be(expected is not null);
    }

    [Fact]
    public void NameTheUserHasTurnedOff_StartsNothing()
    {
        // Arrange
        AddPackage($"""<Application Id="App" Executable="tool.exe"><Extensions>{Alias("", "tool.exe")}</Extensions></Application>""");

        // Act & Assert
        AppsWith(@"shell:AppsFolder\Tool_abc!App").Single().Program.Should().Be(@"shell:AppsFolder\Tool_abc!App");
    }

    [Theory]
    [InlineData(@"C:\Tools\tool.exe")]
    [InlineData(@"shell:AppsFolder\https://example.com/")]
    [InlineData(@"shell:AppsFolder\Gone_abc!App")]
    [InlineData(@"shell:AppsFolder\Tool_abc!Another")]
    public void WhateverElseTheStartMenuHas_StaysAsItIs(string program)
    {
        // Arrange
        AddPackage($"""<Application Id="App" Executable="tool.exe"><Extensions>{Alias("", "tool.exe")}</Extensions></Application>""");
        _system.WithFile(Folder + "tool.exe");

        // Act & Assert
        AppsWith(program).Should().Equal(new InstalledApp("Tool", program, ""));
        _system.HasNoPackageList = true;
        AppsWith(@"shell:AppsFolder\Tool_abc!App").Single().IsStoreProgram.Should().BeFalse("without the packages the app is opened as before");
    }

    /// <summary>A package may bring several apps, each with a picture of its own.</summary>
    [Fact]
    public void App_HasThePictureOfItsPackage_WithOrWithoutAName()
    {
        // Arrange
        AddPackage($"""
            <Application Id="Other"><uap:VisualElements Square44x44Logo="other.png"/></Application>
            <Application Id="App" Executable="tool.exe"><uap:VisualElements Square44x44Logo="tool.png"/><Extensions>{Alias("", "tool.exe")}</Extensions></Application>
            <Application Id="Bare"><uap:VisualElements/></Application>
            """);
        _system.WithFile(Folder + "tool.exe").WithFile(@"C:\Tool\tool.png").WithFile(@"C:\Tool\light-tool.png").WithFile(@"C:\Tool\other.png");

        // Act
        var (app, other, bare) = (AppsWith(@"shell:AppsFolder\Tool_abc!App").Single(), AppsWith(@"shell:AppsFolder\Tool_abc!Other").Single(), AppsWith(@"shell:AppsFolder\Tool_abc!Bare").Single());

        // Assert
        app.Picture.Should().Be(new AppPicture("Tool_abc!App", new ImageIcon(@"C:\Tool\tool.png", @"C:\Tool\light-tool.png")));
        (app.IsProgram, app.Icon).Should().Be((true, app.Picture!.Image));
        (other.IsProgram, other.Icon).Should().Be((false, new ImageIcon(@"C:\Tool\other.png")));
        bare.Icon.Should().BeNull();
        new InstalledApp("Editor", @"C:\editor.exe", "").Icon.Should().Be(new ModuleIcon(@"C:\editor.exe", 0));
    }

    private static string Alias(string of, params string[] names) =>
        $"""<uap3:Extension Category="windows.appExecutionAlias" {of} EntryPoint="Windows.FullTrustApplication"><uap3:AppExecutionAlias>{string.Concat(names.Select(name => $"""<desktop:ExecutionAlias Alias="{name}"/>"""))}</uap3:AppExecutionAlias></uap3:Extension>""";

    private void AddPackage(string applications) => _system.WithPackage(
        new InstalledPackage { FullName = "Tool_1", FamilyName = "Tool_abc", DisplayName = "Tool", InstallPath = @"C:\Tool" },
        $"""
        <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10" xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10" xmlns:uap3="http://schemas.microsoft.com/appx/manifest/uap/windows10/3" xmlns:desktop="http://schemas.microsoft.com/appx/manifest/desktop/windows10">
          <Applications>{applications}</Applications>
        </Package>
        """);

    private IReadOnlyList<InstalledApp> AppsWith(string program) => new StoreApps(new Apps(new InstalledApp("Tool", program, "")), _system, _system).OfCurrentUser();

    private sealed class Apps(params InstalledApp[] apps) : IInstalledApps
    {
        public IReadOnlyList<InstalledApp> OfCurrentUser() => apps;
    }
}
