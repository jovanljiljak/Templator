# Templator

Store text templates and paste them anywhere with a hotkey. A Windows tray app modeled on QuickTextPaste.

## Use it

1. Run `Templator.exe`. No install is needed. Windows SmartScreen may warn because the file isn't signed: choose **More info**, then **Run anyway**.
2. Click **+ New template**. A new tab opens: type the template name and text, tick the modifiers (Ctrl, Alt, Shift, Win), pick a key, and click **Create**. The tab closes and you're back on the list.
3. To change a template, double-click it (or select it and click **Edit**), change it, and click **Save**. **Delete** (or the Del key) removes it. The arrow buttons set the order in the pick list.
   Right-click a template to **Edit**, **Rename** (F2), **Duplicate** or **Delete** it. Duplicate opens a copy in the editor with the same hotkey, so you can add another template to that hotkey.
4. Put your cursor in any app and press the hotkey.
   - One template on that hotkey: it is pasted right away.
   - Several templates on it: a small list opens at the cursor. Click one, or press 1-9 or Enter. Esc cancels.
5. Closing the window keeps Templator running in the tray. Right-click the tray icon to pause hotkeys, turn on **Start with Windows**, open the templates folder, or exit.

Switch between the light and dark theme with the moon/sun button in the title bar or **Dark theme** in the tray menu. Your choice is remembered.

Templates are saved to `%APPDATA%\Templator\templates.json` after every change.

If a hotkey shows in red, Windows or another app already uses it. Pick another combination.

Tip: on keyboard layouts with AltGr (such as Serbian or German), Ctrl+Alt+key is the same as AltGr+key, so Ctrl+Shift or Win combinations are safer.

## How pasting works

Templator puts the text on the clipboard, presses Ctrl+V in the app you were in, then puts your previous clipboard back.
Apps run as administrator can't receive the paste unless Templator also runs as administrator.

## Build

Needs the .NET 10 SDK (builds on Windows, macOS or Linux).

```
cd src
dotnet publish -c Release -o ../dist
```

This makes one self-contained `dist/Templator.exe` for 64-bit Windows 10 and 11.
