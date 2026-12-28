namespace WinContextMenuEditor.Application.SystemAccess;

public enum WatchIconState
{
    Off,
    On,

    /// <summary>It is there, but the user has told Windows not to start it when they sign in.</summary>
    NotStarted,
}

/// <summary>The icon in the notification area that tells of new items as soon as they are added. It is a process of its own, starts when the user
/// signs in, and belongs to this user alone.</summary>
public interface IWatchIcon
{
    WatchIconState Read();

    /// <summary>Has it start with every sign-in, and starts it now.</summary>
    /// <exception cref="IOException"/>
    void TurnOn();

    /// <exception cref="IOException"/>
    void TurnOff();

    /// <summary>Turns it on again for this copy of the app when the copy that it was turned on by is gone: a folder may have been moved.</summary>
    /// <exception cref="IOException"/>
    void Repair();

    /// <summary>Turns it off and leaves nothing of it behind.</summary>
    /// <exception cref="IOException"/>
    void Remove();

    /// <summary>Takes away what starts this copy of the app for any user who is signed in. It takes administrator rights to reach the others;
    /// Windows passes over what is left of those who are not there, once the file is gone.</summary>
    void RemoveForAll();
}
