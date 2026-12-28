using AwesomeAssertions;

using System.Net;
using System.Net.Sockets;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class SignaturesTests : IDisposable
{
    private const string Name = "Програми Ltd.";

    private static readonly string Library = typeof(object).Assembly.Location;

    private readonly string _root = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;
    private readonly Signatures _signatures = new();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData("notepad.exe")]
    [InlineData("shell32.dll")]
    public void FileOfWindows_IsSignedByACatalog(string name)
    {
        // Act
        var signature = _signatures.Of(Path.Combine(Environment.SystemDirectory, name));

        // Assert
        signature.Should().Be(new FileSignature(SignatureState.Valid, "Microsoft Windows"));
    }

    [Fact]
    public void FileOfAPackage_IsSignedByTheCatalogOfThePackage()
    {
        // Arrange
        const string catalog = @"AppxMetadata\CodeIntegrity.cat";
        var (package, file) = new UserPackages().OfCurrentUser().Select(package => package.InstallPath).OfType<string>().Where(folder => File.Exists(Path.Combine(folder, catalog)))
            .SelectMany(folder => new DirectoryInfo(folder).EnumerateFiles("*.dll").OrderBy(library => library.Length).Take(3).Select(library => (folder, library.FullName)))
            .FirstOrDefault(entry => IsSignedByNobodyElse(entry.FullName));
        Assert.SkipWhen(package is null, "No package with a library that has no other signature is installed.");
        Directory.CreateDirectory(Path.Combine(_root, "AppxMetadata"));
        File.Copy(Path.Combine(package, catalog), Path.Combine(_root, catalog));

        // Act
        var signature = _signatures.Of(CopyOf(file, "bin"));

        // Assert
        signature!.State.Should().Be(SignatureState.Valid, "Windows has checked {0} when it was installed", file);
        signature.Signer.Should().NotBeNullOrEmpty();
        _signatures.Of(file).Should().Be(signature);

        // Beside no catalog its own signature and the catalogs of Windows are all there is.
        bool IsSignedByNobodyElse(string library)
        {
            var copy = CopyOf(library, "alone");
            var isSo = _signatures.Of(copy)!.State is SignatureState.None;
            File.Delete(copy);
            return isSo;
        }
    }

    [Fact]
    public void SignedLibrary_NamesWhoSignedIt_UntilItIsChanged()
    {
        // Arrange
        var copy = CopyOf(Library);

        // Act
        var before = _signatures.Of(copy);
        Change(copy);
        var after = _signatures.Of(copy);

        // Assert
        before!.State.Should().Be(SignatureState.Valid);
        before.Signer.Should().NotBeNullOrEmpty();
        after!.State.Should().Be(SignatureState.Invalid);
    }

    [Fact]
    public void NameThatNobodyVouchesFor_IsNotTakenForTrue_AndNobodyIsAsked()
    {
        // Arrange
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var copy = CopyOf(GetType().Assembly.Location);
        OwnSignature.Sign(copy, Name, new Uri($"http://{server.LocalEndpoint}/"));

        // Act
        var before = _signatures.Of(copy);
        Change(copy);
        var after = _signatures.Of(copy);

        // Assert
        before.Should().Be(new FileSignature(SignatureState.Unconfirmed, Name));
        after!.State.Should().Be(SignatureState.Invalid);
        server.Pending().Should().BeFalse("the certificate names a server for each thing Windows could want to know");
    }

    [Fact]
    public void NameInASignature_CanBeRead_WhateverItIsMadeOf()
    {
        // Arrange
        var copy = CopyOf(GetType().Assembly.Location);
        OwnSignature.Sign(copy, $"Tool Makers”\u202E\r\n\r\n{new string('x', 200)}", new Uri("http://127.0.0.1/"));

        // Act
        var signer = _signatures.Of(copy)!.Signer;

        // Assert
        signer.Should().StartWith("Tool Makers”\uFFFD xxx").And.Contain(" … ").And.HaveLength(102);
    }

    [Fact]
    public void SignatureThatCannotBeRead_IsNotValid()
    {
        // Arrange
        var copy = CopyOf(GetType().Assembly.Location);
        var length = new FileInfo(copy).Length;
        OwnSignature.Sign(copy, Name, new Uri("http://127.0.0.1/"));
        var bytes = File.ReadAllBytes(copy);
        bytes.AsSpan((int)length + 40, 60).Clear();
        File.WriteAllBytes(copy, bytes);

        // Act
        var signature = _signatures.Of(copy);

        // Assert
        signature!.State.Should().Be(SignatureState.Invalid);
    }

    [Fact]
    public void FileWithoutASignature_HasNone()
    {
        // Arrange
        var script = Path.Combine(_root, "Скрипт.bat");
        File.WriteAllText(script, "echo");

        // Act & Assert
        _signatures.Of(GetType().Assembly.Location).Should().Be(new FileSignature(SignatureState.None, Signer: null));
        _signatures.Of(script).Should().Be(new FileSignature(SignatureState.None, Signer: null));
    }

    [Theory]
    [InlineData(0, 0, true, SignatureState.Valid)]
    [InlineData(0x800B0100, 0x800B0100, false, null)] // no signature
    [InlineData(0x800B0100, 0x80096010, false, SignatureState.Invalid)] // one that cannot be read
    [InlineData(0x800B0003, 0, false, null)] // no kind of file that is signed
    [InlineData(0x80096010, 0, true, SignatureState.Invalid)] // changed
    [InlineData(0x800B0111, 0, true, SignatureState.Invalid)] // distrusted
    [InlineData(0x800B010C, 0, true, SignatureState.Invalid)] // taken back
    [InlineData(0x800B0101, 0, true, SignatureState.Unconfirmed)] // out of date
    [InlineData(0x800B0109, 0, true, SignatureState.Unconfirmed)] // an unknown root
    [InlineData(0x800B010A, 0, true, SignatureState.Unconfirmed)] // an issuer that would have to be looked for
    [InlineData(0x8009200D, 0, false, SignatureState.Invalid)]
    public void AnswerOfWindows_IsTakenForWhatItMeans(uint result, uint lastError, bool hasSigner, SignatureState? expected)
    {
        // Act & Assert
        Signatures.StateOf(unchecked((int)result), unchecked((int)lastError), hasSigner).Should().Be(expected);
    }

    [Theory]
    [InlineData(SignatureState.Valid, "83564403-0B26-46B8-9D84-040F43691D31", true)]
    [InlineData(SignatureState.Unconfirmed, "83564403-0B26-46B8-9D84-040F43691D31", false)]
    [InlineData(SignatureState.Valid, "Tool Makers", false)]
    [InlineData(SignatureState.None, null, false)]
    public void AppOfTheStore_IsToldByTheNumberOfItsMaker(SignatureState state, string? signer, bool expected)
    {
        // Act & Assert
        new FileSignature(state, signer).IsOfStore.Should().Be(expected);
    }

    [Theory]
    [InlineData(@"C:\no such folder\tool.exe")]
    [InlineData("notepad.exe")]
    [InlineData(@"C:\Windows")]
    // The share is on this computer, so that no name goes to the network when the rule breaks.
    [InlineData(@"\\127.0.0.1\C$\Windows\System32\notepad.exe")]
    [InlineData(@"\\?\UNC\127.0.0.1\C$\Windows\System32\notepad.exe")]
    public void WhatIsNoFileOfThisComputer_IsNotAskedAbout(string path)
    {
        // Act & Assert
        _signatures.Of(path).Should().BeNull();
    }

    private string CopyOf(string file, string folder = "")
    {
        var copy = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, folder)).FullName, Path.GetFileName(file));
        File.Copy(file, copy);
        return copy;
    }

    /// <summary>Changes a letter in the text every program starts with.</summary>
    private static void Change(string file)
    {
        using var stream = File.OpenWrite(file);
        stream.Position = 0x50;
        stream.WriteByte((byte)'?');
    }
}
