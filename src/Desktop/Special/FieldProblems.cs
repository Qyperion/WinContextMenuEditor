using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace WinContextMenuEditor.Desktop.Special;

/// <summary>The lines under the fields of a dialog that say what is wrong.</summary>
internal static class FieldProblems
{
    /// <param name="fields">In the order of the dialog; the problem is empty where there is none.</param>
    /// <returns>True when nothing is wrong. Otherwise the first field that is has the keyboard.</returns>
    public static bool Tell(params ReadOnlySpan<(Control Field, TextBlock Line, string Problem)> fields)
    {
        Control? first = null;
        foreach (var (field, line, problem) in fields)
        {
            line.Text = problem;
            line.Visibility = problem.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetHelpText(field, problem);
            if (problem.Length == 0)
                continue;

            first ??= field;
            FrameworkElementAutomationPeer.FromElement(line)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        first?.Focus(FocusState.Programmatic);
        return first is null;
    }
}
