namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Where a 32-bit program finds what is registered for it. Windows gives it folders of its own under the names of the others.</summary>
internal static class FoldersFor32Bit
{
    private static readonly string System = $@"{Environment.SystemDirectory}\";
    private static readonly string SystemFor32Bit = $@"{Environment.GetFolderPath(Environment.SpecialFolder.SystemX86)}\";

    /// <param name="stored">A file or a command line.</param>
    public static string Lead(string stored)
    {
        var text = stored.Replace("%ProgramFiles%", "%ProgramFiles(x86)%", StringComparison.OrdinalIgnoreCase)
            .Replace("%CommonProgramFiles%", "%CommonProgramFiles(x86)%", StringComparison.OrdinalIgnoreCase);
        var expanded = Environment.ExpandEnvironmentVariables(text);
        return expanded.Contains(System, StringComparison.OrdinalIgnoreCase) ? expanded.Replace(System, SystemFor32Bit, StringComparison.OrdinalIgnoreCase)
            : text.Length > 0 && Path.GetFileName(text) == text ? SystemFor32Bit + text
            : text;
    }
}
