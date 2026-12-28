using System.ComponentModel;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Changes;

namespace WinContextMenuEditor.Desktop;

/// <summary>Says what went wrong in the words of the user.</summary>
internal static class ErrorWording
{
    private const int OfWindows = unchecked((int)0x80070000);

    public static string Of(Exception exception) => exception switch
    {
        FileNotFoundException { FileName: { } path } => UiText.Gone(path),
        KeyGoneException => UiText.KeyGone,
        UnfitFileException => UiText.UnfitFile,
        SharedTemplateException => UiText.SharedTemplate,
        PackagesBusyException => UiText.PackageNotDoneHint,
        ChangeConflictException conflict => UiText.Conflict(conflict.Place),
        CopyException copy => ChangeWording.Of(copy.Failure),

        // What .NET puts around it is of no use to anybody.
        _ when (exception as Win32Exception ?? exception.InnerException as Win32Exception) is { } failure => new Win32Exception(failure.NativeErrorCode).Message,

        // .NET says it in English, Windows in the language of the user.
        _ when (exception.HResult & ~0xFFFF) == OfWindows && !UiText.Language.StartsWith("en", StringComparison.Ordinal) => new Win32Exception(exception.HResult & 0xFFFF).Message,
        _ => exception.Message,
    };
}
