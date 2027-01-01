# Features

[← README](../README.md) · Everything the app can do, by what you want to get done.

**On this page:** [See and find](#see-and-find) · [Turn off](#turn-off-and-on) · [Your own commands](#add-your-own-commands) ·
[Special menus](#edit-the-special-menus) · [Arrange](#arrange-the-modern-menu) · [Keep it tidy](#keep-it-tidy) · [Undo and share](#undo-copy-and-share) ·
[The app itself](#the-app-itself) · [What it doesn't do](#what-it-doesnt-do)

## See and find

- **Both menus on one page.** The modern and the classic menu, by what you right-click: files, folders, the empty space inside them, the desktop,
  drives, This PC, the Recycle Bin and libraries.
- **By app.** The same items grouped by the app that added them, with those of single file types if you ask for it.
- **One file or folder.** Drop a file, folder or drive on the window to see [its own menu](menus.md#the-menu-of-one-file).
- **Real names.** “EPP” is what Windows calls an item that says “Scan with Microsoft Defender” in the menu. The app shows the name you know, as far as
  it knows the item, and keeps the other one in the details.
- **Search all menus** by name, app, command, file, registry key, class ID or package. “7zip” finds “7-Zip”. The items of single file types are
  searched when you ask for it, since that takes a few seconds.
- **Search by what you've seen in a menu.** Many extensions are registered by a name nobody has ever read. If a search finds nothing, **Ask the extensions what they show**: then “extract
  here” finds the extension behind it, [whatever it's called](menus.md#find-an-item-by-its-words).
- **Only what's off.** Have any page, the search and **By app** list only the items that are turned off, or only those that are on.
- **Details.** Why an item is off and since when, what's wrong with it, who signed its program, and which keys and files it comes from. If this app turned it off, you can undo that
  right there. If something else did, the app says that it doesn't know.
- **See what it adds.** The texts, icons and submenus an extension or app puts into the menu.
- **Measure how long the menu waits** for each item of a file, or let the page **Speed** measure all menus at once, and see
  [which item is the slowest](menus.md#find-what-makes-the-menu-slow).
- **Jump to it.** Open an item in the Registry Editor, export it as a `.reg` file, or open its file, app settings or Store page.

## Turn off and on

- **For you alone, at once.** The switch needs no administrator rights, even if the item is there for all users.
  [A few items](menus.md#for-you-or-for-all-users) are the exception.
- **For all users,** if you want that: **Turn off for all users** in the details.
- **Block in all menus for you** turns off the code behind an extension wherever it shows up.
- **Only with Shift.** Keep a command you seldom need out of the way: it shows only while you hold down Shift.
  [Which items can do that](menus.md#show-an-item-only-with-shift)
- **Turned off by another program?** Turn the item on here like any other.
- **For every type of file.** Turn a command off for `.mp4`, and the app offers to do the same for [all other types](menus.md#file-types) that have it.
- **Many at once.** Press **Select**, or click with Ctrl or Shift held down, or take all items of an app. It's one question, one entry in the
  history and one undo.
- **Single entries of 7-Zip, WinRAR, Bandizip and the NVIDIA Control Panel.** Turn them on or off, or take them out of their submenu. The app
  changes the settings of these programs for you.
- **Delete** items of the classic menu, New, Send to and Win+X, and whatever you added yourself.

## Add your own commands

- **In the modern menu, the classic one or both.** A command in both is one: you edit, turn off, delete and undo it once.
- **Start anything:** a program, a script, an installed app, a link, a file or a folder. As administrator, if you like.
- **Try it first.** Start the command from the form, with a file made for it or one of yours, before anything is saved.
- **Decide when it shows:** for which places, which file extensions or names, and for how many selected files.
- **Submenus** of several levels, with separators, in your order.
- **Ready-made commands** to add with one press: open a terminal here, also with a profile of yours, copy a path without quotation marks, shrink or convert a picture, move what is
  selected to a new folder, block a program in the firewall, and more.
- **From the classic menu.** Copy a command of another app, such as “Open Git Bash here”, into the modern menu.
- **Duplicate** a command, or save one or several to a file for another computer.
- **Take a set** that others have made, for [Git, 7-Zip and other programs](../commands/README.md).

More on the page [Your own commands](commands.md), also on [file names that look like commands](commands.md#file-names-that-look-like-commands).

## Edit the special menus

| Page | What you can do |
|---|---|
| [File types](menus.md#file-types) | The items of files with one extension, of images, programs, shortcuts and Store apps, and of folders with pictures, music or videos |
| Right-button drag | What apps add when you drag with the right mouse button |
| [New](menus.md#new) | Turn items off, rename them, change the icon, give a new file a text or a template, keep your own order |
| [Send to](menus.md#send-to-and-winx) and [Win+X](menus.md#send-to-and-winx) | Add, rename, turn off, run as administrator, bring back the defaults |
| [Open with](menus.md#open-with) | The programs offered for any file, and the offer to look in the Store |

## Arrange the modern menu

Windows is getting a modern menu you can arrange, under Settings › Personalization › Context menu. Where you have it already, the app has the same
switches:

- turn the commands of Windows itself on or off, such as Send to, Print and Copy as path;
- put the commands of an app into the main menu or under “App extensions”;
- change the other switches of that page under **Settings › Arrange the modern menu**.

Where Windows accepts these changes only from its own page, the app shows the switches and opens that page for you.

**The classic menu opens instead of the modern one?** A broken value in one of these switches can be the reason. The app says which one it is, and
**Put it right** repairs it.

## Keep it tidy

- **Suggestions.** Known items that many people turn off, as far as they're in your menus. Each says what you'd miss or how to do the same without it.
  Those hardly anyone misses are picked already. One press turns off what's picked, in both menus and for all file types.
- **Speed.** What makes a right-click slow, whatever you click, to be turned off with one press.
- **Leftovers.** What removed apps left behind, and what is missing for it to work. **Delete all** clears it. Items of Windows itself aren't listed, nor
  is what may only be out of reach, such as a program on a drive that isn't connected, or what Explorer can't load, since it's made for 32-bit programs or for
  another kind of processor.
- **New items.** What other programs [added or turned on again](new-items.md) since you looked last, when the app starts or at once.

<a href="images/leftovers-light.webp"><picture><source media="(prefers-color-scheme: dark)" srcset="images/leftovers-dark.webp"><img src="images/leftovers-light.webp" width="830" alt="The page Leftovers: items of 7-Zip and VLC whose files are gone"></picture></a>

## Undo, copy and share

- **See it first.** Before a change for all users, the app shows what it writes to the registry.
- **History.** Every change can be undone, in any order and after a restart. **Put it right** is the one exception.
- **Several at once.** Open a change in the history to undo it with all newer ones. The app lists them first, leaves what something else has changed since, and
  can make them all again.
- **[Copies](copies.md).** Keep all your menus in one file, see what has changed since, and restore what you pick, here or on another computer.
- **Save list.** Save the page you see, or all menus, as a table for Excel or as a web page. It has paths of your computer in it, so look through it
  before you send it to somebody.

## The app itself

- **Menu that opens first.** Have a right-click open the [classic menu](classic-menu.md) instead of the modern one, under **Settings**. The app also tells you when an older
  setting for that has stopped working.
- **Twelve languages:** English, Chinese (Simplified), French, German, Italian, Japanese, Polish, Portuguese (Brazil), Russian, Spanish, Turkish and
  Ukrainian.
- **Light and dark theme,** and a compact list with one line per item.
- **One window.** It opens where you closed it, and starting the app again brings it to the front. What other programs changed in the meantime is in
  the list when you come back.

### When a change shows

Most changes show with the next right-click. For a few, Explorer has to be started again. The app tells you when that's needed and offers to do it.

<details>
<summary>What needs a restart of Explorer</summary>

- which menu opens first;
- items you block;
- app commands of the modern menu;
- the entries of Bandizip;
- the two switches for all users: drives in Send to, and the Store in Open with.

If your Windows has [the menu you can arrange](#arrange-the-modern-menu), that menu shows changes to app commands at once, and also opens first again at
once. Only the classic menu still needs the restart.

</details>

## What it doesn't do

- **It never changes what a double-click does,** or which program opens a file.
- **It can't turn off Cut, Copy, Delete and the like.** Windows puts them into every menu itself.
- **It can't turn off AI actions,** a submenu of Windows for `.jpg`, `.jpeg` and `.png` files. It lists it and opens the page of Windows where you can turn
  off the apps behind it. Some versions of Windows drop the submenu once all of them are off, others show it empty. The menu you can arrange doesn't
  have it.
- **It can't take Share out of only one menu.** Windows puts it into both at once. The Share button of Explorer stays.
- **It can't copy or edit what an app does with code of its own.** Turning that off works.
