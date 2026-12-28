using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.UnitTests.TestSupport;

internal sealed class FakeWatchIcon : IWatchIcon
{
    public WatchIconState State { get; private set; } = WatchIconState.On;

    public WatchIconState Read() => State;

    public void TurnOn() => State = WatchIconState.On;

    public void TurnOff() => State = WatchIconState.Off;

    public void Repair() => throw new NotSupportedException();

    public void Remove() => State = WatchIconState.Off;

    public void RemoveForAll() => throw new NotSupportedException();
}
