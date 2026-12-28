using System.Text;

using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>Shortcuts as a line of text: <c>link|target|arguments|icon|mark|rights</c>, with a mark for the menu under Win+X or none, and
/// <c>admin</c> for one that asks for the rights of an administrator. A second target may follow.</summary>
internal sealed class FakeShortcuts : IShortcuts
{
    public static string Text(string target, string arguments = "", string icon = "", bool isForWinX = false, bool asAdministrator = false) =>
        $"link|{target}|{arguments}|{icon}|{(isForWinX ? target + arguments : "")}|{(asAdministrator ? "admin" : "")}";

    public Shortcut? Read(byte[] bytes) =>
        Encoding.UTF8.GetString(bytes).Split('|') is ["link", var target, var arguments, var icon, var mark, var rights, .. var other]
            ? new Shortcut(target, IsFile: target.Contains('\\', StringComparison.Ordinal), arguments, icon, IsForWinX: mark == target + arguments) { AsAdministrator = rights.Length > 0, OtherTarget = other.FirstOrDefault() }
            : null;

    public byte[] Write(ShortcutTarget target, byte[]? old, bool isForWinX) => Encoding.UTF8.GetBytes(Text(target.File, target.Arguments, target.Icon, isForWinX, target.AsAdministrator));
}
