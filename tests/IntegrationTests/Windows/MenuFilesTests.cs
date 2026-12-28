using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>Files of menus in a folder of the test's own.</summary>
public sealed class MenuFilesTests : IDisposable
{
    private const FileAttributes OfNames = FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive;

    private static readonly MenuFile Item = new(MenuFolder.WinX, @"Group1\1 - Робочий стіл.lnk");
    private static readonly MenuFile Names = new(MenuFolder.WinX, @"Group1\desktop.ini");

    private readonly string _root = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;
    private readonly MenuFiles _files;

    public MenuFilesTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "SendTo"));
        Directory.CreateDirectory(Path.Combine(_root, "WinX"));
        _files = new MenuFiles(folder => Path.Combine(_root, folder.ToString()), folder => Path.Combine(_root, "Default", folder.ToString()));
    }

    public void Dispose()
    {
        foreach (var entry in new DirectoryInfo(_root).EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
            entry.Attributes = FileAttributes.Normal;
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void FilesAndGroups_AreWrittenAndTakenBack_WithTheirAttributes()
    {
        // Arrange
        ChangeWrite[] writes =
        [
            new GroupWrite(new MenuFile(MenuFolder.WinX, "Group1"), null, FileAttributes.Directory | FileAttributes.ReadOnly),
            new FileWrite(Names, null, new FileContent([1, 2, 3], OfNames)),
            new FileWrite(Item, null, new FileContent([4], FileAttributes.Archive)),
            new FileWrite(Names, new FileContent([1, 2, 3], OfNames), new FileContent([5, 6], OfNames)),
            new FileWrite(Item, new FileContent([4], FileAttributes.Archive), new FileContent([4], FileAttributes.Hidden)),
        ];

        // Act
        new ChangeWriter(null!, _files).Write(writes);

        // Assert
        _files.GroupsIn(MenuFolder.WinX).Should().Equal("Group1");
        _files.FilesIn(MenuFolder.WinX, "Group1").Should().BeEquivalentTo("1 - Робочий стіл.lnk", "desktop.ini");
        _files.Read(Names).Should().Be(new FileContent([5, 6], OfNames));
        _files.Read(Item)!.IsHidden.Should().BeTrue();

        new ChangeWriter(null!, _files).Write(writes.Reversed);
        Directory.EnumerateFileSystemEntries(Path.Combine(_root, "WinX")).Should().BeEmpty();
    }

    [Fact]
    public void FileThatIsNotAsExpected_IsNeitherOverwrittenNorDeleted()
    {
        // Arrange
        var file = new MenuFile(MenuFolder.SendTo, "Tool.lnk");
        var content = new FileContent([1, 2], FileAttributes.Hidden | FileAttributes.ReadOnly);
        _files.Create(file, content);

        // Act & Assert
        foreach (var act in new Action[]
        {
            () => _files.Create(file, new FileContent([3], FileAttributes.Archive)),
            () => _files.Replace(file, new FileContent([1], FileAttributes.Hidden | FileAttributes.ReadOnly), new FileContent([3], FileAttributes.Archive)),
            () => _files.Replace(file, new FileContent([1, 2, 3], FileAttributes.Hidden | FileAttributes.ReadOnly), new FileContent([3], FileAttributes.Archive)),
            () => _files.Delete(file, new FileContent([1], FileAttributes.Hidden)),
        })
        {
            act.Should().Throw<IOException>();
            _files.Read(file).Should().Be(content);
        }
    }

    [Fact]
    public void HiddenFileThatIsInUse_StaysHidden_WhenItCannotBeDeleted()
    {
        // Arrange
        var file = new MenuFile(MenuFolder.SendTo, "Tool.lnk");
        var content = new FileContent([1, 2], FileAttributes.Hidden | FileAttributes.Archive);
        _files.Create(file, content);
        using var reader = new FileStream(_files.PathOf(file), FileMode.Open, FileAccess.Read, FileShare.Read);

        // Act
        var delete = () => _files.Delete(file, content);

        // Assert
        delete.Should().Throw<IOException>();
        _files.Read(file).Should().Be(content);
    }

    [Theory]
    [InlineData(MenuFolder.SendTo, @"..\evil.lnk")]
    [InlineData(MenuFolder.SendTo, @"C:\evil.lnk")]
    [InlineData(MenuFolder.SendTo, @"Folder\Tool.lnk")]
    [InlineData(MenuFolder.SendTo, "Folder/Tool.lnk")]
    [InlineData(MenuFolder.SendTo, "Tool.lnk:stream")]
    [InlineData(MenuFolder.SendTo, "")]
    [InlineData(MenuFolder.SendTo, "..")]
    [InlineData(MenuFolder.WinX, @"Group1\..\..\evil.lnk")]
    [InlineData(MenuFolder.WinX, @"Group1\In\evil.lnk")]
    [InlineData(MenuFolder.WinX, @"..\evil.lnk")]
    [InlineData(MenuFolder.WinX, @"\evil.lnk")]
    public void PathOutsideOfTheMenu_IsRefused(MenuFolder folder, string path)
    {
        // Act
        var create = () => _files.Create(new MenuFile(folder, path), new FileContent([1], FileAttributes.Archive));

        // Assert
        create.Should().Throw<IOException>();
        Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories).Should().BeEmpty();
    }

    [Fact]
    public void GroupThatLeadsElsewhere_IsLeftAlone()
    {
        // Arrange
        var elsewhere = Directory.CreateDirectory(Path.Combine(_root, "Elsewhere")).FullName;
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(_root, "WinX", "Group1"), elsewhere);
        }
        catch (IOException)
        {
            return; // Without developer mode and administrator rights nobody may make a link.
        }

        // Act
        var create = () => _files.Create(Item, new FileContent([1], FileAttributes.Archive));

        // Assert
        create.Should().Throw<UnauthorizedAccessException>();
        _files.GroupsIn(MenuFolder.WinX).Should().BeEmpty();
        Directory.Delete(Path.Combine(_root, "WinX", "Group1"));
    }

    [Fact]
    public void WhatWindowsGivesANewUser_IsRead()
    {
        // Act
        var defaults = MenuFiles.OfUser.DefaultsOf(MenuFolder.WinX);

        // Assert
        defaults.Should().Contain(entry => entry.File.Group == "Group1" && entry.File.Name == MenuFile.Names && entry.Content.IsHidden);
        defaults.Should().Contain(entry => entry.File.Name.EndsWith(".lnk", StringComparison.Ordinal));
        MenuFiles.OfUser.PathOf(new MenuFile(MenuFolder.SendTo, "Tool.lnk")).Should().EndWith(@"\Microsoft\Windows\SendTo\Tool.lnk");
    }
}
