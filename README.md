# AutoSwitch · מחליף שפה אוטומטי

AutoSwitch is a free, open-source desktop utility for **macOS** and **Windows**. It watches typing in the background and automatically fixes text that was typed on the wrong keyboard layout between **Hebrew (SI-1452)** and **English (US QWERTY)**.

If you meant to type `שלום` while the keyboard was still on English, you get `akuo`. If you meant `hello` while Hebrew was active, you get `יקךךם`. AutoSwitch detects that mismatch, replaces the gibberish with the intended word, and switches the system input language so you can keep typing.

**עברית:** [README.he.md](README.he.md)

## Download

Latest release: [v0.1.5](https://github.com/shaymark/heb-eng-autoswitch/releases/tag/v0.1.5)

| Platform | File |
| --- | --- |
| macOS | [AutoSwitch-macOS.dmg](https://github.com/shaymark/heb-eng-autoswitch/releases/download/v0.1.5/AutoSwitch-macOS.dmg) or [AutoSwitch-macOS.app.zip](https://github.com/shaymark/heb-eng-autoswitch/releases/download/v0.1.5/AutoSwitch-macOS.app.zip) |
| Windows | [AutoSwitch-Windows.zip](https://github.com/shaymark/heb-eng-autoswitch/releases/download/v0.1.5/AutoSwitch-Windows.zip) |

These builds are **unsigned**. That is expected for this first open-source release.

## What it does

- Runs in the background: menu-bar app on macOS, system-tray app on Windows.
- Watches typing globally.
- After a few characters of a word (about 3–5, or at a word boundary), checks whether the token is gibberish in the current layout but a real word in the other layout.
- Deletes the wrong characters, retypes the converted text, and switches the OS input language.
- Mid-sentence switching works both ways: Hebrew → English → Hebrew.
- Manual fallback hotkey converts the last word or selection.
- Press **Backspace immediately after** an automatic or manual conversion to undo it.
- Settings: enable/disable, sensitivity, hotkey, excluded apps, launch at login.
- UI in Hebrew (default) and English, with RTL support.

Detection uses local Hebrew and English frequency dictionaries plus character n-gram scoring. It ignores passwords and secure fields when the OS exposes them, and it skips URLs, email addresses, numbers, code-like tokens, and short ambiguous words. Terminals, IDEs, and password managers are excluded by default and can be edited in Settings.

## Privacy

**Everything stays on your computer.**

- No network access
- No telemetry
- No logging of keystrokes unless you turn on the optional Windows debug log
- Dictionaries and detection run locally

The apps do not send typed text anywhere.

### Windows debug log

The log is off by default. To capture a replacement that still comes out wrong:

1. Open Settings from the tray menu.
2. Check **Local debug log (debug.log)** and save.
3. Reproduce the problem.
4. Open `%LOCALAPPDATA%\AutoSwitch\debug.log` (for example `C:\Users\<you>\AppData\Local\AutoSwitch\debug.log`).

Each replacement line records the buffered keys, the direction, the planned output, the `SendInput` sequence, and the `SendInput` return value. The file stays on the computer. Turn the checkbox off when you are done.

## Install on macOS

1. Download `AutoSwitch-macOS.dmg` and open it.
2. Drag `AutoSwitch.app` to Applications, or run it from the disk image.
3. The build is unsigned. In Finder, **right-click the app → Open**, then confirm. If macOS still blocks it: **System Settings → Privacy & Security → Open Anyway**.
4. Grant permissions when asked:
   - **Accessibility**
   - **Input Monitoring**
5. AutoSwitch appears in the menu bar. Hebrew and English input sources must both be enabled in **System Settings → Keyboard → Input Sources**. Prefer **Hebrew – PC** if you want the SI-1452 punctuation map.

## Install on Windows

1. Download `AutoSwitch-Windows.zip` and extract it.
2. Run `AutoSwitch.exe`.
3. If SmartScreen appears: **More info → Run anyway**.
4. AutoSwitch appears in the system tray. Hebrew and English (United States) keyboard layouts must both be installed.

## How to use

1. Leave AutoSwitch running.
2. Type normally. You do not need to switch the language yourself.
3. If a conversion was wrong, press **Backspace** immediately to undo.
4. To convert manually:
   - macOS default: **⌘⇧L**
   - Windows default: **Ctrl+Shift+L**
5. Open Settings from the menu-bar / tray menu to change sensitivity, the hotkey, excluded apps, language, or launch at login.

Default excluded apps include terminals, common IDEs, and password managers.

## Build from source

Shared detection lives in `core/` (Rust) and is covered by unit tests.

### Core tests

```bash
cargo test --manifest-path core/Cargo.toml --release
```

### macOS

Requires Xcode command-line tools and Rust.

```bash
bash macos/build.sh
```

Outputs: `dist/macos/AutoSwitch-macOS.dmg` and `dist/macos/AutoSwitch-macOS.app.zip`.

### Windows

Requires Rust, the MSVC toolchain, and .NET 8.

```powershell
./windows/build.ps1
```

Output: `dist/windows/AutoSwitch-Windows.zip`.

## Project layout

```
core/       Layout mapping, dictionaries, detection, typing session, C ABI
macos/      Swift menu-bar app (CGEventTap, Accessibility, TIS input sources)
windows/    C# tray app (low-level keyboard hook, SendInput, layout switching)
```

## License

Code is MIT licensed. See [LICENSE](LICENSE). Dictionary data licenses are listed in [NOTICE](NOTICE).
