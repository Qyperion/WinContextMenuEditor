namespace WinContextMenuEditor.MenuCaller;

internal sealed record Line(nint Command, bool IsEntry, string Title, string Icon);
