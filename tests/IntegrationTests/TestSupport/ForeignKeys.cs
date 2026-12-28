using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>Rights of keys that Windows keeps from administrators.</summary>
internal static class ForeignKeys
{
    public const string TrustedInstaller = "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";

    /// <summary>What the commands of Windows have: only their installer may write to them, administrators may read.</summary>
    public const string RightsOfWindows =
        $"O:{TrustedInstaller}G:{TrustedInstaller}D:PAI(A;CIIO;GR;;;SY)(A;;KR;;;SY)(A;;KR;;;BA)(A;CIIO;GR;;;BA)(A;CIIO;GR;;;BU)(A;;KR;;;BU)" +
        $"(A;CIIO;GA;;;{TrustedInstaller})(A;;KA;;;{TrustedInstaller})";

    public static void CreateForeignKey(this TemporaryRegistry registry, RegistryLocation key)
    {
        registry.Write(key.Parent!);
        registry.CreateKey(key, RightsOfWindows);
    }
}
