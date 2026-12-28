using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows.Elevation;

namespace WinContextMenuEditor.Desktop;

/// <summary>Starts the helper for changes for all users and talks to it, without a change: it asks for a write that the helper has
/// to refuse. Only a published app shows whether the two find and understand each other.</summary>
internal static class HelperCheck
{
    public const string Argument = "--check-helper";

    private static readonly RegistryLocation OffTheList = new(Hive.LocalMachine, @"Software\WinContextMenuEditor");

    /// <returns>The exit code: 0 when the helper answered as it should.</returns>
    public static int Run()
    {
        try
        {
            var tree = new RegistryTree(new[] { new NamedValue("", RegistryValue.OfText("")) }, new[] { new NamedTree("Inner", RegistryTree.Empty) });
            ElevatedWriter.OfThisApp.Write(new RegistryWrite[]
            {
                new KeyWrite(OffTheList, Before: null, tree),
                new ValueWrite(OffTheList, "Value", Before: null, RegistryValue.OfNumber(1)),
            });
            return 1;
        }
        catch (HelperException exception)
        {
            return exception.Failure is HelperFailure.Refused ? 0 : 10 + (int)exception.Failure;
        }
    }
}
