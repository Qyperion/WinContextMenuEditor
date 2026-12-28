using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.NewFiles;

/// <summary>An app has registered a file to copy for all users, and Windows takes that before any text.</summary>
public sealed class SharedTemplateException(RegistryLocation key) : IOException($"{key} names a file that comes before any text.");
