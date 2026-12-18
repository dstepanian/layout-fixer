<p align="center"><img src="docs/img/icon.png" width="96" alt=""></p>

<h1 align="center">LayoutFixer</h1>

<p align="center">
<b>Typed in the wrong keyboard language? Tap Ctrl twice.</b><br>
<b>Սխալ լեզվով տպեցի՞ք։ Սեղմեք Ctrl երկու անգամ։</b>
</p>

<p align="center">
<a href="https://github.com/dstepanian/layout-fixer/releases/latest/download/LayoutFixer.exe"><b>⬇ Download LayoutFixer.exe</b></a> ·
<a href="https://dstepanian.github.io/layout-fixer/">Website and live demo</a> ·
Windows 10 / 11 · free · MIT license
</p>

---

LayoutFixer is a tiny Windows tray app (about 70 KB) for people who switch between **Armenian** and **English** keyboards (and Russian).
You start typing, look up, and see `նբհհը փըսհգ` instead of `hello world`. Instead of deleting and retyping, just **tap Ctrl twice**:
the text is retyped in the right language and the keyboard switches for you.

| Armenian | English |
|---|---|
| <img src="docs/img/welcome-hy.png" alt="Welcome window in Armenian"> | <img src="docs/img/welcome-en.png" alt="Welcome window in English"> |

## Features

- **Double-tap Ctrl** (or press **Pause**) to fix what you just typed. Tap again to undo.
- **Select any text** and double-tap Ctrl to fix that text instead. If it can't be edited (a web page, a received message), the fixed text is put on the clipboard to paste.
- **Copied text**: copy it, double-tap Ctrl with nothing selected, then paste the fixed text. Also in the tray menu: *Fix copied text*.
- Prefer double **Shift**? Turn it on in Settings. It's off by default because pressing Shift 5 times opens Windows' Sticky Keys prompt.
- Works in **every app**: browsers, Word, Outlook, Telegram, Viber, accounting software and more.
- Uses the **layouts installed on the PC** (Armenian Typewriter, Phonetic, Eastern/Western, Russian), so every key matches exactly.
- A small **✓ ՀԱՅ → ENG** hint shows what was changed.
- **Armenian and English interface**, with a welcome guide and practice box on first start.
- **Private**: no internet access, nothing written to disk except its settings. Only your last few typed words are kept in memory so they can be fixed.
- **No admin rights**. Installs per user; uninstall from the tray icon → Settings.

## Install

1. [Download **LayoutFixer.exe**](https://github.com/dstepanian/layout-fixer/releases/latest/download/LayoutFixer.exe). If the browser asks, choose **Keep**.
2. Open the downloaded file.
3. If Windows shows *"Windows protected your PC"*, click **More info → Run anyway** (the app isn't signed with a paid certificate yet).
4. Click **Install / Տեղադրել**. The icon appears near the clock (it may be under the **^** arrow).

No zip to extract: the exe installs itself. (A [zip with README](https://github.com/dstepanian/layout-fixer/releases/latest/download/LayoutFixer.zip) is also available.)

To update, download and open the new version: it replaces the running copy and keeps your settings.

## Տեղադրում (հայերեն)

1. [Ներբեռնեք **LayoutFixer.exe**-ը](https://github.com/dstepanian/layout-fixer/releases/latest/download/LayoutFixer.exe)։ Եթե զննարկիչը հարցնի, ընտրեք **Keep**։
2. Բացեք ներբեռնված ֆայլը։
3. Եթե Windows-ը ցույց տա *«Windows protected your PC»*, սեղմեք **More info → Run anyway**։
4. Սեղմեք **Տեղադրել**։ Պատկերակը կհայտնվի ժամացույցի մոտ։

Օգտագործում՝ սխալ լեզվով տպելուց հետո արագ երկու անգամ սեղմեք **Ctrl**։ Կրկին երկու անգամ՝ հետ վերադարձնելու համար։ Պատճենված տեքստի համար՝ պատճենեք, առանց որևէ բան նշելու երկու անգամ սեղմեք **Ctrl** և տեղադրեք։

## Known limits

- Windows doesn't let normal programs type into windows opened **as administrator**, so it can't fix text there.
- Text you typed and then edited with the mouse or arrow keys is no longer tracked; select it and double-tap Ctrl instead.

## Build from source

No SDK needed: it uses the C# compiler that ships with Windows (.NET Framework 4.x).

```powershell
.\build.ps1
```

This produces `dist\LayoutFixer.exe` and `dist\LayoutFixer.zip`. The code is in `src\`:

| File | What it does |
|---|---|
| `Engine.cs` | Keyboard hook, reading the installed layouts, retyping and converting |
| `UI.cs` | Tray icon, welcome/practice window, settings, hint bubble, app icon |
| `Settings.cs` | Settings in `HKCU\Software\LayoutFixer`, install and uninstall |
| `Program.cs` | Startup, single instance, update handover |

To publish a new version: bump the version in `src\Program.cs`, run `.\build.ps1`, then

```powershell
gh release create v1.x.x dist\LayoutFixer.zip dist\LayoutFixer.exe --title "LayoutFixer 1.x.x"
```

## License

[MIT](LICENSE): free to use, share and modify.
