# Changes

What is new for the people who use the app. The newest version comes first.

## 1.2.0

- Notices when an older setting for the classic menu has stopped working, since Windows has a newer modern menu now, and repairs it or takes it away. A page of the
  documentation tells more: [The classic menu](https://github.com/Qyperion/WinContextMenuEditor/blob/main/docs/classic-menu.md).
- Takes commands from a file also where the modern menu cannot have them: you choose the menus, and without developer mode it is the classic one. One command is one line.
- Lists only the items that are turned off, if you want that, on every page, in the search and by app, and says of each when it was turned off in this app.
- Finds an item by the words you have seen in the menu, though it is registered by another name: the extensions are asked what they show, once you want that, also for a file of
  yours.
- Turns a command off for all types of files that have it, from the page of any one of them, as one change.
- Opens Windows Terminal in a folder with a profile you choose, such as Git Bash or Ubuntu, by a command for each or by a submenu.
- Shows your commands for the modern menu in the file manager Files as well, where they were missing but for drives. The settings say when the part for the menu is still that of an
  older version.
- Undoes a change of the history with all newer ones at once, and makes them again. When you uninstall the app, it can first bring back what you turned off or deleted.
- Tells you when an update brings back an item of a packaged app that you have turned off, also when that was before the app had looked at the menus again.
- Opens the terminal each time from a submenu of the classic menu, where it sometimes did not come. That goes for commands that are added from now on.

## 1.1.0

- Shows a command of the classic menu only while you hold down Shift, if you want that: for you alone, without administrator rights, and for several at once.
- Tries a command from its form before it is saved, with a file or folder that is made for it or with one of yours, and tells whether it started and how it ended.
- Adds nine ready-made commands: shrink a picture or convert it to JPG or PNG, move what is selected to a new folder, paste as link, unblock a file, and switch between light and dark.
- Measures all menus at once on the new page Speed, names what takes the longest, and turns off what you pick. What is new in the menus can be measured on its page too.
- Saves several of your commands to one file, and leads to sets of commands for Git, 7-Zip, Visual Studio Code and other programs that anybody can take and add to.
- Comes in an edition for Windows on ARM as well: take the files with `arm64` in their names there.
- Turns off entries of submenus and “Share with” on Windows on ARM as well, where the switch did nothing before.
- Tells of an extension that Explorer cannot load, since it is made for 32-bit programs or for another kind of processor, and does not take it for news.
- Shows what a command for the files of one type gets for `%Extension%`: the preview left that empty.

## 1.0.0

The first release.

- Shows every item of the modern and the classic context menu of Windows 11 by what you right-click or by app, and tells why one is off.
- Calls known items what they are called in the menu, though they are registered as “EPP” or “FileSyncEx”, and finds “7-Zip” also when you type
  “7zip”.
- Turns items on and off for you alone, also those of all users and of programs, without administrator rights, or for all users if you ask for
  that; blocks and deletes them. An item another program turned off is turned on like any other.
- Turns single entries of 7-Zip, WinRAR, Bandizip and the NVIDIA Control Panel on and off, and their submenu, in the settings of these apps.
- Turns the commands of Windows itself on and off where Windows has the menu that you can arrange in its settings, such as “Send to” and
  “Print”, puts the commands of apps and your own into the main menu or under “App extensions”, and has the other switches of that menu,
  such as “Show more options”.
- Changes many items at once: those you pick, or all of an app, with its items of single file types if you ask for them.
- Suggests known items that many people turn off, such as “Ask Copilot” or “Give access to”, with what you would do without each, and turns
  those you pick off with one press.
- Finds what removed apps have left behind in the menus, and deletes it.
- Tells what is in the menu of one file, folder or drive that you drop on the window.
- Shows what an extension or an app adds to the menu, and measures which of them makes a right-click slow.
- Adds your own commands and submenus to both menus, with conditions, icons and an order, and has ready-made ones. A command gets paths,
  names or extensions of files, starts for each of several files or for all of them, or opens an app, a link or a folder. In the modern menu
  they need Windows in developer mode, unless the release is signed.
- Keeps the Command Prompt and `.bat` files that your commands start from running a part of the name of a file or a folder as a command, also
  as administrator, and says so where a line of yours leaves that open.
- Brings commands and submenus of other apps from the classic menu into the modern one, as copies you can change.
- Edits the menus of single file types, of dragging with the right button, New, Send to, Open with and Win+X. What you add to Send to and
  Win+X can run as administrator. What apps from packages add to New is listed too, though Windows has no switch for it.
- Tells who signed the program or library of an item, without asking anything of the network.
- Saves a list, or all menus, as a table for Excel or as a web page.
- Opens its window where you closed it, brings it to the front when you start the app again, and shows what has changed in the menus meanwhile
  when you come back to it.
- Tells what other programs have added to the menus, or turned on again, since you looked last, and lists it until you have looked at it. An
  item that only got another command or version with an update is not new, and neither is what you do in the app yourself.
- Tells it at once, if you want that: an icon in the notification area waits until something changes in the menus. The notification has a
  button to turn it off for you. The icon starts when you sign in, and can turn new items off until you allow them.
- Turns off again, with one button or by itself if you want that, what you had turned off and an update has turned on. The button does it for all
  users where you had done so.
- Keeps a history in which changes can be undone, also after a restart.
- Copies all menus to one file, tells what is different since, and restores what you pick.
- Asks for administrator rights only for what applies to all users.
- Speaks English, Chinese (Simplified), French, German, Italian, Japanese, Polish, Portuguese (Brazil), Russian, Spanish, Turkish and Ukrainian: the language of
  Windows, or the one you choose under Settings.
- Says when there is a newer version, if you ask for it.
- Comes as an installer for all users and as an archive that runs from any folder.

Tried on Windows 11 24H2 and 26H2, and not on Windows on ARM.
