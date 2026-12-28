using System.Security;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>The files of the user's menus. Nothing outside of the two folders can be named, and what in them leads elsewhere is left
/// alone.</summary>
/// <param name="ofUser">The folder of each menu.</param>
/// <param name="ofNewUser">Where Windows keeps what it gives a new user for each of them.</param>
public sealed class MenuFiles(Func<MenuFolder, string> ofUser, Func<MenuFolder, string> ofNewUser) : IMenuFilesEditor
{
    /// <summary>What the history keeps of a file; a program that lies in "Send to" itself is no item to be kept whole.</summary>
    private const long Longest = 4 * 1024 * 1024;

    /// <summary>The attributes a program may set. The others tell how the disk keeps the file.</summary>
    private const FileAttributes Settable =
        FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive | FileAttributes.NotContentIndexed | FileAttributes.Temporary | FileAttributes.Offline;

    private const string InRoaming = @"Microsoft\Windows\SendTo";
    private const string InLocal = @"Microsoft\Windows\WinX";

    /// <summary>The menus of the user who runs the app.</summary>
    public static MenuFiles OfUser { get; } = new(
        FolderOfUser,
        folder => Path.Combine(
            Path.GetDirectoryName(Environment.GetEnvironmentVariable("PUBLIC")) ?? @"C:\Users", "Default", "AppData",
            folder is MenuFolder.SendTo ? Path.Combine("Roaming", InRoaming) : Path.Combine("Local", InLocal)));

    internal static string FolderOfUser(MenuFolder folder) => folder is MenuFolder.SendTo
        ? Environment.GetFolderPath(Environment.SpecialFolder.SendTo, Environment.SpecialFolderOption.DoNotVerify)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), InLocal);

    public IReadOnlyList<string> FilesIn(MenuFolder folder, string? group = null) =>
        NamesIn(folder, group, path => [.. new DirectoryInfo(path).EnumerateFiles().Select(file => file.Name)]);

    public IReadOnlyList<string> GroupsIn(MenuFolder folder) =>
        NamesIn(folder, group: null, path => [.. new DirectoryInfo(path).EnumerateDirectories().Where(IsPlain).Select(group => group.Name)]);

    public FileContent? Read(MenuFile file) => Try(() => Read(PathOf(file)));

    public FileAttributes? ReadGroup(MenuFile group) => Try(() =>
        new DirectoryInfo(PathOf(group)) is { Exists: true } folder ? (FileAttributes?)(folder.Attributes & (Settable | FileAttributes.Directory)) : null);

    public string PathOf(MenuFile file)
    {
        ArgumentNullException.ThrowIfNull(file);

        // Only the menu under Win+X has groups, and those have none in them.
        var names = file.Path.Split('\\');
        if (names.Length > (file.Folder is MenuFolder.WinX ? 2 : 1) || !names.All(IsName))
            throw new UnfitFileException(file.ToString());

        var path = Path.Combine([ofUser(file.Folder), .. names]);
        if (names.Length > 1 && new DirectoryInfo(Path.Combine(ofUser(file.Folder), names[0])) is { Exists: true } group && !IsPlain(group))
            throw new UnauthorizedAccessException($"{file} leads to another folder.");

        return path;
    }

    public IReadOnlyList<DefaultFile> DefaultsOf(MenuFolder folder) => Try(() =>
    {
        var root = ofNewUser(folder);
        return !Directory.Exists(root) ? new List<DefaultFile>() : Directory.EnumerateFiles(root, "*", folder is MenuFolder.WinX ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
            .Select(path => new DefaultFile(new MenuFile(folder, Path.GetRelativePath(root, path)), Read(path)!)).ToList();
    });

    public void Create(MenuFile file, FileContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        Try(() =>
        {
            var path = PathOf(file);
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                try
                {
                    stream.Write(content.Bytes);
                }
                catch
                {
                    // Half of a file is no item. Nobody else could open it so far.
                    stream.Dispose();
                    File.Delete(path);
                    throw;
                }
            }

            SetAttributes(path, content.Attributes);
            return 0;
        });
    }

    public void Replace(MenuFile file, FileContent before, FileContent after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        Try(() =>
        {
            var path = PathOf(file);
            if (!before.Bytes.AsSpan().SequenceEqual(after.Bytes))
            {
                // Windows opens no hidden and no protected file for writing.
                File.SetAttributes(path, FileAttributes.Normal);
                try
                {
                    // One and the same opening compares and writes: nobody comes in between.
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                    ThrowUnlessSame(stream, before, file);
                    stream.Position = 0;
                    stream.Write(after.Bytes);
                    stream.SetLength(after.Bytes.Length);
                }
                catch
                {
                    SetAttributes(path, before.Attributes);
                    throw;
                }
            }

            SetAttributes(path, after.Attributes);
            return 0;
        });
    }

    public void Delete(MenuFile file, FileContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        Try(() =>
        {
            var path = PathOf(file);
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                ThrowUnlessSame(stream, content, file);
                File.SetAttributes(path, FileAttributes.Normal);
                try
                {
                    File.Delete(path);
                }
                catch
                {
                    SetAttributes(path, content.Attributes);
                    throw;
                }
            }

            return 0;
        });
    }

    public void CreateGroup(MenuFile group, FileAttributes attributes) => Try(() =>
    {
        var folder = Directory.CreateDirectory(PathOf(group));
        folder.Attributes = attributes;
        return 0;
    });

    public void DeleteGroup(MenuFile group) => Try(() =>
    {
        var folder = new DirectoryInfo(PathOf(group));
        var attributes = folder.Attributes;
        folder.Attributes = FileAttributes.Directory;
        try
        {
            folder.Delete();
        }
        catch
        {
            folder.Attributes = attributes;
            throw;
        }

        return 0;
    });

    private static bool IsName(string name) =>
        name.Length is > 0 and < 256 && name.Trim('.', ' ').Length > 0 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    /// <summary>False for a link to somewhere else.</summary>
    private static bool IsPlain(FileSystemInfo entry) => !entry.Attributes.HasFlag(FileAttributes.ReparsePoint);

    private static void SetAttributes(string path, FileAttributes attributes) =>
        File.SetAttributes(path, attributes is FileAttributes.None ? FileAttributes.Normal : attributes);

    private static FileContent? Read(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists)
            return null;
        if (!IsPlain(file) || file.Length > Longest)
            throw new UnfitFileException(path);

        return new FileContent(File.ReadAllBytes(path), file.Attributes & Settable);
    }

    private static void ThrowUnlessSame(FileStream stream, FileContent content, MenuFile file)
    {
        var bytes = new byte[Math.Min(stream.Length, content.Bytes.Length + 1)];
        stream.ReadExactly(bytes);
        if (!bytes.AsSpan().SequenceEqual(content.Bytes))
            throw new ChangeConflictException(file.ToString());
    }

    private IReadOnlyList<string> NamesIn(MenuFolder folder, string? group, Func<string, List<string>> list) => Try(() =>
    {
        var path = group is null ? ofUser(folder) : PathOf(new MenuFile(folder, group));
        return Directory.Exists(path) ? list(path) : [];
    });

    private static T Try<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (SecurityException exception)
        {
            throw new UnauthorizedAccessException(exception.Message, exception);
        }
    }
}
