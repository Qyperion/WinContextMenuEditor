using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Names;

public class FileClassNamesTests
{
    private const string Classes = @"HKLM\Software\Classes";
    private const string OfApp = "@{Viewer_1.0_x64__abc?ms-resource://Viewer/Resources/AppName}";

    private readonly FakeSystem _system = new();

    public FileClassNamesTests() => _system
        .WithText(OfApp, "Переглядач").WithText("@types.dll,-1", "Пакетний файл").WithText(@"@\\server\share\types.dll,-1", "From a server").WithText(@"@N:\types.dll,-1", "From a server")
        .WithFile(@"C:\Tools\zoom.exe", new FileDetails("Zoom Suite", "Makers", "Zoom")).WithFile(@"\\server\zoom.exe", new FileDetails("Zoom Suite", "Makers", "Zoom"))
        .WithFile(@"C:\Windows\System32\rundll32.exe", new FileDetails("Microsoft® Windows® Operating System", "Microsoft Corporation", "Windows host process (Rundll32)"))
        .WithFile(@"C:\Photo Viewer\viewer.dll", new FileDetails("Microsoft® Windows® Operating System", "Microsoft Corporation", "Windows Photo Viewer"))
        .NetworkDrive = 'N';

    /// <summary>What Windows shows of each is written down from its list of types and from its settings.</summary>
    [Theory]
    [InlineData("AppX1", OfApp, null, "Picture", null, "Переглядач")]
    [InlineData("ChromeHTML", "Google Chrome", null, "Chrome HTML Document", null, "Google Chrome")]
    [InlineData("AppX3", "Snip & Sketch", null, null, null, "Snip & Sketch")]
    [InlineData("batfile", null, "@types.dll,-1", "Windows Batch File", "\"%1\" %*", "Пакетний файл")]
    [InlineData("sheet", null, null, "Q&A Sheet ", null, "Q&A Sheet")]
    [InlineData("WinRAR", null, null, "WinRAR archive", @"C:\Tools\zoom.exe", "WinRAR archive")]
    [InlineData("Office", null, "@gone.dll,-1", "Office File", null, "Office File")]
    [InlineData("moba_auto_file", null, null, null, "\"C:\\Tools\\zoom.exe\" \"%1\"", "Zoom")]
    [InlineData("PhotoViewer", null, "@gone.dll,-1", null, """C:\Windows\System32\rundll32.exe "C:\Photo Viewer\viewer.dll", ImageView_Fullscreen %1""", "Windows Photo Viewer")]
    [InlineData("Panel", null, null, null, @"""C:\Windows\System32\rundll32.exe"" C:\Tools\zoom.exe,Open %1", "Zoom")]
    [InlineData("Uninstalled", null, null, null, """C:\Windows\System32\rundll32.exe "C:\Gone\viewer.dll",Open %1""", null)]
    [InlineData(@"Applications\zoom.exe", null, null, null, "\"C:\\Tools\\zoom.exe\" \"%1\"", "Zoom")]
    [InlineData("AppX2", "@{Gone_1.0_x64__abc?ms-resource://Gone/Resources/AppName}", null, null, null, null)]
    [InlineData("bare", null, null, "", null, null)]
    [InlineData("far", @"@\\server\share\types.dll,-1", @"@N:\types.dll,-1", null, @"\\server\zoom.exe ""%1""", null)]
    public void Class_IsCalledWhatWindowsCallsIt(string itsClass, string? app, string? type, string? value, string? command, string? expected)
    {
        // Arrange
        Register(itsClass, app, type, value, command);

        // Act
        var menu = _system.ReadCatalog(new CatalogScope(new FileType(".x"))).Type!;

        // Assert
        menu.Keys[0].Place.Name.Should().Be(expected);
        menu.Items.Should().NotBeEmpty().And.OnlyContain(item => item.Places[0].Name == expected);
        _system.Asked.Where(asked => asked.StartsWith("@N", StringComparison.Ordinal) || asked.StartsWith("@\\\\", StringComparison.Ordinal)).Should().BeEmpty("nobody has to wait for a server, or to sign in to it");
    }

    [Theory]
    [InlineData("*")]
    [InlineData("exefile")]
    [InlineData(".x")]
    [InlineData(@"SystemFileAssociations\.x")]
    [InlineData(@"SystemFileAssociations\image")]
    public void PlaceThisAppHasItsOwnWordsFor_GetsNoOtherName(string place)
    {
        // Arrange
        _system.Registry.Add($@"{Classes}\{place}", ("", "Something")).Add($@"{Classes}\{place}\shell\Count\command", ("", "count.exe")).Add($@"{Classes}\.x");

        // Act
        var items = _system.WithFileType(".x").ReadCatalog(new CatalogScope(HasAllTypes: true)).AllItems.ToList();

        // Assert
        items.Should().ContainSingle().Which.Places.Should().ContainSingle().Which.Name.Should().BeNull();
    }

    /// <summary>What Windows calls a class changes with its language, and with an update of the program.</summary>
    [Fact]
    public void Name_IsOnlyForReading()
    {
        // Arrange
        Register("batfile", app: null, type: null, value: null, command: "tool.exe");
        var before = OfClass();

        // Act
        _system.Registry.Add($@"{Classes}\batfile", ("FriendlyTypeName", "@types.dll,-1"));
        var after = OfClass();

        // Assert
        (before.Places[0].Name, after.Places[0].Name).Should().Be((null, "Пакетний файл"));
        (after.Id, after.Name, CopyIds.Of(after)).Should().Be((before.Id, before.Name, CopyIds.Of(before)));
        after.Places.Should().Equal(before.Places);
        foreach (var words in new[] { "пакетний", "batfile" })
            SearchQuery.Parse(words)!.Matches(after).Should().BeTrue();

        MenuItem OfClass() => _system.ReadCatalog(new CatalogScope(HasAllTypes: true)).ItemsOfTypes.Should().ContainSingle().Subject;
    }

    [Fact]
    public void ClassOfManyTypes_IsAskedForItsNameOnce()
    {
        // Arrange
        Register("batfile", app: null, type: "@types.dll,-1", value: null, command: "tool.exe");
        foreach (var extension in new[] { ".y", ".z" })
            _system.WithFileType(extension, "batfile").Registry.Add($@"{Classes}\{extension}");

        // Act
        _system.ReadCatalog(new CatalogScope(new FileType(".y"), HasAllTypes: true));

        // Assert
        _system.Asked.Should().ContainSingle(asked => asked == "@types.dll,-1");
    }

    private void Register(string itsClass, string? app, string? type, string? value, string? command)
    {
        var key = $@"{Classes}\{itsClass}";
        _system.WithFileType(".x", itsClass).Registry.Add($@"{Classes}\.x").Add($@"{key}\shell\open\command", ("", command ?? "gone.exe"));
        if (value is not null)
            _system.Registry.Add(key, ("", value));
        if (type is not null)
            _system.Registry.Add(key, ("FriendlyTypeName", type));
        if (app is not null)
            _system.Registry.Add($@"{key}\Application", ("ApplicationName", app));
    }
}
