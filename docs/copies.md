# Copies

[← README](../README.md) · How to keep all your menus in one file, compare it with what is there now, and bring back what you pick, here or on another
computer.

## Make a copy

1. Open **Copies** and press **Make a copy…**.
2. Choose where to save the `.wcmecopy` file.

The app makes one only when you ask for it.

## Compare and restore

1. Press **Open a copy…** on the same page.
2. See what is different now:

   | Group | What restoring does |
   |---|---|
   | Turned off since | Turns them on again |
   | Turned on since | Turns them off again |
   | Changed since | Brings back what they were |
   | Gone since | Puts them back |
   | Their app is not on this computer | Puts them back, but they do nothing without the app. They aren't picked for you |
   | New since | Nothing, unless you pick them to be turned off. Nothing is deleted |

3. Pick what you want and press **Restore…**. An item that many file types or both menus have is one line. The arrow at its end lists each
   of them, so you can pick only some.
4. The app shows the changes, up to 200 of them, and every command that comes with them. Look through these, then confirm.

<a href="images/copies-light.webp"><picture><source media="(prefers-color-scheme: dark)" srcset="images/copies-dark.webp"><img src="images/copies-light.webp" width="830" alt="A copy compared with the menus of now: two items turned off since, a command of both menus that is gone, and a new one"></picture></a>

All of it is one entry in the history, so you can undo it as a whole.

## What is in a copy

**In it:**

- every item of all menus, on or off, and what is blocked;
- your own commands for both menus;
- New with its order, Send to, Win+X and Open with;
- the entries of 7-Zip, WinRAR, Bandizip and the NVIDIA Control Panel;
- the settings of the menus, such as which one opens first;
- the name of the computer, its version of Windows and of the app.

**Not in it:** the programs themselves, what opens your files, and the icons of Store apps: on another computer a command that starts one has no icon until you edit it and choose the app again.

Good to know:

- **It's a text file,** so you can read it.
- **Items that programs, shortcuts and scripts have for all users:** the copy says only whether you turned them off.
- **Your user folder** is written as `<USERPROFILE>`, so its paths fit another user.

> [!IMPORTANT]
> Your name can still be in it, for example in a script you keep in Send to, or in a shortcut to another computer. Look through a copy before
> you give it away.

To pass on a single command, use **Save to a file…** in its details instead, or pick several under **My commands**. That file has no computer name in it. Whoever opens
it chooses at **Add them to** which menus the commands go to.

## A copy from somebody else

If you didn't make the copy on this computer, the app says so and picks nothing for you.

- It writes only to the keys and files of the menus, never to what a double-click does.
- It refuses a file that is damaged or that would write anywhere else.
- It contacts no other computer before you restore, even if the copy names a file on one. Just asking for that file would sign you in there.

> [!CAUTION]
> Look at what an item starts before you restore it. It runs when you click it.

## What may not come back

- **The order of New:** only once you've opened New in Explorer for the first time.
- **A submenu that a program keeps in a key of its own:** only with the program.
- **Switches that only Windows may change:** they stay as they are.
