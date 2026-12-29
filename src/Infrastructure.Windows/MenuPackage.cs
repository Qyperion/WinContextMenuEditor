using Microsoft.Win32;

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;

using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>The package beside the app: a signed file, which Windows takes as it is, or its loose files, which Windows takes only in
/// developer mode.</summary>
/// <param name="source">The folder with the package beside the app.</param>
/// <param name="target">Where the loose files lie once they are registered.</param>
/// <param name="isRaised">True when this process has more rights than others of the user. Any of those could have put a link to another folder in the
/// place of the target, so no files are deleted there then.</param>
public sealed class MenuPackage(string source, string target, bool isRaised = false) : IMenuPackage
{
    /// <summary>Beside a signed file too: it tells of what version and whose the file is.</summary>
    private const string Manifest = "AppxManifest.xml";

    private const string SignedFile = OwnPackage.Name + ".msix";
    private const string CurrentUser = "";

    /// <summary>The process Windows runs the library in.</summary>
    private const string Host = "dllhost";

    private static readonly TimeSpan TimeToEnd = TimeSpan.FromSeconds(5);

    public static MenuPackage OfThisApp { get; } = new(
        Path.Combine(AppContext.BaseDirectory, "ModernMenu"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), OwnPackage.Name, "modern-menu"),
        Privileges.AreRaised);

    public MenuPackageState Read()
    {
        var included = Included;
        return PackageVersions.Compare(included, Find(isSigned: included is { IsSigned: true }) is { } package ? Describe(package) : null, IsDeveloperModeOn());
    }

    public string? FamilyName => Find(isSigned: Included is { IsSigned: true })?.Id.FamilyName;

    public string? IncludedFamilyName => Included is { Publisher: var publisher } ? PackageNames.FamilyOf(OwnPackage.Name, publisher) : null;

    public void Register()
    {
        if (Included is not { } included)
            throw new FileNotFoundException(message: null, Path.Combine(source, OwnPackage.Library));

        if (included.IsSigned)
            RegisterSigned(included);
        else
            RegisterFiles(included.Version);
    }

    /// <summary>What this copy of the app brings; null for nothing that Windows could take.</summary>
    internal IncludedPackage? Included
    {
        get
        {
            var isSigned = File.Exists(Path.Combine(source, SignedFile));
            if (!isSigned && !File.Exists(Path.Combine(source, OwnPackage.Library)))
                return null;

            try
            {
                var identity = XDocument.Load(Path.Combine(source, Manifest)).Root?.Elements().FirstOrDefault(element => element.Name.LocalName == "Identity");
                return Version.TryParse((string?)identity?.Attribute("Version"), out var version) && (string?)identity?.Attribute("Publisher") is { } publisher
                    ? new IncludedPackage(version, publisher, isSigned, IsForOtherProcessor((string?)identity.Attribute("ProcessorArchitecture")))
                    : null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException)
            {
                return null;
            }
        }
    }

    /// <param name="processor">As a manifest calls it.</param>
    internal static bool IsForOtherProcessor(string? processor) => processor is not null && !string.Equals(processor, RuntimeInformation.OSArchitecture.ToString(), StringComparison.OrdinalIgnoreCase);

    private InstalledMenuPackage Describe(Package package)
    {
        var library = IsForOtherProcessor(package.Id.Architecture.ToString()) ? null : LibraryOf(package);
        return new InstalledMenuPackage(
            VersionOf(package), package.Id.Publisher, IsSigned: !package.IsDevelopmentMode,
            HasLibrary: library is not null, HasSameLibrary: library is not null && HaveSameContent(library, Path.Combine(source, OwnPackage.Library)));
    }

    /// <summary>What was there goes only after the new one is in: Windows may refuse that, as one whose certificate it does not trust.</summary>
    private void RegisterSigned(IncludedPackage signed)
    {
        Run(
            () => new PackageManager().AddPackageByUriAsync(new Uri(Path.Combine(source, SignedFile)), new AddPackageOptions { ForceTargetAppShutdown = true }).AsTask(),
            isDone: () => All().Exists(package => package.Id.Publisher == signed.Publisher && VersionOf(package) == signed.Version));

        // To Windows one of another publisher is another package.
        foreach (var other in All().Where(package => package.Id.Publisher != signed.Publisher))
            Remove(other);
        Clean(except: null);
    }

    private void RegisterFiles(Version included)
    {
        // Each version gets a folder of its own: Windows holds the library of the last one for as long as a menu does.
        var folder = Path.Combine(target, NameFor(source));
        Directory.CreateDirectory(folder);
        foreach (var file in new[] { OwnPackage.Library, "Logo.png" })
        {
            var (from, to) = (Path.Combine(source, file), Path.Combine(folder, file));
            if (!HaveSameContent(from, to))
                File.Copy(from, to, overwrite: true);
        }

        // Taken out first, the one that is there would be missed for a while, or for good should anything go wrong in between.
        var before = All();
        var version = PackageVersions.Next(included, before.Select(VersionOf));
        WriteManifest(Path.Combine(source, Manifest), Path.Combine(folder, Manifest), version);
        before.ForEach(EndHostOf);
        Run(
            () => new PackageManager().RegisterPackageByUriAsync(
                new Uri(Path.Combine(folder, Manifest)), new RegisterPackageOptions { DeveloperMode = true, ForceTargetAppShutdown = true, ForceUpdateFromAnyVersion = true }).AsTask(),
            isDone: () => All().Exists(package => VersionOf(package) == version));

        // One that somebody else has signed is another package to Windows, and stays beside it.
        foreach (var other in All().Where(package => VersionOf(package) != version))
            Remove(other);
        Clean(except: folder);
    }

    /// <summary>As the app brings it, but for the version.</summary>
    internal static void WriteManifest(string from, string to, Version version)
    {
        var manifest = XDocument.Load(from, LoadOptions.PreserveWhitespace);
        manifest.Root!.Elements().First(element => element.Name.LocalName == "Identity").SetAttributeValue("Version", version.ToString(fieldCount: 4));
        manifest.Save(to, SaveOptions.DisableFormatting);
    }

    public void Remove()
    {
        RemoveAll();
        Clean(except: null);
    }

    private void RemoveAll()
    {
        foreach (var package in All())
            Remove(package);
    }

    /// <summary>There are two of them only when a signed one could not take the place of the other, or the other way round.</summary>
    /// <param name="isSigned">Which one is looked for first.</param>
    private static Package? Find(bool isSigned) => All().OrderBy(package => package.IsDevelopmentMode == isSigned).FirstOrDefault();

    private static List<Package> All()
    {
        try
        {
            return [.. new PackageManager().FindPackagesForUserWithPackageTypes(CurrentUser, PackageTypes.Main)
                .Where(package => string.Equals(package.Id.Name, OwnPackage.Name, StringComparison.OrdinalIgnoreCase))];
        }
        catch (COMException exception)
        {
            throw new IOException(exception.Message, exception);
        }
    }

    /// <returns>Null when the files are gone: Windows does not notice, and shows nothing.</returns>
    private static string? LibraryOf(Package package)
    {
        try
        {
            return Path.Combine(package.InstalledPath, OwnPackage.Library) is var library && File.Exists(library) ? library : null;
        }
        catch (Exception exception) when (exception is COMException or IOException or ArgumentException)
        {
            return null;
        }
    }

    private static Version VersionOf(Package package)
    {
        var version = package.Id.Version;
        return new Version(version.Major, version.Minor, version.Build, version.Revision);
    }

    private static void Remove(Package registered)
    {
        EndHostOf(registered);
        var name = registered.Id.FullName;
        Run(() => new PackageManager().RemovePackageAsync(name).AsTask(), isDone: () => !All().Exists(package => package.Id.FullName == name));
    }

    /// <param name="isDone">See <see cref="PackageWait"/>.</param>
    private static void Run(Func<Task<DeploymentResult>> deploy, Func<bool> isDone)
    {
        try
        {
            if (PackageWait.Usual.For(deploy(), IsDone) is { ExtendedErrorCode: { } error } result)
                throw new IOException(result.ErrorText is { Length: > 0 } text ? text : error.Message, error);
        }
        catch (COMException exception)
        {
            throw new IOException(exception.Message, exception);
        }

        bool IsDone()
        {
            try
            {
                return isDone();
            }
            catch (IOException)
            {
                return false;
            }
        }
    }

    /// <summary>Windows would wait for it for a while before it ends it itself.</summary>
    private static void EndHostOf(Package registered)
    {
        if (LibraryOf(registered) is not { } library)
            return;

        foreach (var process in Process.GetProcessesByName(Host))
        {
            using (process)
            {
                try
                {
                    if (!process.Modules.Cast<ProcessModule>().Any(module => string.Equals(module.FileName, library, StringComparison.OrdinalIgnoreCase)))
                        continue;

                    process.Kill();
                    process.WaitForExit(TimeToEnd);
                }
                catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
                {
                    // It is another one, which this user may not look into, or it has ended.
                }
            }
        }
    }

    /// <summary>Removes the folders of other versions. One that is still in use goes the next time.</summary>
    internal void Clean(string? except)
    {
        if (isRaised)
            return;

        foreach (var folder in Directory.Exists(target) ? Directory.GetDirectories(target) : [])
        {
            if (string.Equals(folder, except, StringComparison.OrdinalIgnoreCase))
                continue;

            Try(() => Directory.Delete(folder, recursive: true));
        }

        if (except is null)
            Try(() => Directory.Delete(target));

        static void Try(Action delete)
        {
            try
            {
                delete();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static string NameFor(string folder)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in new[] { OwnPackage.Library, Manifest })
            hash.AppendData(File.ReadAllBytes(Path.Combine(folder, file)));
        return Convert.ToHexStringLower(hash.GetHashAndReset())[..16];
    }

    private static bool HaveSameContent(string one, string other)
    {
        try
        {
            return new FileInfo(one).Length == new FileInfo(other).Length && File.ReadAllBytes(one).AsSpan().SequenceEqual(File.ReadAllBytes(other));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool IsDeveloperModeOn()
    {
        const string setting = "AllowDevelopmentWithoutDevLicense";

        // What an administrator decided for the computer comes before the switch in the settings.
        using var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var policy = hive.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\Appx");
        using var settings = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock");
        return (policy?.GetValue(setting) ?? settings?.GetValue(setting)) is int and not 0;
    }
}
