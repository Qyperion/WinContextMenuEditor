using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Items;

namespace WinContextMenuEditor.Desktop.Settings;

/// <summary>Turns the icon in the notification area on and off, and with it that it starts when the user signs in.</summary>
internal sealed class IconActions(IWatchIcon icon, IShell shell, Action<Notice> notify)
{
    private static readonly Uri StartupSettings = new("ms-settings:startupapps");

    public WatchIconState State { get; private set; }

    public async Task ReadAsync() => State = await Task.Run(icon.Read);

    public async Task SwitchAsync(bool isOn)
    {
        try
        {
            await Task.Run(isOn ? icon.TurnOn : icon.TurnOff);
        }
        catch (IOException exception)
        {
            notify(ItemActions.Failure(exception));
        }

        await ReadAsync();
    }

    public void OpenStartupSettings()
    {
        try
        {
            shell.OpenLink(StartupSettings);
        }
        catch (IOException exception)
        {
            notify(ItemActions.Failure(exception));
        }
    }
}
