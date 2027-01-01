# Install, update and uninstall

[← README](../README.md) · How to get WinContextMenuEditor onto your computer, keep it current, and take it off again.

**On this page:** [What you need](#what-you-need) · [Get the app](#get-the-app) · [The Windows warning](#windows-warns-about-the-file) ·
[Developer mode](#developer-mode-for-the-modern-menu) · [The archive](#the-archive-and-administrator-rights) · [Update](#update) · [Uninstall](#uninstall)

## What you need

- Windows 11. The app was tried on versions 24H2 and 26H2.
- Nothing else. The app brings everything it needs, .NET included.

The app comes in two editions, one for each kind of processor. Look in the settings of Windows under **System › About › System type**:

| It says | Take the files with |
|---|---|
| x64-based processor, that is Intel or AMD | `x64` in their names |
| ARM-based processor, such as a Snapdragon | `arm64` in their names |

> [!NOTE]
> The edition for ARM is new. So far only automatic checks have tried it on such a computer, nobody by hand. If something looks wrong to you, please
> [tell us](https://github.com/Qyperion/WinContextMenuEditor/issues).

## Get the app

Download one of these from the [newest release](https://github.com/Qyperion/WinContextMenuEditor/releases/latest):

| File | Choose it if |
|---|---|
| `WinContextMenuEditor-…-setup.exe` | You're not sure. It installs the app for all users into `C:\Program Files`, which takes administrator rights |
| `WinContextMenuEditor-…-portable.zip` | You don't want to install anything. Unpack it anywhere and start `WinContextMenuEditor.exe` |

The installer tells you if it isn't the one for your computer, and which file to take instead.

It's the same app in both. The one from the archive also keeps its settings and history [in your account](privacy-and-security.md#what-is-stored-where),
not in its own folder.

The app comes up in the language of Windows, or in English if it doesn't have that one. To choose another of
[its twelve](features.md#the-app-itself), go to **Settings › Language**.

## Windows warns about the file

If a release isn't signed, Windows doesn't know who made it and shows “Windows protected your PC”. The page of each release says whether its files
are signed. For an unsigned one:

1. Get the checksum of your file in PowerShell:

   ```powershell
   Get-FileHash .\WinContextMenuEditor-1.2.0-x64-setup.exe
   ```

2. Compare it with the line for that file in `SHA256SUMS.txt` of the same release. Upper and lower case don't matter.
3. If they match, start the file and choose **More info**, then **Run anyway**. If they don't, delete the file and download it again.

## Developer mode for the modern menu

Without a signature, Windows shows [your own commands](commands.md) in the modern menu only in developer mode. Everything else works without it,
including your commands in the classic menu.

1. Open **Settings › Your commands in the modern menu** in the app and press **Developer settings**.
2. Turn on developer mode. In the settings of Windows it's under System › Advanced, and before version 25H2 under System › For developers.
3. Go back to the app and press **Let them in**.

> [!CAUTION]
> Developer mode lets apps be installed that nobody has signed. Turn it on only if you accept that.

## The archive and administrator rights

- **The archive is fine** for everything that applies only to you.
- **Install the app** if you want to change menus for all users.

Why: a helper program makes those changes, and Windows asks you before it starts. In `C:\Program Files` only an administrator can replace the helper.
In a folder of your own any program can, and then you'd give administrator rights to that one. The app warns you before Windows asks.

If you move the folder:

- your commands keep working in both menus;
- the icon in the notification area is back once you start the app from the new place;
- shortcuts to the app that you made in Win+X or Send to stop working.

## Update

Under **Settings › Updates** press **Check now**, or tick **Check each time the app starts**. If there's a newer version, the app offers to open its
page. It downloads and installs nothing by itself.

- **Installed:** run the new installer. It replaces the old version.
- **Archive:** close the app, and choose **Quit** in the menu of its icon if you turned that on. Replace the folder with the new one and start the app
  once.
- **The part for the modern menu** is renewed when you start the new version, if developer mode is on. Otherwise the older one goes on to work, and
  **Settings › Your commands in the modern menu** says so.
- **Version 1.0.0 on Windows on ARM:** take the files with `arm64` now. They replace the others.

Your settings, commands and history stay either way.

## Uninstall

### An installed app

Uninstall it like any other app, in the settings of Windows under Apps. The app asks you first, and one box decides what becomes of your data,
**Also remove my commands, the history and the settings**:

| | Not ticked | Ticked |
|---|---|---|
| The app, its package and its icon | Removed | Removed |
| Your commands in the classic menu | Keep working | Removed |
| Your commands in the modern menu | Kept, but not shown until the app is back and you let them in again | Removed |
| Settings and history | Kept | Removed: nothing can be undone after that |
| The order of New, if the app kept it | Stays | Windows sorts it again |

A second box, **Also bring back what I turned off or deleted**, undoes that first, for the items of Windows and of other programs. It lists what comes back
and what doesn't, and why. If something can't be written, nothing of the app is removed, so that the history is still there for another try.

### An unpacked archive

1. Press **Settings › Remove what the app keeps › Remove…**. It does the same as the first box above, and has the second one too.
2. Close the app and delete its folder.

### What stays in any case

- **What you turned off, blocked or deleted** of other programs, unless you tick the second box. Even then this stays:
  - what you deleted because its program was gone;
  - what something else has changed since, and what you turned off by restoring a copy. Undo these under History before you uninstall;
  - in a menu that Windows guards, what only its own settings can change.
- **Shortcuts** you made in Send to and Win+X, and programs you added to Open with.
- **Programs you blocked in the firewall** with the ready-made command. Use “Stop blocking” first, or delete the rules of the group
  `WinContextMenuEditor` in the Windows firewall.
- **What other users keep in their accounts:** their commands, history, settings and package. Each of them can remove it in the app before you
  uninstall it. Their icon ends and doesn't start again.

<details>
<summary>Install and uninstall without questions, for scripts</summary>

The installer takes the switches of Inno Setup, such as `/VERYSILENT /SUPPRESSMSGBOXES`.

To uninstall, start the app like this, **without** administrator rights. It asks for them itself:

```powershell
$app = "$env:ProgramFiles\WinContextMenuEditor\WinContextMenuEditor.exe"
(Start-Process $app '--uninstall --quiet' -Wait -PassThru).ExitCode
```

This keeps your data. With `--uninstall --quiet --with-data` that goes too. Neither brings back what you turned off.

| Exit code | Meaning |
|---|---|
| 0 | Done. The uninstaller has started and deletes the files a moment later |
| 1 | Something failed, for example administrator rights weren't given. What was done before that stays done |
| 2 | The window of the app is open. Close it and try again; nothing was changed |
| 3 | `--with-data` was started with administrator rights; nothing was changed |

Started with administrator rights, the app deletes no files in your account. Without `--with-data` it still uninstalls, but the folder
`%LOCALAPPDATA%\WinContextMenuEditor\modern-menu` stays.

This is for an installed app. One from the archive opens its window instead.

</details>
