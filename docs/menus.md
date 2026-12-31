# The menus

[← README](../README.md) · What you can do with the menu of a single file, with file types, New, Send to, Win+X and Open with, and whom a change
applies to.

**On this page:** [One file](#the-menu-of-one-file) · [What makes it slow](#find-what-makes-the-menu-slow) · [Find by its words](#find-an-item-by-its-words) ·
[For you or for all](#for-you-or-for-all-users) · [Only with Shift](#show-an-item-only-with-shift) · [File types](#file-types) · [New](#new) · [Send to and Win+X](#send-to-and-winx) ·
[Open with](#open-with)

## The menu of one file

1. Drop a file, a folder or a drive anywhere on the window. Or open **One file or folder** and choose one.
2. You see the items of its modern and its classic menu. Each says where it comes from: all files, files with this extension, files of this kind, or
   the program that opens it.
3. Turn off what you don't want.

Good to know:

- **The real menu may have fewer items.** Extensions and apps decide by their own code whether they show up for a file and what they're called. Commands
  can have a condition that only Windows checks. The app checks your own commands too, and those that are only for certain file extensions.
- **Cut, Copy, Delete and the like** aren't listed, since they can't be turned off.
- **A shortcut** also gets the commands of what it leads to. The app lists them apart.
- **Several files at once:** the app shows the menu of the first.
- **A server that doesn't answer:** the app goes by the name of the file and says so.

### Find what makes the menu slow

Press **Measure how long the menu waits** on the same page. The app asks every extension and app for its items, and names the slowest. You get two
numbers:

| Number | What it is |
|---|---|
| **Each time** | What most right-clicks are like: everything is loaded already |
| **The first time** | The files have to be loaded first, as after you sign in |

<a href="images/measure-light.webp"><picture><source media="(prefers-color-scheme: dark)" srcset="images/measure-dark.webp"><img src="images/measure-light.webp" width="830" alt="The menu of one photo, measured. The slowest item is named above the list, and each item has its two times"></picture></a>

If one of them takes long and you can do without it, turn it off.

**See what it adds** in the details of an item asks only that one, and shows its texts, icons and submenus.

**All menus at once:** the page **Speed** asks for a picture, a document, an archive, a folder, the empty space in one and the desktop, one after another. That takes a few seconds, or longer with many
extensions. You read what takes the longest, pick what you can do without and turn it off, and see how long each menu waits. It uses small files and a folder made for it, so with a large file
of yours it may take longer: drop that on the window instead.

<a href="images/speed-light.webp"><picture><source media="(prefers-color-scheme: dark)" srcset="images/speed-dark.webp"><img src="images/speed-light.webp" width="830" alt="The page Speed: what takes the longest in all menus, each with its two times and a box to pick it"></picture></a>

**New items** can be measured too, before you decide whether to keep them: press the same button on the page **New items**.

All of it is harmless. Each item is asked in a process of its own, so one that crashes or never answers affects neither the app nor Explorer. Nothing is
started or changed.

### Find an item by its words

You've seen “Send with Transfer” in a menu, type that into the search and nothing comes up: the extension is registered under another name, and only its own code knows the words.

1. Press **Ask the extensions what they show**. The app asks each of them for a photo, a document, an archive, a folder, the empty space in one and the desktop. That takes some
   seconds, and you can stop it.
2. What it finds appears at once, with the line you've seen under its name, and with its switch.
3. Still nothing? Drop the very file on the window in whose menu you've seen the line. The app asks the extensions of that file.

Good to know:

- **What you've measured is known already.** After the page **Speed** the search needs to ask nobody.
- **Not every line can be found.** Some draw themselves and have no text. Others show only for certain files, such as a real photo or a folder of Git: that's what the third step is for.
- **Items that are off aren't asked.** The app tells how many there are.

## For you or for all users

Most items are there for all users of the computer, but the switch turns them off **for you alone**. That needs no administrator rights, the others keep
the item, and most updates of the program don't bring it back: the app writes a mark into your part of the registry, not into the program's.

To turn an item off for everybody, use **Turn off for all users** in its details. The app shows what changes in the registry before it does that.

The items of programs, shortcuts and scripts are an exception. Those that are there for all users you can only turn off for yourself: the app doesn't
change them for others, and doesn't edit or delete them.

**A shield beside the switch** means that it applies to all users and needs administrator rights:

| Item | For you alone |
|---|---|
| An extension registered by its class alone, such as “Restore previous versions” | **Block in all menus for you**. For programs and shortcuts that's the only way |
| “Share with” and “Send to My Phone” in the modern menu | It's all users or nobody. [The menu you can arrange](features.md#arrange-the-modern-menu) has neither |
| An item of New or Open with that is there for all users | It's all users or nobody |
| Something that is off for all users already | No. Turning it on again applies to all users, you included |

## Show an item only with Shift

**Show only with Shift** in the details of a command keeps it out of the menu until you hold down Shift while you right-click. It applies to you alone, needs no
administrator rights, and **Show always** takes it back. For several commands at once press **Select**.

- **Holding Shift opens the classic menu,** so that's where you find the command then. It's gone from both menus otherwise.
- **Only commands can do that.** Extensions and the items of packaged apps decide by their own code when they show. The button isn't there for them.
- **Some commands need Shift anyway,** because their program says so for all users. That can't be taken back for you alone.
- **For your own commands** it's a box in the form, under **More options**.
- **Once its program is gone,** Windows goes on to show such a command by an odd name when you hold Shift. The page **Leftovers** lists it, and deletes it.

## File types

The page **File types** shows what files of one extension or kind have in the menus besides the items of all files. The kinds are images,
videos, archives, programs, shortcuts, apps from the Store, folders with pictures or music, and so on.

**The same item for many types.** A program may register one command for a hundred types of files. Turn it off for one of them, here or under **One file or folder**, and the app
tells you which others have it. Then you choose: for all of them, or only for this one. Either way it's one change, one entry in the history and one undo.

- **Some types can only be changed together,** since they have the item from one and the same place. The app names them.
- **All means what has the item now.** A type that a program registers later is told as [new](new-items.md). And if you choose another program for a type, that one brings its own items.
- **What opens the files stays.** If the same command is what a double-click does for a type, that type is left as it is, and the app says so.

**A double-click stays as it is.** The app never changes what one does, nor which program opens a type, and a command you add for a type never becomes
its double-click.

## New

The submenu **New** in a folder or on the desktop.

<a href="images/new-menu-light.webp"><picture><source media="(prefers-color-scheme: dark)" srcset="images/new-menu-dark.webp"><img src="images/new-menu-light.webp" width="830" alt="The page New: Keep the order is on, and the items stand above and below the line of the real submenu"></picture></a>

You can:

- turn an item off, rename it or give it another icon;
- give a new file a text, or make it a copy of a template;
- add a type of file with **Add a type of file**;
- move items up and down.

Good to know:

- **A new name shows in Explorer too,** since it's the name of the file type.
- **Your own order needs “Keep the order”.** Otherwise Windows sorts by extension each time it starts. While it's on, what new programs add isn't shown.
- **An item with a lock,** apart from “Folder”, comes from a packaged app, such as “Text Document” of Notepad. Windows has no switch for it, so the only way to be rid of it is
  to uninstall that app.

## Send to and Win+X

Both menus are folders with shortcuts in your account. Add, rename, change or turn off items, and bring back those of Windows at any time with
**Restore defaults**.

- **A program can run as administrator.** Windows then asks each time. In Send to this isn't offered for `.bat` and `.cmd` files.
- **Items you turn off stay in the folder:** hidden in Send to, and with `.off` behind the name in Win+X.
- **Show drives in “Send to”** is a switch for all users.
- **Careful with `.bat` and `.cmd` files in Send to:** a file name with `&` in it
  [may run as a command](commands.md#file-names-that-look-like-commands).

## Open with

The programs Windows offers for any file, whatever its type. Turn one off, or add your own with **Add a program**. **Offer to look in the Store** is a
switch for all users.
