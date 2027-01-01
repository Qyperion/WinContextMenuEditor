<p align="right">🌐 <b>English</b> · <a href="README.zh-CN.md">简体中文</a> · <a href="README.uk.md">Українська</a></p>

<div align="center">

<img src="docs/images/icon.svg" width="88" height="88" alt="">

# WinContextMenuEditor

**Clean up the right-click menu of Windows 11 and make it your own.**

A free, open-source app that shows what every program has put there.<br>
Turn off what you never use, add commands of your own, and undo your changes whenever you like.

[![Build and tests](https://github.com/Qyperion/WinContextMenuEditor/actions/workflows/verify.yml/badge.svg?branch=main)](https://github.com/Qyperion/WinContextMenuEditor/actions/workflows/verify.yml)
[![Windows 11](https://img.shields.io/badge/Windows-11-0078D4)](docs/install.md#what-you-need)
[![12 languages](https://img.shields.io/badge/languages-12-0E7C9B)](#-languages)
[![Tests: 5,900+](https://img.shields.io/badge/tests-5%2C900%2B-2F9E44)](CONTRIBUTING.md#build-run-and-test)
[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![License: MIT](https://img.shields.io/badge/license-MIT-E0A63A)](LICENSE)

**[👀&nbsp;Take&nbsp;a&nbsp;look](#-take-a-look)** · **[🚀&nbsp;Install](#-install)** · **[🔒&nbsp;Safety](#-safe-to-try)** · **[🆚&nbsp;Comparison](#-how-it-compares)** · **[❓&nbsp;Questions](#-questions)** · **[📚&nbsp;Documentation](#-documentation)**

<a href="docs/features.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/hero-dark.webp"><img src="docs/images/hero-light.webp" width="830" alt="The page Files with a switch for each item of the menu, and the real menu beside it, with a submenu of one's own"></picture></a>

</div>

## ✨ What it does

- 🧹 **Both menus on one page.** The modern one and the classic one behind “Show more options”, for files, folders, the desktop, drives and more. Each item has a switch.
- 🙋 **Only for you.** Turn off what a program added, just for yourself. Other users keep it, and you hardly ever need administrator rights.
- ⌨️ **Or only with Shift.** A command you seldom need stays out of the way until you hold down Shift.
- ➕ **Your own commands,** in both menus, with icons and submenus. Try each one before you save it. 67 are ready to add.
- ⏱️ **Finds the slow ones.** Measures all menus at once and names what keeps them waiting.
- 🔔 **Watches for new items.** Tells you when a program adds something, and turns it off for you if you like.
- ↩️ **Undo.** Every change is in the history. A copy backs up all your menus in one file.
- 🧩 **The special menus too:** New, Send to, Open with and Win+X, the menu of the Start button.

## 🪄 Before and after

<a href="docs/features.md#turn-off-and-on"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/before-after-dark.webp"><img src="docs/images/before-after-light.webp" width="830" alt="The right-click menu of a photo. Before: 15 lines. After: 8 lines, one of them a submenu with four commands of one's own"></picture></a>

The real menu of one photo: 15 lines before, 8 after. One of the eight is a submenu of your own.

## 👀 Take a look

### 🧹 Turn off what you never use

The page **Suggestions** knows 53 items that many people do without, and tells you what you'd lose, or how to do the same another way. Tick them, press once, and they're turned off in both menus.

<a href="docs/features.md#keep-it-tidy"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/suggestions-dark.webp"><img src="docs/images/suggestions-light.webp" width="830" alt="Suggestions: Edit with Clipchamp, Cast to Device, Give access to and Include in library, each with what to do without it"></picture></a>

Need a command only now and then? Let the classic menu show it [only while you hold down Shift](docs/menus.md#show-an-item-only-with-shift).

### ⏱️ Find out what makes it slow

The page **Speed** measures all menus at once: of pictures, documents, archives, folders and the desktop. It names what takes the longest, and you turn off what you can do without.

<a href="docs/menus.md#find-what-makes-the-menu-slow"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/speed-dark.webp"><img src="docs/images/speed-light.webp" width="830" alt="The page Speed: Edit with Clipchamp takes the longest, 138 ms the first time, then Open in Terminal, Edit in Notepad, Edit with Notepad++ and Scan with Microsoft Defender, each with a box to pick it"></picture></a>

Or drop a file of your own on the window. You see its menu, where each item comes from, and how long the menu waits for it.

### ➕ Add commands of your own

Start a program, a script, an app, a link or a folder. Choose the files and places it's for, and put it into a submenu if you like. The form shows what the program will get, and **Try it** starts the command before you save anything.

You don't have to begin from nothing. 67 [ready-made commands](docs/commands.md#ready-made-commands) shrink pictures, move files to a new folder, copy a path without quotation marks and more. Others have made [sets](commands/README.md) for Git, 7-Zip, Visual Studio Code and other programs, and you can save yours to a file too.

The modern menu shows your commands only in [developer mode](docs/install.md#developer-mode-for-the-modern-menu).

<a href="docs/commands.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/commands-dark.webp"><img src="docs/images/commands-light.webp" width="830" alt="The form of the command Pack with today's date, and a submenu with commands of one's own"></picture></a>

### 🔔 Know what programs add

See what a program puts into the menu before you decide whether to keep it. And if you want, a small icon near the clock tells you when a program adds something new.

<p align="center">
<a href="docs/menus.md#find-what-makes-the-menu-slow"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/adds-dark.webp"><img src="docs/images/adds-light.webp" width="412" alt="What WinRAR adds: a submenu with four entries. The menu waits 2 ms for it"></picture></a>
<a href="docs/new-items.md#tell-me-at-once"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/news-dark.webp"><img src="docs/images/news-light.webp" width="412" alt="A notification: Git added 6 items, with the buttons Turn off and Show"></picture></a>
</p>

### ↩️ Change your mind later

Undo any change in the history, in any order, even weeks later, or one with all that came after it. A [copy](docs/copies.md) goes further: it keeps all your menus in one file, shows what has changed since, and restores them here or on another computer.

<a href="docs/features.md#undo-copy-and-share"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/history-dark.webp"><img src="docs/images/history-light.webp" width="830" alt="The history: items turned off, deleted and sorted, each with a button Undo"></picture></a>

### 🧩 And there's more

| Page | What you can do |
|---|---|
| **New** | Turn items off, rename them, add a type of file, keep your own order |
| **Send to** and **Win+X** | Add, rename and turn off shortcuts, bring back those of Windows |
| **Open with** | Choose which programs Windows offers for any file |
| **File types** | See what only `.jpg` files, videos, archives or shortcuts have in their menu, and turn an item off for all types at once |
| **Leftovers** | Find items of programs that are long gone, and delete them all at once |

**Want the old menu back?** The app can make every right-click [open the classic one](docs/classic-menu.md), also where the registry tweak has stopped working. It can also turn off single entries of 7-Zip, WinRAR and Bandizip. See [Features](docs/features.md) for everything it can do.

## 🚀 Install

You need Windows 11, and nothing else. Get a file from the [newest release](https://github.com/Qyperion/WinContextMenuEditor/releases/latest):

| File | Choose it if |
|---|---|
| 📦 `WinContextMenuEditor-…-setup.exe` | You're not sure. It installs the app like any other |
| 🗜️ `WinContextMenuEditor-…-portable.zip` | You don't want to install anything. Unpack it and start `WinContextMenuEditor.exe` |

Each comes twice: with `x64` in its name for an Intel or AMD processor, and with `arm64` for Windows on ARM. [Which one do I have?](docs/install.md#what-you-need)

<details>
<summary><b>Windows says it “protected your PC”</b></summary>

The files aren't signed, so Windows doesn't know who made them. Compare the checksum of your file with `SHA256SUMS.txt` of the same release, then choose **More info** and **Run anyway**. [Step by step](docs/install.md#windows-warns-about-the-file)

</details>

<details>
<summary><b>My commands don't show in the modern menu</b></summary>

Without a signature, Windows shows them there only in developer mode. The app leads you to that switch. It also lets apps be installed that nobody has signed, so read [what it means](docs/install.md#developer-mode-for-the-modern-menu) first. Everything else works without it, including your commands in the classic menu.

</details>

See [Install](docs/install.md) for how to update and uninstall.

## 🔒 Safe to try

- **It can be undone.** Turning an item off deletes nothing. What you delete can be brought back from the history.
- **It asks for no rights it doesn't need.** The window runs as a normal program. Changes for all users go through a small helper, after Windows has asked you, and you see beforehand what is written.
- **It leaves double-clicks alone.** Which program opens your files is never changed.
- **It keeps to itself.** No account, no telemetry. It goes online only to check for a new version, and only if you want that.
- **You can read all of it.** The code is here, and more than 5,900 tests run on every change.

See [Privacy and security](docs/privacy-and-security.md) for more.

## 🆚 How it compares

There are other good editors, and one of them may suit you better. The table is from January 2027.

✅ yes · 🟡 partly · ➖ no

| | **WinContext­MenuEditor** | [Context Menu Manager&nbsp;Plus](https://github.com/PLFJY/ContextMenuMgr) | [Context­Menu­Manager](https://github.com/Jack251970/ContextMenuManager) | [Custom Context Menu](https://github.com/ikas-mc/ContextMenuForWindows11) | [Easy Context Menu](https://www.sordum.org/7615/easy-context-menu-v1-6/) |
|---|:---:|:---:|:---:|:---:|:---:|
| Turn off items of the modern menu | ✅ | ✅ | 🟡 a few, others by ID | ➖ | ➖ |
| Turn off items of the classic menu | ✅ | ✅ | ✅ | ➖ | 🟡 some places |
| Your own commands in the modern menu | 🟡 [developer mode](docs/install.md#developer-mode-for-the-modern-menu) | ➖ | ➖ | ✅ | ➖ |
| Your own commands in the classic menu | ✅ | ✅ | ✅ | ➖ | ✅ |
| New, Send to, Open with, Win+X | ✅ | ✅ | ✅ | ➖ | ➖ |
| Turn an item off only for yourself | ✅ | 🟡 modern menu | ➖ | ➖ | ➖ |
| Works without administrator rights | ✅ | 🟡 if installed | ➖ | ✅ | 🟡 starts without them |
| See the menu of one file | ✅ | 🟡 opens the right page | 🟡 opens the right page | ➖ | ➖ |
| Measure what makes it slow | ✅ | ➖ | ➖ | ➖ | ➖ |
| Watch for new items | ✅ | 🟡 if installed | 🟡 at sign-in | ➖ | ➖ |
| Undo changes later | ✅ | 🟡 deletions | 🟡 deletions | ➖ | 🟡 its own items |
| All menus in one file, to restore | ✅ | ➖ | 🟡 what is on or off | 🟡 its own items | 🟡 its own items |
| List what removed programs left | ✅ | ➖ | 🟡 in submenus | ➖ | ➖ |
| Change the menus of `.exe` files and shortcuts for all users | ➖ only for you | ✅ | ✅ | ➖ | 🟡 `.exe` |
| Switches for the taskbar, Start and Explorer | ➖ | ✅ | ✅ | ➖ | 🟡 a few |
| Ready-made commands | 67 | 70+ | about 80 | 22 | about 50 |
| Languages | 12 | 3 | 10 | 1, others as files | 34 |
| Windows 10 | ➖ | ✅ | ✅ | ➖ | ✅ |
| Version for Windows on ARM | ✅ | ✅ | ➖ | ✅ | ➖ |
| How you get it | installer, zip | winget, installer, one&nbsp;file | one&nbsp;file | Microsoft Store | zip |
| License | MIT | GPL-3.0 | GPL-3.0 | LGPL-3.0 | closed, free |
| Newest version | 1.2.0, 2027 | 1.9.2, 2026 | 4.0.0.9, 2026 | 5.9.0.2, 2026 | 1.6, 2015 |

**Take another one if…**

- all you want is your own commands in the modern menu: **Custom Context Menu** is made for just that. It's signed and comes from the Microsoft Store, so it needs no developer mode;
- new items of the classic menu have to stay off for everybody on the computer: **Context Menu Manager Plus** has a service for that, if you install it;
- you have Windows 10, or want switches for the taskbar, Start and Explorer too: **Context Menu Manager Plus** or **ContextMenuManager** (needs .NET 10).

<details>
<summary>Others that aren't in the table</summary>

- [Windows 11 Context Menu Manager](https://github.com/branhill/windows-11-context-menu-manager) does one thing simply: it turns items that apps add to the modern menu on and off.
- [OpenShellMenu](https://github.com/pandaJS404/OpenShellMenu) is new, from December 2026. It draws both menus as they look on your computer and turns items off there, for you alone. It covers Open with too, and New, though that one for everybody on the computer. It keeps snapshots to go back to.
- [ContextMenuManager by medallyon](https://github.com/medallyon/ContextMenuManager), not the one in the table, shows the real menu of the desktop, a folder, a drive and a few file types, and turns its items on and off. It can do that from the Command Palette of PowerToys too, which takes developer mode.
- [ShellExView](https://www.nirsoft.net/utils/shexview.html) and [ShellMenuView](https://www.nirsoft.net/utils/shell_menu_view.html) of NirSoft list and turn off shell extensions of every kind and the commands of all file types. Their last versions are of 2019.
- [Nilesoft Shell](https://github.com/moudey/Shell) goes another way: it puts a menu of its own in place of that of Windows, set up in a text file.

</details>

Is a line wrong or out of date? [Tell me](https://github.com/Qyperion/WinContextMenuEditor/issues), and I'll put it right.

## ❓ Questions

<details>
<summary><b>Will my changes survive updates?</b></summary>

Mostly. The app notes in your account that an item is off and leaves the program's own entry alone, so most program updates don't bring it back. If one does, the app tells you and turns it off again with one click, or [by itself](docs/new-items.md#turn-items-off-automatically).

</details>

<details>
<summary><b>What can't it turn off?</b></summary>

Cut, Copy, Rename, Delete and the like: Windows puts them into every menu itself. It does the same with **AI actions**, a submenu for pictures. The app lists that one and opens the page of Windows where you can turn off what it offers.

</details>

<details>
<summary><b>Windows has a page for this now. Why use an app?</b></summary>

Some newer versions have **Settings › Personalization › Context menu**. That page is only about the modern menu. This app has the same switches where Windows allows it, and all the rest beside them: the classic menu, New, Send to, your own commands, undo.

</details>

<details>
<summary><b>Does it have to run all the time?</b></summary>

No. Close it, and the menus stay as you left them. Only the icon that tells you about new items keeps running, if you turn it on.

</details>

<details>
<summary><b>What happens to my commands if I uninstall it?</b></summary>

You choose. Those in the classic menu can stay and keep working without the app. Those in the modern menu wait until it's back. [What stays and what goes](docs/install.md#uninstall)

</details>

## 🌍 Languages

English, Chinese (Simplified), French, German, Italian, Japanese, Polish, Portuguese (Brazil), Russian, Spanish, Turkish and Ukrainian. The app takes the language of Windows, or the one you choose.

Most translations haven't been read yet by anybody who speaks the language every day. Found a clumsy word? [Correct it](CONTRIBUTING.md#correct-a-word): the texts of a language are all in one file.

## 📚 Documentation

| Page | What's in it |
|---|---|
| [Features](docs/features.md) | Everything the app can do, and what it doesn't do |
| [Install](docs/install.md) | Which file to take, developer mode, updates, uninstalling |
| [Your own commands](docs/commands.md) | Trying them, arguments, submenus, the modern and the classic menu, limits |
| [Sets of commands](commands/README.md) | Commands others have made, ready to take, and how to add yours |
| [The menus](docs/menus.md) | One file, what makes them slow, file types, New, Send to, Win+X, Open with, for you or for all users |
| [New items](docs/new-items.md) | How the app finds what programs add, and turns it off |
| [Copies](docs/copies.md) | All your menus in one file |
| [The classic menu](docs/classic-menu.md) | How to have it open first, and why the old registry tweak stopped working |
| [Privacy and security](docs/privacy-and-security.md) | The network, administrator rights, what is stored where |
| [Changelog](CHANGELOG.md) | What's new |

## 🛠️ Build it yourself

```powershell
git clone https://github.com/Qyperion/WinContextMenuEditor.git
cd WinContextMenuEditor
dotnet run --project src/Desktop
```

You need the .NET 11 SDK. The app is written in C# with WinUI 3 and compiled ahead of time. See [Contributing](CONTRIBUTING.md) for tests, translations and releases, and [Security](SECURITY.md) for how to report a security problem.

## 📄 License

[MIT](LICENSE). A release also holds work of others: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) names all of it. The names and icons of other programs in the pictures belong to their owners.
