using Microsoft.Win32;

using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Xml;
using System.Xml.Linq;

using Windows.UI.Notifications;

using WinRT;

namespace WinContextMenuEditor.Infrastructure.Windows.Watching;

/// <param name="Answer">What comes back when the user presses it.</param>
public sealed record ToastButton(string Text, string Answer);

public interface IToasts
{
    /// <summary>Shows a notification in the place of the last one, without a sound.</summary>
    /// <param name="answered">Takes the answer of the button, or an empty one when the user has clicked beside it. It is called on a thread of its
    /// own.</param>
    /// <returns>False when Windows does not know the app or takes nothing from it. One that the user has turned off counts as shown.</returns>
    bool Show(string title, string text, IReadOnlyList<ToastButton> buttons, Action<string> answered);

    /// <summary>Takes back what is still to be seen: without the app nobody would hear the answer.</summary>
    void Clear();
}

/// <summary>Notifications of Windows with buttons. For these Windows has to know the app by name, and an app without a package is known by a key
/// of the user. The answers reach the app only while it runs, so nothing else is registered.</summary>
/// <param name="root">The key under <c>HKEY_CURRENT_USER</c> that all of it lies in: empty, but for a test.</param>
/// <param name="icon">The picture beside the name of the app.</param>
public sealed class Toasts(string root, string icon) : IToasts
{
    private const string App = "WinContextMenuEditor";

    /// <summary>What Windows itself writes down of an app once it has shown a notification.</summary>
    private const string SettingsOfWindows = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\" + App;

    private static readonly TimeSpan TimeToAnswer = TimeSpan.FromDays(1);

    // The answer comes through the object, so it has to be there for as long as somebody may give one.
    private ToastNotification? _last;

    public static Toasts OfThisApp { get; } = new("", Path.Combine(AppContext.BaseDirectory, "Notification.png"));

    private string Key => $@"{root}Software\Classes\AppUserModelId\{App}";

    /// <exception cref="IOException"/>
    public void Register(string name) => Try(() =>
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        foreach (var (value, text) in new[] { ("DisplayName", name), ("IconUri", icon) })
        {
            // Whoever watches the classes would be told of a write that changes nothing.
            if (key.GetValue(value) as string != text)
                key.SetValue(value, text);
        }
    });

    /// <exception cref="IOException"/>
    public void Unregister() => Try(() =>
    {
        Clear();
        Registry.CurrentUser.DeleteSubKeyTree(Key, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(root + SettingsOfWindows, throwOnMissingSubKey: false);
    });

    public bool Show(string title, string text, IReadOnlyList<ToastButton> buttons, Action<string> answered)
    {
        try
        {
            // Windows itself is no help: before an app has shown its first one it does not say whether it would, and afterwards it takes them
            // from anybody.
            using var key = Registry.CurrentUser.OpenSubKey(Key);
            if (key is null)
                return false;

            var content = new global::Windows.Data.Xml.Dom.XmlDocument();
            content.LoadXml(ContentOf(title, text, buttons));
            var toast = new ToastNotification(content) { Tag = App, ExpirationTime = DateTimeOffset.Now + TimeToAnswer };
            toast.Activated += OnActivated;
            ToastNotificationManager.CreateToastNotifier(App).Show(toast);
            _last = toast;
            return true;
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }

        [DynamicWindowsRuntimeCast(typeof(ToastActivatedEventArgs))]
        void OnActivated(ToastNotification sender, object args) => answered((args as ToastActivatedEventArgs)?.Arguments ?? "");
    }

    public void Clear()
    {
        if (_last is null)
            return;

        _last = null;
        try
        {
            ToastNotificationManager.History.Clear(App);
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or UnauthorizedAccessException)
        {
        }
    }

    internal static string ContentOf(string title, string text, IReadOnlyList<ToastButton> buttons) => new XElement("toast",
        new XElement("visual", new XElement("binding", new XAttribute("template", "ToastGeneric"), new XElement("text", Plain(title)), new XElement("text", Plain(text)))),
        new XElement("actions", buttons.Select(button => new XElement("action",
            new XAttribute("content", button.Text), new XAttribute("arguments", button.Answer), new XAttribute("activationType", "foreground")))),
        new XElement("audio", new XAttribute("silent", "true"))).ToString(SaveOptions.DisableFormatting);

    /// <summary>A name in the registry may have any character in it, and some of them no text of this kind can hold.</summary>
    private static string Plain(string text) => string.Concat(text.EnumerateRunes().Select(rune => rune.IsBmp && !XmlConvert.IsXmlChar((char)rune.Value) ? Rune.ReplacementChar : rune));

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or SecurityException)
        {
            throw new IOException(exception.Message, exception);
        }
    }
}
