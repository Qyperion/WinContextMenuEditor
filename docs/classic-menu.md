# The classic right-click menu of Windows 11

[← README](../README.md) · How to have a right-click open the full menu again, why the old registry tweak stopped working, and how to go back.

**On this page:** [The tweak stopped working](#the-registry-tweak-stopped-working) · [With the app](#with-the-app) · [By hand](#by-hand) ·
[Back to the modern menu](#back-to-the-modern-menu) · [It still opens the modern one](#it-still-opens-the-modern-one)

## The registry tweak stopped working

For years one key in the registry was enough to have the classic menu open first:

```
HKEY_CURRENT_USER\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32
```

Since autumn 2026 Windows 11 has a newer modern menu, the one you can arrange under **Settings › Personalization › Context menu**. It's another class with a number of its
own, so the old key does nothing for it. It needs a second one:

```
HKEY_CURRENT_USER\Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}\InprocServer32
```

- **It didn't happen on all computers at once.** Windows switches the newer menu on for one computer after another. Many people saw it after the update KB5132061 of November 2026.
- **Set both keys.** Then the classic menu opens first with either of the modern menus.
- **You need no administrator rights.** The keys apply to you alone.

## With the app

1. Open **Settings** in WinContextMenuEditor.
2. Choose **Classic menu** at **Menu that opens first**.
3. Press **Restart Explorer** in the message that follows.

The app sets both keys. If it finds only the old one, it tells you when it starts, and **Settings** has two buttons for it: **Open the classic menu first** and **Keep the modern
menu**. The second one takes the old key away, since it does nothing any more.

You can undo it on the page **History**.

## By hand

Open the Command Prompt, not as administrator, and run these three lines. The last one closes the windows of Explorer and starts it again.

```bat
reg add "HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32" /ve /f
reg add "HKCU\Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}\InprocServer32" /ve /f
taskkill /f /im explorer.exe & start explorer.exe
```

## Back to the modern menu

Choose **Modern menu** in the app, or run:

```bat
reg delete "HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}" /f
reg delete "HKCU\Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}" /f
```

You see it with the next right-click. If not, restart Explorer. When one of the keys isn't there, Windows says so, and that's fine.

## It still opens the modern one

- **Restart Explorer.** Closing its windows isn't enough. Signing out and in again does the same.
- **Look at both keys.** The value **(Default)** of `InprocServer32` has to be there and empty. “(value not set)” means that it isn't there: `/ve` in the lines above sets it.
- **Do it as yourself.** In a Command Prompt that somebody else's administrator account has opened, the keys go to that account.
- **StartAllBack** decides by itself which menu opens. Look for “Classic context menus” in its settings.
- **Only now and then?** Hold down Shift while you right-click. That opens the classic menu whatever is set.

> [!NOTE]
> Tried on Windows 11 26H2 (build 26300). That the newer menu came to 24H2 and 25H2 as well is what people there report.
