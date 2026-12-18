# LayoutFixer: developer notes

Windows tray app. Text typed in the wrong keyboard layout (mostly Armenian Typewriter ⇄ English) gets retyped correctly when you **tap Ctrl twice**, and the keyboard layout switches too.
Owner: David Stepanian. MIT license. Repo: https://github.com/dstepanian/layout-fixer (public). Website: https://dstepanian.github.io/layout-fixer/ (GitHub Pages from `main:/docs`).

## Build

```powershell
.\build.ps1          # -> dist\LayoutFixer.exe + dist\LayoutFixer.zip
```

- No SDK. Uses the C# compiler built into Windows: `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.
- **That compiler only understands C# 5.** You can't use `$"..."`, `?.`, `nameof`, `=>` members, `out var` or tuples. Use `string.Format`/`+`, and assign `out` variables before using them in a ternary.
- References: System.Windows.Forms, System.Drawing, System.Core, Microsoft.CSharp (`dynamic` is used for the WScript.Shell shortcut).
- The build runs twice: the first exe draws its own icon (`--make-icon obj\app.ico`), then the second build embeds it with `/win32icon`.
- `obj/` and `dist/` are git-ignored.

## Code (`src\`, about 1,600 lines)

| File | What it does |
|---|---|
| `Engine.cs` | P/Invokes; `LayoutMap` (reads the installed layouts with `MapVirtualKeyEx` + `ToUnicodeEx`); `Fixer` (low-level keyboard/mouse hooks, key buffer, `Trigger`, retype, `ConvertText`, selection and clipboard fixes, `SendInput` helpers) |
| `UI.cs` | `Ui` helpers (colors, fonts, `L(en, hy)`, the logo drawn in code, `WriteIco`, header), `HintForm`, `WelcomeForm` (guide, practice box, Install), `SettingsForm`, `TrayApp` (tray menu, hint text for each `FixKind`) |
| `Settings.cs` | `Settings` (registry `HKCU\Software\LayoutFixer`, `Changed` event, `TriggerKey`); `Installer` (copies to `%LOCALAPPDATA%\Programs\LayoutFixer`, Start Menu shortcut, `HKCU\...\Run` value `LayoutFixer`, uninstall) |
| `Program.cs` | Assembly info and **version**, developer modes, single instance (mutex `LayoutFixer_SingleInstance`, events `LayoutFixer_Show` and `LayoutFixer_Quit`), handing over to the newer copy on update |

### How the fix works
- Each key is buffered as `scancode | shift<<8 | caps<<9`. On a trigger the app sends backspaces, then types the converted text as Unicode with `SendInput`, then switches the layout (`PostMessage WM_INPUTLANGCHANGEREQUEST`). This runs on an STA worker thread.
- The keys the app sends itself carry `dwExtraInfo = 0x4C46` ("LF"), and the hook ignores them.
- **Trigger:** double-tap Ctrl (default), Pause, or double-tap Shift (optional, off by default because 5× Shift opens Windows Sticky Keys). The fake LCtrl that AltGr sends (`scanCode & 0x200`) is ignored, and mouse clicks or the wheel reset the tap state.
- **Selection mode:** Ctrl+C (wait on `GetClipboardSequenceNumber`) → convert → Ctrl+V → copy again to check. If the same text is still selected, it was read-only, so the converted text stays on the clipboard (`FixKind.CopiedReadOnly`). Otherwise the user's clipboard is restored.
- **Nothing selected and nothing typed:** the clipboard text is converted in place (`FixKind.Clipboard`). VS Code's empty-selection copy (`vscode-editor-data` → `isFromEmptySelection`) counts as nothing selected.
- **Clipboard waits must use `PumpSleep`, not `Thread.Sleep`.** Once we set the clipboard we own it, and other apps' Ctrl+C blocks until we reply to window messages.
- **Script detection:** Armenian, Cyrillic and Latin letters are counted to pick the source layout. English converts to `Settings.EnglishTarget` (Armenian by default; Russian is optional).

## Developer modes (`LayoutFixer.exe <flag>`)

| Flag | Use |
|---|---|
| `--side-by-side` | Test copy that runs next to the installed one: its mutex and event names get the suffix `_Test`, and it **listens to double Shift only**, so it can't collide with an installed copy that uses Ctrl/Pause |
| `--log <file>` | With `--side-by-side`: writes the selection and clipboard steps to a file |
| `--test` | Mapping round-trip test in the console |
| `--dump`, `--map-json` | Print the installed layouts and maps |
| `--snap <welcome\|install\|settings> <png> [hy\|en]` | Screenshot a window (used for `docs\img\*.png`). **It writes `Lang` to the registry.** Afterwards run `Remove-ItemProperty HKCU:\Software\LayoutFixer -Name Lang` (the owner's own setting is normally unset) |
| `--make-icon <ico>` | Write the multi-size icon |
| `--portable`, `--installed` | Force running from the current folder or as the installed copy |

## Testing

- The owner keeps the released version **installed and running** (double Ctrl). Don't stop it without asking, and never delete `HKCU\Software\LayoutFixer` (that wipes their settings).
- End-to-end: run `dist\LayoutFixer.exe --side-by-side` plus a small WinForms harness that sets the Armenian layout and sends real scan codes with `SendInput`, then taps Shift twice. Cover these cases: typed fix, undo, select all, again, read-only TextBox, clipboard only, flip back. The harness needs its window to stay in front (about 20 seconds), so ask the owner to keep hands off. Save and restore the clipboard around it.
- Website demo: open `docs\index.html` in a browser; double Ctrl in the textarea converts the text.

## Release

1. Bump the version in `src\Program.cs` (the 3 assembly attributes plus `VersionText`), `README.txt` line 1, and `<h3>LayoutFixer x.y.z</h3>` in `docs\index.html`.
2. Run `.\build.ps1`, and regenerate the screenshots if the UI changed (see `--snap`).
3. Commit and push to `main`.
4. Run `gh release create vX.Y.Z dist\LayoutFixer.exe dist\LayoutFixer.zip --title "LayoutFixer X.Y.Z" --notes "..." --target main --latest`. Write the notes short and bilingual.
5. Check that `https://github.com/dstepanian/layout-fixer/releases/latest/download/LayoutFixer.exe` serves the new size. It can lag a few seconds.
6. Optionally update the claude.ai copy of the website: artifact slug `2f0f64eb-8db1-45fe-ad00-ab1e6c305202`, using `publish_files` from `docs\index.html`.

Users update by downloading and opening the new exe → Install. It quits the old copy, replaces it and keeps the settings.

## Rules from the owner

- **Never mention Claude** in commits, PRs or release notes (no Co-Authored-By trailer, no "Generated with").
- **Keep it simple, few words.** This applies to the UI, website, README and posts. Always bilingual: Armenian first, then English.
- **`marketing/` stays local**: it's git-ignored and was purged from history. It holds the LinkedIn post, the cover and demo media, and `Render.cs`, which draws them. To rebuild the renderer, compile `marketing\Render.cs` together with `src\*.cs` using `/main:RenderMain` plus the WPF refs. To turn frames into an MP4, use Windows' own `Windows.Media.Editing` from Windows PowerShell 5.1.
- **Look:** an apricot keycap logo (orange tile, cream key, dark "Ա" plus orange "A"; grey when paused). The brand color is `#C2410C`, with dark `#9A3412` / `#7C2D12` and peach `#FED7AA` / `#FFEDD5`.
- The app has **no code signature**, so SmartScreen shows "Unknown publisher". The free fixes are the Microsoft Store (individual account) or SignPath Foundation; nothing has been decided yet.

## Ideas not done yet

- Microsoft Store package (MSIX) to get rid of the SmartScreen warning
- winget package
- More layouts (Russian ⇄ Armenian, Georgian…)
