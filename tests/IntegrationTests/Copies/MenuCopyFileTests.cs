using AwesomeAssertions;

using System.Text;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows.Copies;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Copies;

public sealed class MenuCopyFileTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;

    private string Path => System.IO.Path.Combine(_root, "Меню.wcmecopy");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Copy_ComesBackAsItWas_AndIsKnownForOnesOwn()
    {
        // Arrange
        var copy = Copy() with { IsPartial = true };

        // Act
        MenuCopyFile.Write(Path, copy);
        MenuCopyFile.Write(Path, copy); // over the old one
        var opened = MenuCopyFile.Read(Path);

        // Assert
        opened.IsOwn.Should().BeTrue();
        opened.Copy.Should().BeEquivalentTo(copy, options => options.PreferringRuntimeMemberTypes());
        File.ReadAllText(Path).Should().Contain("Мій пункт", "a person can read it");
        Directory.GetFiles(_root).Should().ContainSingle();
    }

    [Theory]
    [InlineData(@"C:\\tool.exe", @"C:\\evil.exe")]
    [InlineData("\"THERE\"", "\"HERE\"")]
    public void CopySomebodyHasChanged_IsNoLongerOnesOwn(string old, string changed)
    {
        // Arrange
        Write(text => text.Replace(old, changed, StringComparison.Ordinal));

        // Act & Assert
        MenuCopyFile.Read(Path).IsOwn.Should().BeFalse();
    }

    [Theory]
    [InlineData("no seal", "\"seal\": \"", "\"seal\": \"AAAA")]
    [InlineData("an empty seal", null, "\"seal\": \"\"")]
    public void CopyWithTheSealOfNobody_IsFromElsewhere(string what, string? old, string changed)
    {
        // Arrange
        Write(text => old is null ? System.Text.RegularExpressions.Regex.Replace(text, "\"seal\": \"[^\"]*\"", changed, System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1)) : text.Replace(old, changed, StringComparison.Ordinal));

        // Act & Assert
        MenuCopyFile.Read(Path).IsOwn.Should().BeFalse(what);
    }

    /// <summary>The first version of the app refuses whatever it does not know, and its seal goes by every letter.</summary>
    [Fact]
    public void WholeCopy_IsWrittenAsTheFirstVersionDid()
    {
        // Arrange
        const string old = """
            {
              "format": "WinContextMenuEditor copy of the menus",
              "version": 1,
              "seal": "",
              "copy": {
                "origin": {
                  "time": "0001-01-01T00:00:00+00:00",
                  "computer": "HERE",
                  "windows": "Windows 11",
                  "app": "1.0.0"
                },
                "items": [
                  {
                    "kind": "firstMenu",
                    "menu": "Classic"
                  },
                  {
                    "kind": "orderOfNew",
                    "extensions": [
                      ".txt"
                    ],
                    "isKept": true
                  }
                ]
              }
            }
            """;
        var copy = new MenuCopy(new CopyOrigin(default, "HERE", "Windows 11", "1.0.0"), [new CopiedFirstMenu(MenuKind.Classic), new CopiedOrder([".txt"], IsKept: true)]);

        // Act
        MenuCopyFile.Write(Path, copy);
        var written = File.ReadAllText(Path);

        // Assert
        System.Text.RegularExpressions.Regex.Replace(written, "\"seal\": \"[^\"]*\"", "\"seal\": \"\"", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1)).ReplaceLineEndings().Should().Be(old.ReplaceLineEndings());
    }

    [Theory]
    [InlineData("whole", 1)]
    [InlineData("partial", 2)]
    [InlineData("with the entries of an app", 2)]
    [InlineData("with a switch of the menu", 3)]
    [InlineData("of the menu that can be arranged", 3)]
    [InlineData("with what the user has of locked items", 4)]
    [InlineData("with what could not be in it", 5)]
    [InlineData("with a command of programs that the user has only with Shift", 6)]
    public void CopyTheFirstVersionCannotRead_SaysThatItIsNewer(string which, int version)
    {
        // Arrange
        var copy = which switch
        {
            "partial" => Copy() with { IsPartial = true },
            "whole" => Copy(),
            "of the menu that can be arranged" => Copy() with { HasArrangedMenu = true },
            "with what the user has of locked items" => Copy() with { HasArrangedMenu = true, HasItemsLockedForAll = true, Items = [new CopiedClassic("exefile", "shell", "runas", [new CopiedPart(IsForAll: false, IsAside: false, new CopiedKey("", [], []))], [])] },
            "with what could not be in it" => Copy() with { LeftOut = [@"Classic\exefile\shell\Mine"] },
            "with a command of programs that the user has only with Shift" => Copy() with
            {
                HasItemsLockedForAll = true,
                Items = [new CopiedClassic("exefile", "shell", "runas", [new CopiedPart(IsForAll: false, IsAside: false, new CopiedKey("", [new CopiedValue("Extended", RegistryValueType.Text, "", Bytes: null)], []))], [])],
            },
            "with a switch of the menu" => Copy() with { Items = [new CopiedMenuSwitch(@"verbs\sendto", IsOn: true, "Надіслати"), new CopiedMenuSwitch("ShowMore", IsOn: false, Name: null)] },
            _ => Copy() with { Items = [new CopiedAppMenu("7-Zip", [new CopiedSwitch("ContextMenu", 0xC0000000, IsOn: false)])] },
        };

        // Act
        MenuCopyFile.Write(Path, copy);
        var opened = MenuCopyFile.Read(Path);

        // Assert
        File.ReadAllText(Path).Should().Contain($"\"version\": {version},");
        opened.IsOwn.Should().BeTrue();
        opened.Copy.Should().BeEquivalentTo(copy, options => options.PreferringRuntimeMemberTypes());
    }

    [Theory]
    [InlineData("nothing", "", CopyFailure.NotACopy)]
    [InlineData("a text", "Hello", CopyFailure.NotACopy)]
    [InlineData("other data", "{\"name\": 1}", CopyFailure.NotACopy)]
    [InlineData("a list", "[1]", CopyFailure.NotACopy)]
    [InlineData("the format of something else", "{\"format\": \"Other\", \"version\": 1}", CopyFailure.NotACopy)]
    [InlineData("a version that is none", "{\"format\": \"WinContextMenuEditor copy of the menus\", \"version\": 0}", CopyFailure.NotACopy)]
    [InlineData("nothing but the start", "{\"format\": \"WinContextMenuEditor copy of the menus\", \"version\": 1}", CopyFailure.Damaged)]
    public void OtherFile_IsRefused(string what, string text, CopyFailure expected)
    {
        // Arrange
        File.WriteAllText(Path, text);

        // Act & Assert
        FailureOf().Should().Be(expected, what);
    }

    [Theory]
    [InlineData("a newer version", "\"version\": 1", "\"version\": 7, \"unknown\": {}", CopyFailure.Newer)]
    [InlineData("something nobody knows", "\"kind\": \"classic\"", "\"kind\": \"service\"", CopyFailure.Damaged)]
    [InlineData("a property nobody knows", "\"kind\": \"classic\",", "\"kind\": \"classic\", \"run\": true,", CopyFailure.Damaged)]
    [InlineData("a property twice", "\"place\": \"*\",", "\"place\": \"*\", \"place\": \"Drive\",", CopyFailure.Damaged)]
    [InlineData("nothing in the place of an item", "\"items\": [", "\"items\": [ null,", CopyFailure.Damaged)]
    [InlineData("nothing in the place of a name", "\"name\": \"Tool\"", "\"name\": null", CopyFailure.Damaged)]
    [InlineData("half a letter", @"C:\\tool.exe", @"\ud800", CopyFailure.Damaged)]
    [InlineData("a key outside of the menus", "\"place\": \"*\"", "\"place\": \"CLSID\"", CopyFailure.Foreign)]
    public void DoctoredCopy_IsRefused(string what, string old, string changed, CopyFailure expected)
    {
        // Arrange
        Write(text =>
        {
            text.Should().Contain(old);
            return text.Replace(old, changed, StringComparison.Ordinal);
        });

        // Act & Assert
        FailureOf().Should().Be(expected, what);
    }

    [Fact]
    public void CopyThatIsCutShort_IsRefused()
    {
        // Arrange
        Write(text => text[..(text.Length / 2)]);

        // Act & Assert
        FailureOf().Should().Be(CopyFailure.Damaged);
    }

    [Fact]
    public void CopyWithKeysWithoutEnd_IsRefused()
    {
        // Arrange
        const string inner = "{\"name\":\"a\",\"values\":[],\"keys\":[";
        Write(text => text.Replace("\"keys\": []", $"\"keys\": [{string.Concat(Enumerable.Repeat(inner, 5000))}{string.Concat(Enumerable.Repeat("]}", 5000))}]", StringComparison.Ordinal));

        // Act & Assert
        FailureOf().Should().Be(CopyFailure.Damaged);
    }

    [Fact]
    public void FileTooLarge_IsNotEvenRead()
    {
        // Arrange
        using (var file = File.Create(Path))
            file.SetLength(64L * 1024 * 1024 + 1);

        // Act & Assert
        FailureOf().Should().Be(CopyFailure.TooLarge);
    }

    [Fact]
    public void FileThatCannotBeWritten_LeavesTheOldOne()
    {
        // Arrange
        MenuCopyFile.Write(Path, Copy());
        var before = File.ReadAllBytes(Path);
        using var open = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read);

        // Act
        var write = () => MenuCopyFile.Write(Path, Copy());

        // Assert
        write.Should().Throw<Exception>().Which.Should().Match(exception => exception is IOException || exception is UnauthorizedAccessException);
        File.ReadAllBytes(Path).Should().Equal(before);
        Directory.GetFiles(_root).Should().ContainSingle();
    }

    [Fact]
    public void Origin_NamesTheComputerAndWindows()
    {
        // Act
        var origin = ThisComputer.Origin(TimeProvider.System);

        // Assert
        origin.Computer.Should().Be(Environment.MachineName);
        origin.Windows.Should().MatchRegex(@"^Windows 1[01] \S+ \(\d+\.\d+\)$");
        origin.App.Should().MatchRegex(@"^\d+\.\d+\.\d+$");
        ThisComputer.Profile.Should().NotEndWith(@"\").And.Contain(@"\");
    }

    private static MenuCopy Copy()
    {
        var key = new CopiedKey("", [Text("", "Мій пункт"), new CopiedValue("Odd", (RegistryValueType)0x20000, null, [1, 2, 3])], [new CopiedKey("command", [Text("", @"C:\tool.exe ""%1""")], [])]);
        return new MenuCopy(
            new CopyOrigin(new DateTimeOffset(2026, 12, 23, 1, 2, 3, TimeSpan.FromHours(2)), "THERE", "Windows 11", "1.0.0"),
            [
                new CopiedClassic("*", "shell", "Tool", [new CopiedPart(true, false, key), new CopiedPart(false, false, key)], []),
                new CopiedClassic("*", @"shellex\ContextMenuHandlers", "Ext", [new CopiedPart(false, true, new CopiedKey("", [Text("", "{ABCDEF01-2222-3333-4444-555555555555}")], []))], [new CopiedMark(true, Text("{ABCDEF01-2222-3333-4444-555555555555}", ""))]),
                new CopiedModern("WinContextMenuEditor.Tool", key), new CopiedModernMenu([Text("MUIVerb", "Menu")]),
                new CopiedPackaged(@"Tool_8wekyb3d8bbwe\{abcdef01-2222-3333-4444-666666666666}", Guid.Parse("{ABCDEF01-2222-3333-4444-666666666666}"), "Packaged", App: null, []),
                new CopiedStoreCommand("Windows.ModernShare", []),
                new CopiedNewFile(".new", "WinContextMenuEditor.new", Text("", "New"), [new CopiedTemplate(false, false, false, key)]),
                new CopiedFile(MenuFolder.SendTo, "a.lnk", FileAttributes.Hidden | FileAttributes.Archive, "Title", null, new CopiedShortcut(@"<USERPROFILE>\a.exe", "", "", true)),
                new CopiedFile(MenuFolder.WinX, @"Group1\1 - a.lnk.off", FileAttributes.None, null, [1, 2], null),
                new CopiedOpenWith("tool.exe", null, []),
                new CopiedBlock([new CopiedMark(false, Text("{ABCDEF01-2222-3333-4444-777777777777}", "x"))]),
                new CopiedPolicy(MenuPolicy.NoStoreInOpenWith, true), new CopiedFirstMenu(MenuKind.Classic), new CopiedOrder([".new", "Folder"], true),
            ]);
    }

    private static CopiedValue Text(string name, string text) => new(name, RegistryValueType.Text, text, Bytes: null);

    /// <summary>Writes a copy with something else in it than the app wrote.</summary>
    private void Write(Func<string, string> change)
    {
        MenuCopyFile.Write(Path, Copy());
        File.WriteAllText(Path, change(File.ReadAllText(Path)), Encoding.UTF8);
    }

    private CopyFailure FailureOf()
    {
        var read = () => MenuCopyFile.Read(Path);
        return read.Should().Throw<CopyException>().Which.Failure;
    }
}
