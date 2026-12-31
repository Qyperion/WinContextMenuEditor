# Sets of commands

[← README](../README.md) · Commands for the right-click menu that others have made, ready to take.

## Take one

1. Click a set in the list, and then **Download raw file**.
2. In the app open **My commands**, choose **New › From a file…** and pick the file.
3. Look at what each command starts, pick the ones you want and press **Restore…**.

They're yours then: edit, turn off or delete them like any other, or undo it all in the history.

> [!NOTE]
> The commands are for both menus, and you choose which at **Add them to**. Without [developer mode](../docs/install.md#developer-mode-for-the-modern-menu) the modern
> menu can't have them, so the classic one is chosen for you. Turned it on later? Open the file again and choose **Both menus**: only what is missing is added.

## What there is

| Set | What it adds | For | Needs |
|---|---|---|---|
| [Git](git.wcmecopy) | A submenu with **Bash here** and **GUI here**, and **History in Git** for a file | Folders, their empty space, files | [Git for Windows](https://git-scm.com/downloads/win) in `C:\Program Files` |
| [7-Zip](7-zip.wcmecopy) | **Extract to a folder of its own**, **Pack into a .7z**, **Pack into a .zip**, **Test the archive** | Files and folders, or only archives | [7-Zip](https://www.7-zip.org) in `C:\Program Files` |
| [Visual Studio Code](vs-code.wcmecopy) | **Open with VS Code** | Files, folders, their empty space | [Visual Studio Code](https://code.visualstudio.com), installed for you alone, as its installer does by itself |
| [PowerShell 7](powershell-7.wcmecopy) | **Open PowerShell 7 here**, also as administrator | Folders, their empty space, drives | [PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell-on-windows) from its `.msi` |
| [Everything](everything.wcmecopy) | **Search here with Everything** | Folders, their empty space, drives | [Everything](https://www.voidtools.com) in `C:\Program Files` |

A program in another folder? Take the set, and change the program in the settings of each command.

## Add yours

1. Make the commands in the app and [try them](../docs/commands.md#try-it-before-you-save), also with a file called `Q&A.txt`.
2. On **My commands** press **Select**, pick them and press **Save to a file…**.
3. Open the file in a text editor and delete the line with `"seal"`: it's only of use on your own computer.
4. Put the file into this folder, add a line to the list above and open a pull request.

A test checks each file. It wants:

- only commands you made with the app, for yourself and not for all users;
- programs by a path that starts with `%ProgramFiles%`, `%ProgramFiles(x86)%`, `%LOCALAPPDATA%\Programs` or `%SystemRoot%`. By its name alone Windows could start a program that lies in the
  folder somebody has just clicked;
- nothing of your computer: neither its name nor your user folder.

What deletes files for good, or changes Windows in a way that nobody can take back, isn't taken.
