using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

using WinContextMenuEditor.Application.Copies;

namespace WinContextMenuEditor.Infrastructure.Windows.Copies;

/// <param name="IsOwn">True when this user made the copy on this computer, and nobody has changed it since.</param>
public sealed record OpenedCopy(MenuCopy Copy, bool IsOwn);

/// <summary>A copy of the menus as a file: a text a person can read.</summary>
public static class MenuCopyFile
{
    public const string Extension = ".wcmecopy";

    private const string Format = "WinContextMenuEditor copy of the menus";

    /// <summary>What an older version of the app reads is written as before. The rest it would call damaged, and not newer than itself.</summary>
    private const int FirstVersion = 1;
    private const int VersionBeforeSwitches = 2;
    private const int VersionBeforeLocked = 3;
    private const int VersionBeforeLeftOut = 4;
    private const int VersionBeforeShift = 5;
    private const int Version = 6;

    private const long Longest = 64 * 1024 * 1024;

    // Letters of any language as they are, for a person to read. No browser ever sees the file.
    private static readonly CopyJson Json = new(new JsonSerializerOptions(CopyJson.Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    /// <summary>Overwrites what is there.</summary>
    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    public static void Write(string path, MenuCopy copy)
    {
        ArgumentNullException.ThrowIfNull(copy);

        // Written aside first: a write that is cut short leaves the old file.
        var (temporary, inFile) = (path + ".new", CopyForProcessor.ForFile(copy));
        try
        {
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(new CopyContent(Format, VersionOf(copy), OwnSeal.Of(HashOf(inFile)), inFile), Json.CopyContent));
            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    /// <exception cref="CopyException">This is no copy, or not one to be trusted.</exception>
    /// <exception cref="IOException">The file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException"/>
    public static OpenedCopy Read(string path)
    {
        var bytes = BytesOf(path);
        CheckFormat(bytes);
        try
        {
            var content = JsonSerializer.Deserialize(bytes, Json.CopyContent);
            var isOwn = content is { Copy: { } inFile, Seal: { } seal } && OwnSeal.IsOf(HashOf(inFile), seal);
            var copy = CopyForProcessor.FromFile(content?.Copy, isOwn);
            CopyCheck.Check(copy);
            return new OpenedCopy(copy!, isOwn);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or NotSupportedException)
        {
            throw new CopyException(CopyFailure.Damaged, exception);
        }
    }

    private static byte[] BytesOf(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length > Longest)
            throw new CopyException(CopyFailure.TooLarge);

        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) ? bytes[3..] : bytes;
    }

    /// <summary>Tells what the file is before the rest is read: a newer version may have in it what this one knows nothing of.</summary>
    private static void CheckFormat(byte[] bytes)
    {
        try
        {
            var reader = new Utf8JsonReader(bytes);
            var (format, version) = ((string?)null, (int?)null);
            for (var isOpen = reader.Read() && reader.TokenType is JsonTokenType.StartObject; isOpen && (format is null || version is null) && reader.Read() && reader.TokenType is JsonTokenType.PropertyName;)
            {
                var name = reader.GetString();
                reader.Read();
                if (name == CopyContent.FormatName && reader.TokenType is JsonTokenType.String)
                    format = reader.GetString();
                else if (name == CopyContent.VersionName && reader.TokenType is JsonTokenType.Number && reader.TryGetInt32(out var number))
                    version = number;
                else
                    break;
            }

            if (format != Format || version is null or < 1)
                throw new CopyException(CopyFailure.NotACopy);
            if (version > Version)
                throw new CopyException(CopyFailure.Newer);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new CopyException(CopyFailure.NotACopy, exception);
        }
    }

    private static int VersionOf(MenuCopy copy) =>
        copy.Items.Any(CopyCheck.AsksForShiftOfLocked) ? Version
        : copy.LeftOut is not null ? VersionBeforeShift
        : copy.HasItemsLockedForAll ? VersionBeforeLeftOut
        : copy.HasArrangedMenu || copy.Items.Any(item => item is CopiedMenuSwitch) ? VersionBeforeLocked
        : copy.IsPartial || copy.Items.Any(item => item is CopiedAppMenu) ? VersionBeforeSwitches
        : FirstVersion;

    private static byte[] HashOf(MenuCopy copy) => SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(copy, Json.MenuCopy));
}

/// <param name="Seal">See <see cref="OwnSeal"/>.</param>
internal sealed record CopyContent(
    [property: JsonPropertyName(CopyContent.FormatName)] string Format, [property: JsonPropertyName(CopyContent.VersionName)] int Version, byte[]? Seal, MenuCopy Copy)
{
    public const string FormatName = "format";
    public const string VersionName = "version";
}

/// <summary>Copies as text. Whatever is not exactly as written here is refused: the file may be from anywhere.</summary>
[JsonSourceGenerationOptions(
    AllowDuplicateProperties = false,
    IgnoreReadOnlyProperties = true,
    MaxDepth = 128,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    RespectNullableAnnotations = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    UseStringEnumConverter = true,
    WriteIndented = true)]
[JsonSerializable(typeof(CopyContent))]
[JsonSerializable(typeof(MenuCopy))]
internal sealed partial class CopyJson : JsonSerializerContext;
