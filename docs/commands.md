# Your own commands

[← README](../README.md) · How to put your own commands and submenus into the right-click menus, and what they can do.

**On this page:** [Add a command](#add-a-command) · [Try it](#try-it-before-you-save) · [Modern or classic](#modern-or-classic-menu) · [Ready-made](#ready-made-commands) ·
[Arguments](#what-the-arguments-can-hold) · [When it shows](#when-a-command-shows) · [Submenus](#submenus) · [Copy one](#copy-a-command-of-another-app) ·
[The package](#the-package-for-the-modern-menu) · [Limits](#limits) · [File names that look like commands](#file-names-that-look-like-commands)

## Add a command

1. Open **My commands**, or the page of a menu such as **Files**, and choose **New › Command…**.
2. Enter a name.
3. Press **Browse…** and choose what to start: a program or script, an installed app, a file or a folder. You can also type a link such as
   `https://…`.
4. Leave `"%V"` in the arguments if the program should get what you right-clicked. **What the program gets** shows the result.
5. Press [**Try it**](#try-it-before-you-save) to see what it does.
6. Tick the menus and the places it's for, and press **Save**.

Later you find it under **My commands**:

<a href="images/my-commands-light.webp"><picture><source media="(prefers-color-scheme: dark)" srcset="images/my-commands-dark.webp"><img src="images/my-commands-light.webp" width="830" alt="The page My commands with five commands and submenus for both menus and one for the classic menu"></picture></a>

- **Edit…** changes it, and **Duplicate…** makes a second one from it.
- **Save to a file…** is for another computer. Open the file there with **New › From a file…**. For several commands in one file press **Select** first.
- **Others have made some too:** there are [sets of commands](../commands/README.md) for Git, 7-Zip and other programs.

## Try it before you save

**Try it** in the form starts the command at once, just as it stands there and with what it would get from the menu. Nothing is saved or added to a menu.

- **It gets something made for it:** a small file with the first extension you named, or an empty folder. It lies in the folder for temporary files, and is gone when you
  close the form. For programs it's a copy of a small one of Windows.
- **Try with a file…** takes one of yours instead. The command then does to it whatever it does.
- **Below the button** you read whether Windows started it, and with which code it ended if that took no longer than a few seconds.
- **For a drive** there's nothing harmless to make, so you choose a folder or a drive yourself.

## Modern or classic menu

A command can be in both. It's still one command, which you edit, turn off, delete and undo once.

| | Modern menu | Classic menu |
|---|---|---|
| Needs | [The package](#the-package-for-the-modern-menu), and developer mode if the release isn't signed | Nothing |
| Works without the app | Yes, as long as the package is there | Yes, even after you uninstall it |
| Places | Files, folders, their background, the desktop, drives | The same, and This PC, the Recycle Bin and libraries |
| Files by name (regular expression) | Yes | No, it shows for all files |
| Several files | Starts once for each, or once with all of them | Starts once for each |
| More than 100 files selected | Starts for all of them | Starts for one of them only: a limit of Windows |
| Separators and commands of Windows | No | Yes |
| Icon for the dark theme, own starting folder | Yes | No |
| For all users | No | Yes, if you choose that when you add the command and leave out the modern menu. Takes administrator rights |

**One or several in the modern menu.** If only one of your commands fits what you right-click, it stands there by itself. Several share one submenu. You
choose its name, icon and order under **My commands** with **Order in the modern menu**.

**“App extensions”.** Some versions of Windows have this submenu for the commands of apps. Yours go into the main menu instead, and
**Settings › Place in the modern menu** changes that. Where Windows accepts it only from its own settings, they start out under “App extensions”, and you
move them there.

**Other file managers.** Files 4.4 shows your commands of the modern menu too, for files, folders, their background and drives. That takes the part for the modern menu of
version 1.2.0 or newer: see [Update](install.md#update). Items of packaged apps that you turn off stay in the menu of Files, which doesn't heed that. Other file managers weren't tried.

## Ready-made commands

One press on the page **Ready-made commands** adds one, only for you, to both menus or to the one you choose. You can edit or delete it like any
other.

| Group | Commands |
|---|---|
| Open here | Terminal, Command Prompt and PowerShell, each also as administrator · Terminal with [a profile](#the-terminal-with-a-profile) such as Git Bash or Ubuntu |
| Files and folders | Copy the path without quotation marks, the name, the text of a file or a list of files · Open in Notepad, also as administrator · Copy to, Move to · Open in a new window · Move to a new folder · Paste as link · Shrink picture · Convert picture · Unblock file · File hash · Attributes |
| Programs and libraries | Run with arguments · Internet access: block a program in the firewall · Register library |
| Explorer | Show hidden files · Show file name extensions · Empty the Recycle Bin · Refresh icons · Restart Explorer |
| Windows | Take a screenshot · Switch between light and dark · Windows tools · Power · Power plan |

Copy to, Move to, Show hidden files, Show file name extensions and Empty the Recycle Bin are commands of Windows itself, so they go only into the
classic menu. Move to a new folder needs all selected items at once, so it goes only into the modern one.

A few things to know about those that make or change files:

- **Nothing is ever overwritten.** When a name is taken, the new file gets “(2)” after it.
- **Shrink picture and Convert picture** keep which side is up, the date taken and the camera. A converted picture loses the rest, such as the place. A smaller picture is not enlarged,
  and of a file with several pictures the first is taken. For WebP and HEIC, Windows needs the extension from the Microsoft Store.
- **Paste as link** makes a hard link of a file and a junction of a folder. Some programs replace a file when they save it: then the two part ways. Deleting one of two linked files
  leaves the other. Across drives Windows allows it only to administrators or in developer mode, and tells you so.
- **Move to a new folder** takes a few hundred items at a time. More than that end up in several folders.
- **Unblock file** cannot be undone. It is the same as **Unblock** in the properties of the file.

### The terminal with a profile

**Terminal with a profile › Choose…** lists the profiles of Windows Terminal, and of its Preview if you have that too. Tick one to get a command such as “Open here: Ubuntu”,
or several to get a submenu. It can also open them as administrator.

- **The list comes from the settings of the terminal.** If it's empty, open the terminal once: it finds WSL, PowerShell 7, Visual Studio and others by itself. What you have
  hidden there isn't listed here either.
- **A new window or a new tab?** That's for the terminal to decide, in its own settings.
- **If you delete a profile,** its command opens the default one, or the plain Command Prompt, and the terminal says nothing.
- **A profile that goes to a folder of its own,** as those of Cygwin and MSYS2 do, opens there and not where you clicked.
- **A terminal from Scoop or from an unpacked archive** isn't found. Add a command for its `wt.exe` yourself.

## What the arguments can hold

**Insert** puts these in for you:

| Write | The program gets |
|---|---|
| `"%V"` | The full path of what was right-clicked. In the empty space of a folder it's that folder |
| `"%W"` | The folder it's in |
| `"%FileName%"` | Its name, such as `Report.pdf` |
| `"%BaseName%"` | Its name without the extension: `Report` |
| `"%Extension%"` | Its extension: `.pdf` |
| `%TEMP%`, `%USERPROFILE%` … | An environment variable |

- **Keep the quotation marks.** Without them a path with spaces reaches the program in pieces.
- **To pass on a quotation mark** itself, write `\"`. Percent signs and drives such as `C:\` need no extra care.
- **Store apps:** only some of them can get the file. The list of apps says which. The others are just opened.
- **Links, documents and folders** are only opened, so they take no arguments.

## When a command shows

You choose in the form:

- **Places:** files, folders, the empty space inside them, the desktop, drives and so on.
- **Which files:** all, or those with the extensions you name. In the modern menu also those whose name matches a regular expression.
- **How many:** for up to 15 selected files, only for one, or for any number.
- **Only with Shift** held down, in the classic menu.
- **Only in Explorer windows,** not on the desktop.

**More options** also has the window size, the starting folder, and other arguments for several files.

## Submenus

1. Choose **New › Submenu…** and give it a name.
2. Fill it with **Edit what is in it…**: commands, ready-made ones, commands of Windows, separators and further submenus.
3. Move an entry with Alt+Up and Alt+Down, or turn it off without deleting it.

The modern menu can't open a submenu inside another one. It lists the entries one by one instead, such as “Attributes › Hide”.

## Copy a command of another app

Some commands, such as “Open Git Bash here”, are only in the classic menu. To have one in the modern menu too, choose **Add to the modern menu…** in its
details, or **New › From the classic menu…**. The form opens filled in, and says what the modern menu can't do the same way.

It's a copy: the original stays, and your copy stays even when the other app is removed. What an app does with code of its own can't be copied.

## The package for the modern menu

Windows shows commands in the modern menu only for apps that have a package. So the app registers a small one: after asking you, only for you, and
without administrator rights.

- It's listed as **WinContextMenuEditor (modern menu)**.
- It holds one library, which Windows runs in a process of its own (`dllhost.exe`), never in Explorer.
- It lies apart from the app, so your commands stay when you move or update the app.
- Take it out with **Settings › Your commands in the modern menu › Take them out**, or without the app:

  ```powershell
  Get-AppxPackage WinContextMenuEditor | Remove-AppxPackage
  ```

  Your commands are kept, and are back once you let them in again.

## Limits

In the classic menu:

- **A submenu shows only 16 commands and submenus,** and those in the submenus inside it count too. The app tells you when there are more.
- **A PowerShell window shows for a moment** when a command runs as administrator, uses a name such as `%BaseName%`, sets the look of the window, or
  opens something that isn't a program. Windows can't do that there by itself.
- **A file name with a variable in it,** such as `%PATH%`, reaches `cmd` and `.bat` files changed: the Command Prompt fills the variable in.

In the modern menu:

- **All files at once:** if their paths don't fit into one command line, the program starts again for the rest. That's after some 32,000
  characters, or 7,500 for `.bat` and `.cmd` files and the Command Prompt.

In both, a name has at most 79 characters. Windows leaves out a command with a longer one.

## File names that look like commands

A file can be called `Q&A.txt`. The Command Prompt could take the `&` for the end of one command and run the rest as another. The app hands names over
so that this doesn't happen, but some lines undo that.

**The safe way:** start the program or the `.bat` file directly. Choose it with **Browse…**, leave `"%V"` in the arguments, and that's all. The rest of
this section is for lines with `cmd`, `start` or a script in them.

**Safe:**

- a normal program, such as `notepad.exe`, with `"%V"`: the Command Prompt isn't involved;
- a `.bat` or `.cmd` file as the program, with `"%V"`. What the file then does with the name is up to the file;
- `cmd.exe` with a command or a program in the line, such as `/c type "%V"` or `/c start "" program.exe "%V"`.

**Not safe, and the form warns you:**

| In the line | Why |
|---|---|
| `start` with a `.bat` file, or with the name itself: `start "" "%V"` | Another Command Prompt reads the name once more |
| `cmd` once more: `/c cmd /c type "%V"` | The same |
| `for /f` with a command in its brackets that gets the name | The same |
| `%CD%` without quotation marks | The folder's name can have an `&` too. Write `"%CD%"`. For `start` and `cmd` even that isn't enough |

Moving such a line into a `.bat` file doesn't make it safer.

> [!WARNING]
> **The form doesn't warn about a name inside a PowerShell script,** such as `-Command "Get-Item '%V'"`: there the name becomes a part of the script. Use
> `-File script.ps1 "%V"`, as the app does when you choose a `.ps1` file. The same goes for other script languages.

**In Send to,** Windows itself hands the names over. If a path has an `&` and no space, a `.bat` or `.cmd` file there runs a part of it. Make a command of
your own for such a file instead.

<details>
<summary>What else the form warns about</summary>

- **It can't tell how the Command Prompt will read the line.** Try the command with a file called `Q&A.txt` before you rely on it.
- **The second of several files may be started.** This happens where the Command Prompt takes one path and gets several, as with `if exist "%V"`.
  Enter other arguments for several under **More options**, or let the command start once for each file.
- **The quotation marks become part of the text,** as with `echo %V` or `set x=%V`. That's safe, but maybe not what you want. In a `.bat` file, `%~1`
  is the name without them.

The app warns about a command of another program only once you change what that command starts.

</details>
