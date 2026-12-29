using AwesomeAssertions;

using System.Runtime.InteropServices;

using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class ProcessorsTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData(0x8664, Architecture.X64, LibraryFit.Fits)]
    [InlineData(0x8664, Architecture.Arm64, LibraryFit.EmulatedX64)]
    [InlineData(0xAA64, Architecture.Arm64, LibraryFit.Fits)]
    [InlineData(0xAA64, Architecture.X64, LibraryFit.Foreign)]
    [InlineData(0x014C, Architecture.X64, LibraryFit.Foreign)]
    [InlineData(0x014C, Architecture.Arm64, LibraryFit.EmulatedX86)]
    [InlineData(0x01C4, Architecture.Arm64, LibraryFit.Foreign)]
    [InlineData(0x0200, Architecture.X64, LibraryFit.Fits)] // nothing is known of it
    public void Library_IsKnownByItsHeader(int machine, Architecture ofWindows, LibraryFit expected)
    {
        // Arrange
        var path = _folder.PathOf("extension [1].dll");
        File.WriteAllBytes(path, LibraryFor(machine));

        // Act
        var result = Processors.FitOf(path, ofWindows);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(64)]
    [InlineData(130)]
    public void WhatIsNoWholeLibrary_IsNotSaidToBeForAnother(int length)
    {
        // Arrange
        var path = _folder.PathOf("broken.dll");
        File.WriteAllBytes(path, LibraryFor(0x014C)[..length]);

        // Act & Assert
        Processors.FitOf(path, Architecture.X64).Should().Be(LibraryFit.Fits);
        Processors.FitOf(_folder.PathOf("gone.dll"), Architecture.X64).Should().Be(LibraryFit.Fits);
    }

    /// <summary>What is built for any processor has the header of a 32-bit library.</summary>
    [Fact]
    public void LibraryOfNet_MayBeForAny()
    {
        // Act
        var result = Enum.GetValues<Architecture>().Select(processor => Processors.FitOf(typeof(AssertionExtensions).Assembly.Location, processor));

        // Assert
        result.Should().AllBeEquivalentTo(LibraryFit.Fits);
    }

    [Theory]
    [InlineData(0x8664, LibraryFit.EmulatedX64)]
    [InlineData(0xAA64, LibraryFit.Fits)]
    [InlineData(0x014C, LibraryFit.Fits)]
    public void LibraryOfNet_IsForTheOneItNames_ButForX86(int machine, LibraryFit expected)
    {
        // Arrange
        var path = _folder.PathOf("net.dll");
        var bytes = File.ReadAllBytes(typeof(AssertionExtensions).Assembly.Location);
        BitConverter.TryWriteBytes(bytes.AsSpan(BitConverter.ToInt32(bytes, 0x3C) + 4), (ushort)machine);
        File.WriteAllBytes(path, bytes);

        // Act & Assert
        Processors.FitOf(path, Architecture.Arm64).Should().Be(expected);
    }

    [Fact]
    public void LibrariesOfThisWindows_AreForIt_ButForThoseOf32BitPrograms()
    {
        // Arrange
        var files = new WindowsFiles();

        // Act & Assert
        files.FitOf(Path.Combine(Environment.SystemDirectory, "shell32.dll")).Should().Be(LibraryFit.Fits);
        files.FitOf(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), "shell32.dll")).Should().BeOneOf(LibraryFit.Foreign, LibraryFit.EmulatedX86);
    }

    /// <summary>The least that is taken for a library: its two headers, and no sections.</summary>
    private static byte[] LibraryFor(int machine)
    {
        const int start = 0x80, optional = 0xF0;
        var isWide = machine is 0x8664 or 0xAA64 or 0x0200;
        var bytes = new byte[start + 24 + optional];
        "MZ"u8.CopyTo(bytes);
        BitConverter.TryWriteBytes(bytes.AsSpan(0x3C), start);
        "PE\0\0"u8.CopyTo(bytes.AsSpan(start));
        BitConverter.TryWriteBytes(bytes.AsSpan(start + 4), (ushort)machine);
        BitConverter.TryWriteBytes(bytes.AsSpan(start + 20), (ushort)optional);
        BitConverter.TryWriteBytes(bytes.AsSpan(start + 22), (ushort)0x2022); // a library that may be anywhere
        BitConverter.TryWriteBytes(bytes.AsSpan(start + 24), (ushort)(isWide ? 0x20B : 0x10B));
        BitConverter.TryWriteBytes(bytes.AsSpan(start + 24 + (isWide ? 108 : 92)), 16); // directories
        return bytes;
    }
}
