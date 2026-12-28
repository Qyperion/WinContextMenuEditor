using System.Text.Json.Serialization;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Infrastructure.Windows.Elevation;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Changes as text, for the history and for the elevated helper. Whatever is not exactly as written here is refused: the
/// helper reads it from a process with fewer rights than its own.</summary>
[JsonSourceGenerationOptions(
    AllowDuplicateProperties = false,
    IgnoreReadOnlyProperties = true,
    MaxDepth = 256,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(Change))]
[JsonSerializable(typeof(WriteRequest))]
[JsonSerializable(typeof(WriteReply))]
internal sealed partial class ChangesJson : JsonSerializerContext;
