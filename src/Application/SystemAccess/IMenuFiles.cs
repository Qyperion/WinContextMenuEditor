using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.SystemAccess;

/// <summary>The files that are the items of a menu, each with all of its bytes.</summary>
/// <remarks>Each method fails with an <see cref="IOException"/> or an <see cref="UnauthorizedAccessException"/>.</remarks>
public interface IMenuFiles
{
    /// <summary>The names of the files right in the folder of the menu, or in one of its groups.</summary>
    /// <returns>Nothing when there is no such folder.</returns>
    IReadOnlyList<string> FilesIn(MenuFolder folder, string? group = null);

    /// <summary>The folders in the folder of the menu.</summary>
    IReadOnlyList<string> GroupsIn(MenuFolder folder);

    /// <returns>Null when there is no such file.</returns>
    /// <exception cref="IOException">It is too large to be kept in the history, or no plain file.</exception>
    FileContent? Read(MenuFile file);

    /// <returns>The attributes of a group; null when there is no such folder.</returns>
    FileAttributes? ReadGroup(MenuFile group);

    /// <summary>Where the file is on the disk.</summary>
    string PathOf(MenuFile file);

    /// <summary>What Windows gives a new user in this folder.</summary>
    IReadOnlyList<DefaultFile> DefaultsOf(MenuFolder folder);
}

/// <summary>The smallest changes to these files. Nothing but what lies in the folders of the menus can be named.</summary>
/// <remarks>Each method fails as those of <see cref="IMenuFiles"/> do.</remarks>
public interface IMenuFilesEditor : IMenuFiles
{
    /// <summary>Fails when there is a file of this name.</summary>
    void Create(MenuFile file, FileContent content);

    /// <summary>Fails when the file holds anything else than what is to be replaced.</summary>
    void Replace(MenuFile file, FileContent before, FileContent after);

    /// <summary>Fails when the file holds anything else than what is to be deleted.</summary>
    void Delete(MenuFile file, FileContent content);

    void CreateGroup(MenuFile group, FileAttributes attributes);

    /// <summary>Deletes a group that has nothing in it.</summary>
    void DeleteGroup(MenuFile group);
}

/// <summary>A file exactly as it is.</summary>
public sealed record FileContent(byte[] Bytes, FileAttributes Attributes)
{
    public bool IsHidden => Attributes.HasFlag(FileAttributes.Hidden);

    public bool Equals(FileContent? other) => other is not null && Attributes == other.Attributes && Bytes.AsSpan().SequenceEqual(other.Bytes);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Attributes);
        hash.AddBytes(Bytes);
        return hash.ToHashCode();
    }
}

public sealed record DefaultFile(MenuFile File, FileContent Content);
