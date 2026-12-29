# New items

[← README](../README.md) · How the app finds what other programs add to your menus, tells you about it, and turns it off if you like.

## What you see

Each time the app starts, it compares the menus with what you saw last. If other programs have added something, it tells you once, such as “7-Zip added
2 items since Monday”, and lists it under **New items** until you've looked at it.

<a href="images/new-items-light.webp"><picture><source media="(prefers-color-scheme: dark)" srcset="images/new-items-dark.webp"><img src="images/new-items-light.webp" width="830" alt="The page New items: six items of Git, and one of Notepad++ that is on again, with a button to turn it off again"></picture></a>

- Press **Measure how long the menu waits** to see what the new items cost you.
- The very first start has nothing to compare with, so it tells nothing.
- To turn this off, clear **Settings › New items › Look each time the app starts**.
- All of it stays on this computer.

## What counts as new

| | New? |
|---|---|
| An item that wasn't there before | Yes |
| An item that was off and that another program has turned on | Yes. **Turn off again** undoes that |
| An extension that Explorer can't load | Not until it can |
| The same item with another command, file or version after an update | No |
| An item its program took away for less than a week | No |
| An item registered under another key of the same menu, by the same name | No |
| What you do in the app, undo or restore from a copy | No |
| What opens a file type with a double-click | No, it can't be turned off |

- **Turn off again** turns off everything in the list that you had turned off in this app before, as one change. What was off for all users goes off for
  all of them, which takes administrator rights, and the rest for you.
- **A shortcut in Send to or Win+X** may be from a program or from you, so the app doesn't say who put it there.

## Tell me at once

Tick **Tell me at once, with an icon in the notification area** under Settings.

- The icon starts when you sign in, for you only and without administrator rights.
- It waits until Windows says that something in the menus has changed. At rest it takes no processor time and some 6 MB of memory.
- The notification comes a few seconds after the last change, so one installation is one notification.
- **Turn off** is on the notification if everything new is from one app and can be turned off for you alone. **Show** opens the list in the window.

A click on the icon opens the window. Its menu also has:

- **Pause:** you're told afterwards what came in the meantime.
- **Quit:** the icon is back when you sign in the next time.

## Turn items off automatically

With the icon on, there are two more boxes under Settings. Both work **only for you**.

| | Turn new items off until I allow them | Turn off again what I had turned off |
|---|---|---|
| **When** | Something new is added | A program registers an item again that you had turned off, with an update or when it starts |
| **What you see** | A notification asks whether to leave it on | A notification tells you |
| **Applies to** | Commands and extensions, there for you or for all users, and items of New that are there for you alone | The same, also what you had turned off for all users |

Neither touches:

- whatever takes administrator rights;
- items of packaged apps, which Windows shows until Explorer is started again;
- shortcuts in Send to and Win+X, and programs under Open with.

> [!NOTE]
> “Turn new items off until I allow them” can't tell a program from you: what you add with another editor is turned off as well.

Most updates turn nothing on anyway: that an item is off for you is written in your account, not where the program writes.

## Why an item is left on

Even with **Turn off again what I had turned off**, some items stay on. The notification says why:

- **It came back for the third time within a day.** The app and the other program would go on forever.
- **Only the mark that turns it off was taken away,** as other menu editors do. That may have been you.
- **It's registered under another key,** in another place or beside another item of the same name. It may not be the one you had turned off.

If you turn an item on in the settings of its own program, the app can't tell that from an update. Press **Leave it on** in the notification then.
