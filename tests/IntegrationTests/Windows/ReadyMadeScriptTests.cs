using AwesomeAssertions;

using System.Runtime.InteropServices;
using System.Security.Cryptography;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>What the ready-made commands do to files. Names are chosen to do harm where one is taken for a part of a script, for a pattern or for a command.</summary>
public sealed class ReadyMadeScriptTests : IDisposable
{
    private const string Money = "$(calc)";
    private const string Pattern = "it's [1]";
    private const string Ampersand = "Q&A %TEMP% !L! `x`";
    private const string Question = "[Microsoft.VisualBasic.Interaction]::InputBox($d,$h,$n)";
    private const string Clipboard = "[Windows.Forms.Clipboard]::GetFileDropList()";
    private const string Message = "[void][Windows.Forms.MessageBox]::Show($e -join [char]10)";
    private const string ThemeKey = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    // PowerShell was seen to take longer than 20 seconds on a server that builds, and these scripts load more than that.
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(2);

    private readonly string _folder = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests. a & b.").FullName;

    public void Dispose() => TemporaryFolder.Delete(_folder);

    [Theory]
    [InlineData("ResizePictureTo1920", 1920, 1280)]
    [InlineData("ResizePictureTo1280", 1280, 853)]
    [InlineData("ResizePictureToHalf", 1200, 800)]
    public async Task Resized_IsBesideTheOriginal_AndTurnedAsItWas(string id, uint width, uint height)
    {
        // Arrange
        string[] pictures = [await PictureAsync(Money + ".jpg", 2400, 1600, orientation: 6), await PictureAsync(Pattern + ".png", 2400, 1600), await PictureAsync(Ampersand + ".bmp", 2400, 1600)];
        var before = Array.ConvertAll(pictures, HashOf);

        // Act
        var errors = await RunAsync(id, pictures);

        // Assert
        errors.Should().BeEmpty();
        Array.ConvertAll(pictures, HashOf).Should().Equal(before);
        foreach (var picture in pictures)
        {
            var made = await ReadAsync(Path.Combine(_folder, $"{Path.GetFileNameWithoutExtension(picture)} {width}{Path.GetExtension(picture)}"));
            (made.Width, made.Height, made.Orientation).Should().Be((width, height, picture == pictures[0] ? 6 : 1));
        }

        Names().Should().HaveCount(6);

        static string HashOf(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    }

    [Fact]
    public async Task Small_IsNotEnlarged_AndNothingIsWrittenOver()
    {
        // Arrange
        var picture = await PictureAsync("a.jpg", 300, 200);
        await File.WriteAllTextAsync(Path.Combine(_folder, "a 300.jpg"), "mine", TestContext.Current.CancellationToken);

        // Act
        await RunAsync("ResizePictureTo1920", picture);
        await RunAsync("ResizePictureTo1920", picture);

        // Assert
        Names().Should().BeEquivalentTo("a.jpg", "a 300.jpg", "a 300 (2).jpg", "a 300 (3).jpg");
        (await File.ReadAllTextAsync(Path.Combine(_folder, "a 300.jpg"), TestContext.Current.CancellationToken)).Should().Be("mine");
        (await ReadAsync(Path.Combine(_folder, "a 300 (3).jpg"))).Width.Should().Be(300);
    }

    /// <summary>The upper left quarter is another colour: it shows where that has gone.</summary>
    [Fact]
    public async Task Converted_IsTurnedTheRightWay()
    {
        // Arrange
        List<string> pictures = [];
        for (ushort orientation = 1; orientation <= 8; orientation++)
            pictures.Add(await PictureAsync($"{Pattern} {orientation}.jpg", 300, 200, orientation));

        // Act
        var errors = await RunAsync("ConvertPictureToPng", [.. pictures]);

        // Assert
        errors.Should().BeEmpty();
        List<(uint, uint, string)> made = [];
        foreach (var picture in pictures)
        {
            var read = await ReadAsync(Path.ChangeExtension(picture, ".png"));
            made.Add((read.Width, read.Height, read.Corner));
        }

        made.Should().Equal(
            (300, 200, "upper left"), (300, 200, "upper right"), (300, 200, "lower right"), (300, 200, "lower left"),
            (200, 300, "upper left"), (200, 300, "upper right"), (200, 300, "lower right"), (200, 300, "lower left"));
    }

    [Fact]
    public async Task ConvertedToJpeg_IsOnWhite_KeepsTheDate_AndLeavesAloneWhatIsOne()
    {
        // Arrange
        string[] pictures = [await PictureAsync(Money + ".png", 300, 200, isClear: true), await PictureAsync(Ampersand + ".tif", 300, 200, orientation: 6), await PictureAsync("b.jpg", 300, 200)];

        // Act
        var errors = await RunAsync("ConvertPictureToJpeg", pictures);

        // Assert
        errors.Should().BeEmpty();
        Names().Should().BeEquivalentTo(Money + ".png", Money + ".jpg", Ampersand + ".tif", Ampersand + ".jpg", "b.jpg");
        (await ReadAsync(Path.Combine(_folder, Money + ".jpg"))).LowerRight.Should().Be("white", "a JPEG has no transparency, and black would be a surprise");
        var turned = await ReadAsync(Path.Combine(_folder, Ampersand + ".jpg"));
        (turned.Width, turned.Corner, turned.Taken).Should().Be((200u, "upper right", Taken));
    }

    [Fact]
    public async Task WhatIsNoPicture_IsTold_AndTheOthersAreDone()
    {
        // Arrange
        var broken = Path.Combine(_folder, "broken.png");
        await File.WriteAllTextAsync(broken, "no picture", TestContext.Current.CancellationToken);

        // Act
        var errors = await RunAsync("ConvertPictureToJpeg", broken, await PictureAsync("a.png", 300, 200));

        // Assert
        errors.Should().ContainSingle().Which.Should().StartWith("broken.png: ").And.NotContain("Exception");
        Names().Should().BeEquivalentTo("broken.png", "a.png", "a.jpg");
    }

    /// <summary>These lines are the longest the app writes, and the classic menu has Windows start them.</summary>
    [Fact]
    public async Task LongestLine_IsStartedByTheClassicMenu()
    {
        // Arrange
        using var registry = new TemporaryRegistry();
        registry.Write(new RegistryLocation(Hive.CurrentUser, RegistryLocation.Classes));
        var picture = await PictureAsync(Pattern + " & " + Money + ".png", 300, 200);
        var longest = ReadyMade.All.SelectMany(item => item.Entries.Append(item.Command)).MaxBy(entry => entry.Settings.Line.Arguments.Length)!;
        var draft = new CommandDraft(longest.Settings with { Name = "Tool" });
        new ChangeWriter(registry).Write(new CommandPlanner(registry).Add(draft, [MenuPlace.AllFiles], Hive.CurrentUser, CommandPlanner.NewKeyName(draft), CommandMenus.Classic).Writes);

        // Act
        ClassicMenu.StartUnseen(registry, picture, "Tool", MenuPlace.AllFiles);

        // Assert
        longest.Id.Should().Be("ConvertPictureToJpeg");
        var made = Path.ChangeExtension(picture, ".jpg");
        for (var end = DateTime.UtcNow + Patience; !File.Exists(made) && DateTime.UtcNow < end; await Task.Delay(100, TestContext.Current.CancellationToken))
        {
        }

        File.Exists(made).Should().BeTrue();
    }

    [Fact]
    public async Task Links_LeadToWhatWasCopied()
    {
        // Arrange
        string[] names = [Money + ".jpg", Pattern + ".png", Ampersand + ".jpg"];
        var from = Directory.CreateDirectory(Path.Combine(_folder, "from")).FullName;
        var to = Directory.CreateDirectory(Path.Combine(_folder, "to [1] & $(calc)")).FullName;
        foreach (var name in names)
            await File.WriteAllTextAsync(Path.Combine(from, name), name, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(Directory.CreateDirectory(Path.Combine(from, "v1.2 " + Ampersand)).FullName, "inside.txt"), "inside", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(to, names[1]), "mine", TestContext.Current.CancellationToken);

        // Act
        var copied = Path.Combine(_folder, "copied.txt");
        await File.WriteAllLinesAsync(copied, Directory.GetFileSystemEntries(from), TestContext.Current.CancellationToken);
        var errors = await RunAsync("PasteAsLink", MenuPlace.DirectoryBackground, script => script.Replace(Clipboard, $"[IO.File]::ReadAllLines({TextOf(copied)})", StringComparison.Ordinal), to);

        // Assert
        errors.Should().BeEmpty();
        Directory.GetFileSystemEntries(to).Select(Path.GetFileName).Should().BeEquivalentTo(names[0], names[1], Pattern + " (2).png", names[2], "v1.2 " + Ampersand);
        (await File.ReadAllTextAsync(Path.Combine(to, names[1]), TestContext.Current.CancellationToken)).Should().Be("mine");
        (await File.ReadAllTextAsync(Path.Combine(to, "v1.2 " + Ampersand, "inside.txt"), TestContext.Current.CancellationToken)).Should().Be("inside");
        await File.WriteAllTextAsync(Path.Combine(from, names[2]), "changed", TestContext.Current.CancellationToken);
        (await File.ReadAllTextAsync(Path.Combine(to, names[2]), TestContext.Current.CancellationToken)).Should().Be("changed", "it is the same file");
    }

    [Theory]
    [InlineData("@()")]
    [InlineData("@('Z:\\gone [1].txt')")]
    public async Task LinkToNothing_IsTold(string copied)
    {
        // Act
        var errors = await RunAsync("PasteAsLink", MenuPlace.DirectoryBackground, script => script.Replace(Clipboard, copied, StringComparison.Ordinal), _folder);

        // Assert
        errors.Should().ContainSingle().Which.Should().NotBeNullOrWhiteSpace().And.NotContain("0x");
        Names().Should().BeEmpty();
    }

    [Fact]
    public async Task Selected_GoesToOneNewFolder()
    {
        // Arrange
        string[] names = [Money + ".jpg", Pattern + ".png", Ampersand + ".jpg"];
        var paths = Array.ConvertAll(names, name => Path.Combine(_folder, name));
        foreach (var path in paths)
            await File.WriteAllTextAsync(path, "x", TestContext.Current.CancellationToken);
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "v1.2")).FullName;
        Directory.CreateDirectory(Path.Combine(_folder, "New [1]"));

        // Act
        var errors = await RunAsync("MoveToNewFolder", MenuPlace.AllFiles, script => script.Replace(Question, "'New [1]'", StringComparison.Ordinal), [.. paths, folder]);

        // Assert
        errors.Should().BeEmpty();
        Names().Should().BeEquivalentTo("New [1]", "New [1] (2)");
        Directory.GetFileSystemEntries(Path.Combine(_folder, "New [1] (2)")).Select(Path.GetFileName).Should().BeEquivalentTo([.. names, "v1.2"]);
    }

    [Theory]
    [InlineData("''", 0)] // the user has changed their mind
    [InlineData("'a|b'", 1)]
    [InlineData("'New'", 1)]
    public async Task WhatCannotBeMoved_Stays(string answer, int errors)
    {
        // Arrange
        var path = Path.Combine(_folder, "used.txt");
        await using var used = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);

        // Act
        var told = await RunAsync("MoveToNewFolder", MenuPlace.AllFiles, script => script.Replace(Question, answer, StringComparison.Ordinal), path);

        // Assert
        told.Should().HaveCount(errors);
        Names().Should().Equal(["used.txt"], "an empty folder is of no use");
    }

    [Fact]
    public async Task Unblocked_HasNoMarkOfTheInternet()
    {
        // Arrange
        string[] paths = [.. new[] { Money, Pattern, Ampersand, "free" }.Select(name => Path.Combine(_folder, name + ".exe"))];
        foreach (var path in paths)
            await File.WriteAllTextAsync(path, "x", TestContext.Current.CancellationToken);
        foreach (var path in paths[..3])
            await File.WriteAllTextAsync(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n", TestContext.Current.CancellationToken);

        // Act
        var errors = await RunAsync("Unblock", paths);

        // Assert
        errors.Should().BeEmpty();
        paths.Should().AllSatisfy(path => File.Exists(path + ":Zone.Identifier").Should().BeFalse()).And.AllSatisfy(path => File.ReadAllText(path).Should().Be("x"));
    }

    [Fact]
    public async Task Theme_GoesThereAndBack()
    {
        // Arrange
        using var registry = new TemporaryRegistry();
        var key = new RegistryLocation(Hive.CurrentUser, "Theme");
        registry.Write(key, ("AppsUseLightTheme", 1, Microsoft.Win32.RegistryValueKind.DWord));

        // Act
        await SwitchAsync();
        var first = Values();
        await SwitchAsync();

        // Assert
        first.Should().Be((0, 0));
        Values().Should().Be((1, 1));

        // The programs that run are told that something has changed, and find that nothing has.
        Task SwitchAsync() => RunAsync("SwitchTheme", MenuPlace.DirectoryBackground, script => script.Replace(ThemeKey, $@"HKCU:\{registry.LocationOf(key).Path}", StringComparison.Ordinal), _folder);

        (int? Apps, int? Windows) Values() => (Value("AppsUseLightTheme"), Value("SystemUsesLightTheme"));

        int? Value(string name) => registry.Read(key)!.Values.TryGetValue(name, out var value) && value.Bytes is [var low, 0, 0, 0] ? low : null;
    }

    private static readonly DateTimeOffset Taken = new(2020, 5, 6, 7, 8, 9, TimeSpan.Zero);

    private static string TextOf(string path) => $"'{path.Replace("'", "''", StringComparison.Ordinal)}'";

    private IEnumerable<string> Names() => Directory.GetFileSystemEntries(_folder).Select(path => Path.GetFileName(path)).Where(name => name != "errors.txt");

    private Task<string[]> RunAsync(string id, params string[] paths) => RunAsync(id, MenuPlace.AllFiles, script => script, paths);

    /// <summary>Starts the command as the modern menu does.</summary>
    /// <param name="change">Puts an answer in the place of a question to the user, who is not there.</param>
    /// <returns>What it would have told the user.</returns>
    private async Task<string[]> RunAsync(string id, MenuPlace place, Func<string, string> change, params string[] paths)
    {
        var settings = ReadyMade.All.SelectMany(item => item.Entries.Append(item.Command)).Single(entry => entry.Id == id).Settings;
        var told = Path.Combine(_folder, "errors.txt");
        var script = change(settings.Line.Arguments).Replace(Message, $"[IO.File]::WriteAllLines({TextOf(told)},$e)", StringComparison.Ordinal);
        if (id is not "SwitchTheme")
            script.Should().Contain("errors.txt", "a message would wait for somebody");

        var launches = Trial.Of(settings with { Line = settings.Line with { Arguments = script } }, place, CommandMenus.Modern, paths);
        (await new Starter().StartAsync(launches, window: 0, Patience)).Should().Be(new StartOutcome(IsRefused: false, ExitCode: 0));

        var errors = File.Exists(told) ? await File.ReadAllLinesAsync(told, TestContext.Current.CancellationToken) : [];
        File.Delete(told);
        return errors;
    }

    private async Task<string> PictureAsync(string name, uint width, uint height, ushort orientation = 1, bool isClear = false)
    {
        var pixels = new uint[width * height];
        pixels.AsSpan().Fill(isClear ? 0u : 0xFF0000FF);
        for (var y = 0; y < height / 2; y++)
            pixels.AsSpan((int)(y * width), (int)width / 2).Fill(0xFFFF0000);

        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(Path.GetExtension(name) switch { ".jpg" => BitmapEncoder.JpegEncoderId, ".png" => BitmapEncoder.PngEncoderId, ".tif" => BitmapEncoder.TiffEncoderId, _ => BitmapEncoder.BmpEncoderId }, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, isClear ? BitmapAlphaMode.Straight : BitmapAlphaMode.Ignore, width, height, 96, 96, MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray());
        if (Path.GetExtension(name) is ".jpg" or ".tif")
        {
            await encoder.BitmapProperties.SetPropertiesAsync(new BitmapPropertySet
            {
                ["System.Photo.Orientation"] = new BitmapTypedValue(orientation, global::Windows.Foundation.PropertyType.UInt16),
                ["System.Photo.DateTaken"] = new BitmapTypedValue(Taken, global::Windows.Foundation.PropertyType.DateTime),
            });
        }

        await encoder.FlushAsync();
        var path = Path.Combine(_folder, name);
        await using var file = File.Create(path);
        await stream.GetInputStreamAt(0).AsStreamForRead().CopyToAsync(file, TestContext.Current.CancellationToken);
        return path;
    }

    private static async Task<Picture> ReadAsync(string path)
    {
        using var stream = new MemoryStream(await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        var decoder = await BitmapDecoder.CreateAsync(stream.AsRandomAccessStream());
        var pixels = (await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage)).DetachPixelData();
        var (width, height) = (decoder.PixelWidth, decoder.PixelHeight);
        var properties = await PropertiesAsync(decoder);
        var corner = new[] { ("upper left", 9u, 9u), ("upper right", width - 9, 9u), ("lower left", 9u, height - 9), ("lower right", width - 9, height - 9) }.Where(place => ColorAt(place.Item2, place.Item3) is "red").Select(place => place.Item1);
        return new Picture(width, height, properties.Orientation, corner.SingleOrDefault() ?? "", ColorAt(width - 9, height - 9), properties.Taken);

        string ColorAt(uint x, uint y) => pixels.AsSpan((int)(((y * width) + x) * 4), 4) switch
        {
            [> 200, > 200, > 200, 255] => "white",
            [< 50, _, > 200, 255] => "red",
            _ => "other",
        };
    }

    private static async Task<(int Orientation, DateTimeOffset? Taken)> PropertiesAsync(BitmapDecoder decoder)
    {
        try
        {
            var found = await decoder.BitmapProperties.GetPropertiesAsync(["System.Photo.Orientation", "System.Photo.DateTaken"]);
            return (found.TryGetValue("System.Photo.Orientation", out var orientation) ? (ushort)orientation.Value : 1, found.TryGetValue("System.Photo.DateTaken", out var taken) ? (DateTimeOffset)taken.Value : null);
        }
        catch (Exception exception) when (exception.HResult is unchecked((int)0x88982F41) or unchecked((int)0x88982F81)) // WINCODEC_ERR_PROPERTYNOTSUPPORTED, WINCODEC_ERR_UNSUPPORTEDOPERATION
        {
            return (1, null);
        }
    }

    private sealed record Picture(uint Width, uint Height, int Orientation, string Corner, string LowerRight, DateTimeOffset? Taken);
}
