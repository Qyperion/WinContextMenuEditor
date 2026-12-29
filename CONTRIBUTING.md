# Contributing

[← README](README.md) · How to build, test and translate WinContextMenuEditor, and how a release is made.

Issues and pull requests are welcome. In an issue, name the version of Windows and of the app, which is under Settings. A saved list, a copy of the
menus or a screenshot may show your user name and what is installed: look through it first. Security problems go [another way](SECURITY.md).

## What you need

- Windows 11
- The .NET 11 SDK (`global.json` names the version)
- The Visual Studio C++ build tools. A publish and the integration tests compile ahead of time. The app alone builds without them. To make the edition for ARM64 on
  another computer, you also need their component “MSVC C++ ARM64/ARM64EC build tools”.
- Git Bash for `scripts/*.sh`, and Windows PowerShell for `scripts/*.ps1`

## Build, run and test

| Command | What it does |
|---|---|
| `dotnet run --project src/Desktop` | Starts the app from source, without the library for the modern menu, which only a publish makes |
| `scripts/build.sh [project]` | Builds the solution, or one project, and prints only errors and warnings |
| `scripts/test.sh [Class …]` | Unit and integration tests, or only the named classes |
| `scripts/smoke.ps1` | Publishes the app, starts it and checks its pages, the icon, the helper and the library for the modern menu. Then it opens the window once in every language |
| `scripts/release.ps1` | Makes the files of a release in `artifacts/release`, for x64 and ARM64, or only for one with `-Architecture x64` |

- **The tests are safe to run.** The integration tests write only to a temporary key of their own under `HKCU\Software`. Only `ThrowawayMachineTests` change the real
  menus and the package. They're skipped unless `WINCONTEXTMENUEDITOR_THROWAWAY` is set, as in the CI, on a computer that is thrown away.
- **`smoke.ps1` opens the window on your screen,** once for each language. It changes and registers nothing. Run it after a change to `Desktop.csproj`, to
  resources or to anything found by reflection: Native AOT breaks only in a publish.
- **The menus are the real ones** when you run the app from source. What you switch there is switched.

### Keep your own settings out of it

Set `WINCONTEXTMENUEDITOR_DATA` to a folder, and the app keeps its settings, history and what it has seen there instead of in your profile:

```powershell
$env:WINCONTEXTMENUEDITOR_DATA = 'C:\temp\menus'
dotnet run --project src/Desktop
```

A file `settings.json` in it with `{ "Language": "en-US" }` starts the app in English, whatever language Windows has.

Everything is built for the processor of your computer. For the other one add `-p:AppRuntime=win-arm64` or `-p:AppRuntime=win-x64` to `dotnet publish`, not `-r`: that doesn't
reach the helper and the library.

## Before a commit

- Work in `develop`, and open pull requests against it. `main` is what was released last.
- Run `dotnet format WinContextMenuEditor.slnx`. The CI fails on what it would change.
- Nullable warnings fail the build.
- Texts are never written in the code: they're in `src/Desktop/Strings`, in every language. `UiTextGuardTests` fails on one that isn't.
- A commit message is one short line in English.

## Offer commands

Commands that others could use too go into the folder [commands](commands/README.md#add-yours), as files the app itself has written.

## Translate

### Correct a word

Most translations haven't been read by anybody who speaks the language every day. If a word is wrong, or Windows has another one for it, open an issue or
a pull request. The texts of a language are in one file, `src/Desktop/Strings/<language>/Resources.resw`.

### Add a language

1. **Copy** `src/Desktop/Strings/en-US` to a folder named after your language, such as `cs-CZ`.
2. **Translate the values** in `Resources.resw`. `Language` is the name of the folder. Leave the comments as they are: they say what fills a text and
   where it stands.
3. **Add the rule for counting** to `src/Desktop/Plural.cs` ([see below](#texts-with-a-number)).
4. **Tell the tests** about your language: its numbers in `PluralTests`, the words that are counted, in all their forms, in `UiTextGuardTests`, and its
   quotation marks in `UiTextScan`. If names in a list aren't parted by a comma, change `UiText.Listed` too.
5. **Run** `scripts/test.sh UiTextGuardTests PluralTests`. It names whatever is missing or doesn't fit. Then `scripts/smoke.ps1` starts the app in every
   language.
6. **The installer:** name the language under `[Languages]` in `installer/setup.iss` if Inno Setup knows it, and translate the texts under
   `[CustomMessages]` and `[Messages]`.

The app offers the new language under Settings by itself.

### Texts with a number

A text with a count is there once for each form that words take after a number, all in one value and parted by `|`:

| Language | Forms | Example |
|---|---|---|
| Japanese | 1 | No `\|` at all |
| English | 2 | `Delete {0} item?\|Delete {0} items?` |
| Ukrainian | 3 | For 1 and 21, for 2 to 4, for 5 to 20 |

### Placeholders

- Every placeholder of the English text, such as `{0}`, has to be in yours, in each of its forms. The order doesn't matter.
- What fills it comes as it is, in no other case or gender. Where that doesn't fit into a sentence, put it behind a colon.
- `SettingsTitle.Text` has to be the word Windows itself uses, such as “Nastavení”. The entry at the bottom of the menu on the left comes from Windows,
  and the smoke check compares the two.

## Release

1. Set `VersionPrefix` in `Directory.Build.props`, and write in `CHANGELOG.md` what is new under that version.
2. Bring `develop` into `main` and push it. Once its checks have passed, push the tag `v` with the version, such as `v1.0.0`. The CI checks it again, makes the
   files, tries those for ARM64 on such a computer and puts all of them into a draft of a release.
3. Try the files of the draft and publish it. Only then does the app find it.
4. Send the manifests to [winget-pkgs](https://github.com/microsoft/winget-pkgs). They're in the artifact `release` of the run, in the folder `winget`.
   Once they are accepted, winget finds the app too.

`scripts/release.ps1` makes the same files on your computer: the archives, the installers, `SHA256SUMS.txt`, the manifests and the notes. It installs and
sends nothing. It fails if [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) doesn't name everything that gets into a release.

### Sign it

| | What to give |
|---|---|
| In the CI | The secrets `SIGNING_CERTIFICATE`, a `.pfx` file with an RSA key as base64, and `SIGNING_PASSWORD` |
| On your computer | `scripts\release.ps1 -Certificate C:\my.pfx`, with the password in the environment variable `SIGNING_PASSWORD` |

Sign every release with the same subject. To Windows, the package of another one is another package.
