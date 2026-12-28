# Security policy

[← README](README.md) · How to report a security problem in WinContextMenuEditor, and what counts as one.

## Reporting a vulnerability

Please report it privately and don't open a public issue:

1. Open the **Security** tab of the repository and choose **Report a vulnerability**.
2. Say what an attacker can do, how to reproduce it, and which version of Windows and of the app you used. The app shows its own under Settings.
3. Don't attach a copy or a saved list of your menus: it names your programs and maybe you. Use made-up commands instead.

Only the latest release is supported. A fix comes with the next one.

## What counts

The app changes the right-click menus of the user and, through a helper with administrator rights, those of all users. Worth a report:

- anything that makes the helper (`WinContextMenuEditor.Elevation.exe`) write outside the registry keys of the menus, change what opens a file or runs a
  program, or answer anybody on its pipe but the window beside it;
- a way to administrator rights through the installer, the uninstaller or an installed app;
- the package for the modern menu starting anything other than the command the user chose;
- a copy of the menus (`.wcmecopy`) from somebody else that writes anything but menus, hides what it will start, or reaches another computer before it is
  restored;
- a file or folder name that gets run as a command, by a ready-made command or by one that the form didn't warn about;
- code of another program's extension that runs in the window or in the helper instead of in `WinContextMenuEditor.Look.exe`;
- the app sending anything but its question for the newest release.

Not a vulnerability:

- a program you run yourself can do what you can: change your menus, your commands and what the app keeps in your account;
- in a folder that other programs can write to, such as an unpacked archive, any of them can take the place of the helper. The app says so before Windows
  asks;
- a command the form warned about, a name that is put inside a script or that a script is given, and the names that Windows itself hands to a file in
  Send to ([which ones are safe](docs/commands.md#file-names-that-look-like-commands));
- what a command from somebody else's copy does after you restored it: the app shows beforehand what it starts;
- what the extensions of other programs do in Explorer;
- the warning of Windows about files without a signature. `SHA256SUMS.txt` of each release has their checksums.

[Privacy and security](docs/privacy-and-security.md) describes how these parts work.
