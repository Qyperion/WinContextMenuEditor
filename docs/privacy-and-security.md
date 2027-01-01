# Privacy and security

[← README](../README.md) · What the app sends (almost nothing), what it does with administrator rights, and where it keeps things.

## What goes over the network

There is no telemetry and no account. The app makes **one request**, and only if you want it: it asks GitHub for the number of the
newest release.

- It asks when you press **Check now**, or each time it starts if you tick **Check each time the app starts**. That box isn't ticked at first.
- It sends the name of the app, and nothing about you, your computer or your version. As with any request, GitHub sees your IP address.
- It downloads nothing.

Suggestions, signatures and new items need no network. Links such as **Search the web** or **Microsoft Store page** open your browser or the Store when
you press them.

## Administrator rights

What you change only for yourself needs none, and the window runs without them.

Changes for all users are made by a helper, `WinContextMenuEditor.Elevation.exe`. Windows asks for your permission when it starts, and not again until
you close the window. The helper:

- writes only to the registry keys of the menus, and leaves the owner and the rights of every key as they are;
- answers only to the window that lies beside it;
- never changes what opens a file or what runs a program.

> [!IMPORTANT]
> If you change menus for all users, keep the app in a folder that only administrators can write to, as the installer does. Elsewhere any program can put
> its own file in the place of the helper, and you'd give the rights to that one. The app warns you about it before Windows asks.

## Code of other programs

An extension adds its items with code of its own. When you ask what it adds or how long it takes, or have a search ask the extensions for the
words you look for, that code runs in a separate program,
`WinContextMenuEditor.Look.exe` (on Windows on ARM also `WinContextMenuEditor.Look.x64.exe`), with no more rights than the window. It's only asked for
its items and never told to run one, and the helper takes nothing from it.

Your own commands in the modern menu come from [a small library](commands.md#the-package-for-the-modern-menu). Windows runs it in a process of its own,
never in Explorer.

## Files and names from others

- **A copy of the menus from somebody else** may bring commands. The app [checks it and picks nothing for you](copies.md#a-copy-from-somebody-else).
- **The name of a file** can hold a command. The app [hands names over so that it isn't run](commands.md#file-names-that-look-like-commands), and warns you
  about lines that undo this. It can't see into scripts.

Found a way around one of these? See [how to report it](../SECURITY.md).

## What is stored where

| What | Where |
|---|---|
| The app | `C:\Program Files\WinContextMenuEditor`, or where you unpacked it |
| Settings, the place of the window (`window.json`), the history (`history`), what the app has seen in the menus (`menus.json`) | `%LOCALAPPDATA%\WinContextMenuEditor` |
| Your commands in the classic menu, and what you turned off, blocked or changed | The registry keys and files Windows itself reads. The details of each item show them |
| Your commands in the modern menu | `HKEY_CURRENT_USER\Software\WinContextMenuEditor` |
| Items of Send to and Win+X | `%APPDATA%\Microsoft\Windows\SendTo` and `%LOCALAPPDATA%\Microsoft\Windows\WinX` |
| Copies of the menus | Where you save them |

<details>
<summary>The rest: the classic menu keys, the package and the icon</summary>

| What | Where |
|---|---|
| A command in the classic menu | A key named `WinContextMenuEditor.…` for each place it's shown for, under `Software\Classes` in `HKEY_CURRENT_USER`, or in `HKEY_LOCAL_MACHINE` for all users |
| The package that lets your commands into the modern menu | `%LOCALAPPDATA%\WinContextMenuEditor\modern-menu`. A signed one is with the other apps, in `C:\Program Files\WindowsApps` |
| That your commands are in the main menu, not under “App extensions” | `Preferences\extensions\WinContextMenuEditor_…` in `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\ContextMenu` |
| The icons of Store apps that your commands start | `%LOCALAPPDATA%\WinContextMenuEditor\icons` |
| What starts the icon when you sign in, if you turned it on | The value `WinContextMenuEditor` in `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run` |
| The name and picture of the app on its notifications, as long as the icon is on | `HKEY_CURRENT_USER\Software\Classes\AppUserModelId\WinContextMenuEditor` |

</details>

## Remove it all

**Settings › Remove what the app keeps** deletes your commands, the history, the settings, the package and the icon. If you want, it brings back what you turned off or
deleted first.
[What stays in any case](install.md#what-stays-in-any-case) lists the rest.
