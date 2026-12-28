namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>An empty folder that is gone after the test.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    private readonly string _path = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;

    public string PathOf(string name) => Path.Combine(_path, name);

    public void Dispose() => Delete(_path);

    /// <summary>A program that was started there is in use for a moment after it has ended.</summary>
    public static void Delete(string path)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
                return;
            }
            catch (Exception exception) when (attempt < 600 && exception is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(50);
            }
        }
    }
}
