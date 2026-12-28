using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.UnitTests.TestSupport;

internal sealed class FakeAppIcons : IAppIcons
{
    public const string Folder = @"C:\Users\Test\AppData\Local\WinContextMenuEditor\icons";

    public List<string> Kept { get; } = [];

    public KeptIcon? Keep(AppPicture picture)
    {
        Kept.Add($@"{Folder}\{picture.Id}.ico");
        return new KeptIcon(Kept[^1], "");
    }

    public bool IsMissing(string file) => Path.GetDirectoryName(file) == Folder && !Kept.Contains(file);

    public void Clear() => Kept.Clear();
}
