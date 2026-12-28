namespace WinContextMenuEditor.Application.SystemAccess;

/// <summary>Windows has not come to the end of what it was to do with a package. It may still do so.</summary>
public sealed class PackagesBusyException() : IOException("Windows is not done with the package.");
