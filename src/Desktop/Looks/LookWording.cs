using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;

using System.Globalization;

using WinContextMenuEditor.Application.Looks;

namespace WinContextMenuEditor.Desktop.Looks;

/// <summary>Says in the words of the user what came of asking an extension or an app.</summary>
internal static class LookWording
{
    private const double Second = 1000;
    private const int MostNames = 3;

    /// <param name="time">In milliseconds.</param>
    public static string Of(double time) => time switch
    {
        < 1 => UiText.UnderAMillisecond,
        < Second => UiText.Milliseconds(Math.Round(time).ToString(CultureInfo.CurrentCulture)),
        _ => UiText.Seconds((time / Second).ToString("0.0", CultureInfo.CurrentCulture)),
    };

    /// <summary>What it is asked about, for the end of a sentence.</summary>
    public static string SubjectOf(LookQuestion question) => question switch
    {
        { Path: { } path } => Path.GetFileName(path) is { Length: > 0 } name ? name : path,
        { Sample: { Kind: LookSampleKind.File or LookSampleKind.Shortcut } file } => SubjectOf(file),
        { Sample.Kind: LookSampleKind.Program } => UiText.SampleProgram,
        { Sample.Kind: LookSampleKind.Drive } => UiText.SampleDrive(Path.GetPathRoot(Environment.SystemDirectory) ?? ""),
        { Sample.Kind: LookSampleKind.Desktop } => UiText.SampleDesktop,
        { Sample.Kind: LookSampleKind.ThisPC } => UiText.ThisPC,
        { Sample.Kind: LookSampleKind.RecycleBin } => UiText.RecycleBin,
        { Sample.Kind: LookSampleKind.Library, Place.IsBackground: true } => UiText.SampleLibrarySpace,
        { Sample.Kind: LookSampleKind.Library } => UiText.SampleLibrary,
        { Place.IsBackground: true } => UiText.SampleSpace,
        _ => UiText.SampleFolder,
    };

    /// <summary>The same for what is made to be tried on. A program is a copy there.</summary>
    public static string SubjectOf(LookSample made) => made switch
    {
        { Kind: LookSampleKind.File, Extension: ".txt" } => UiText.SampleText,
        { Kind: LookSampleKind.File, Extension: { Length: > 0 } extension } => UiText.SampleFile(extension),
        { Kind: LookSampleKind.File } => UiText.SampleWithoutExtension,
        { Kind: LookSampleKind.Shortcut } => UiText.SampleShortcut,
        { Kind: LookSampleKind.Program } => UiText.SampleFile(".exe"),
        _ => UiText.SampleFolder,
    };

    /// <summary>What a thing is called that stands for all of its sort.</summary>
    public static string Of(SurveyedThing thing) => thing switch
    {
        SurveyedThing.Photo => UiText.TypeImage,
        SurveyedThing.Document => UiText.TypeDocument,
        SurveyedThing.Archive => UiText.TypeCompressed,
        SurveyedThing.Folder => UiText.Folders,
        SurveyedThing.FolderSpace => UiText.FolderBackground,
        _ => UiText.Desktop,
    };

    /// <summary>What went wrong; null when nothing did.</summary>
    /// <param name="code">A command of a package does not run in Explorer itself.</param>
    public static string? TroubleOf(Look look, LookedCode code, TimeSpan timeToAnswer) => look.Outcome switch
    {
        LookOutcome.Crashed => code is LookedCode.Command ? UiText.LookCrashed : UiText.LookCrashedInExplorer,
        LookOutcome.TimedOut => UiText.LookTimedOut((int)timeToAnswer.TotalSeconds),
        LookOutcome.NotLoaded => UiText.LookNotLoaded(look.Answer?.Error ?? ""),
        LookOutcome.NothingThere => UiText.LookNothingThere,
        _ => null,
    };

    /// <summary>How long it keeps a menu waiting; empty when it was not there to be asked.</summary>
    /// <param name="isOff">True for one that no menu asks now.</param>
    public static string TimeOf(Look look, LookedCode code, bool isOff)
    {
        if (look is not { Outcome: LookOutcome.Answered, Time: { } time })
            return "";

        var (again, first) = (Of(time.Again), Of(time.First));
        return (isOff, again == first) switch
        {
            (true, true) => UiText.LookTimeAlwaysOff(again),
            (true, _) => UiText.LookTimeOff(again, first),
            (_, true) => UiText.LookTimeAlways(again),
            _ => code is LookedCode.Command ? UiText.LookTimeOfCommand(again, first) : UiText.LookTime(again, first),
        };
    }

    /// <summary>The time in a line of the list, or in a word why there is none.</summary>
    public static string ShortOf(Look? look) => look switch
    {
        null => "",
        { Outcome: LookOutcome.Crashed } => UiText.LookCrashedShort,
        { Outcome: LookOutcome.TimedOut } => UiText.LookTimedOutShort,
        { Outcome: LookOutcome.NotLoaded } => UiText.LookNotLoadedShort,
        { Outcome: LookOutcome.NothingThere } => UiText.LookNothingThereShort,
        { Time: { } time } => Of(time.Again),
        _ => "",
    };

    /// <summary>What is worth knowing beside that time.</summary>
    /// <param name="isWithTarget">See <see cref="LookTotals.WithTarget"/>.</param>
    public static string NoteOf(Look? look, bool isWithTarget) => look switch
    {
        { Outcome: LookOutcome.Answered } when isWithTarget => UiText.WithItsTarget,
        { Outcome: LookOutcome.Answered, Answer.AddsNothing: true } => UiText.LookNothingShort,
        { Outcome: LookOutcome.Answered, Time: { } time } => UiText.FirstTime(Of(time.First)),
        _ => "",
    };

    /// <summary>The first of the names, and how many more there are: a program may add any number.</summary>
    public static string NamesOf(IEnumerable<string> names)
    {
        var all = names.ToList();
        var named = UiText.Listed(all.Take(MostNames));
        return all.Count > MostNames ? UiText.NamesAndMore(named, all.Count - MostNames) : named;
    }

    /// <summary>Has a screen reader say in one go what came of the asking.</summary>
    /// <param name="shown">Something that is in sight: nothing is heard of what is not.</param>
    public static void Announce(UIElement shown, IEnumerable<string> texts)
    {
        if (string.Join(". ", texts.Where(text => text.Length > 0).Select(text => text.TrimEnd('.'))) is { Length: > 0 } text)
            FrameworkElementAutomationPeer.FromElement(shown)?.RaiseNotificationEvent(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent, text, nameof(Announce));
    }
}
