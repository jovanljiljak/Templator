using System.Media;
using System.Runtime.InteropServices;

namespace Templator;

/// <summary>
/// Pastes text into another app: puts it on the clipboard, presses Ctrl+V there,
/// then puts back whatever was on the clipboard before.
/// </summary>
internal static class Paster
{
    public static async Task PasteAsync(IntPtr target, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            // The user is usually still holding the hotkey's modifiers. Ctrl+V with Alt or
            // Shift held would be a different shortcut, so wait for them to be released.
            var waited = 0;
            while (Native.AnyModifierDown() && waited < 3000)
            {
                await Task.Delay(15);
                waited += 15;
            }

            var backup = ClipboardBackup.Capture();
            if (!await TrySetClipboardText(text))
            {
                SystemSounds.Beep.Play();
                return;
            }

            if (target != IntPtr.Zero && Native.GetForegroundWindow() != target)
            {
                Native.SetForegroundWindow(target);
                await Task.Delay(80);
            }
            Native.SendCtrlV();

            // Give the app time to read the clipboard before restoring it.
            await Task.Delay(600);
            if (ClipboardHolds(text)) backup.Restore();
        }
        catch (Exception)
        {
            SystemSounds.Beep.Play();
        }
    }

    static async Task<bool> TrySetClipboardText(string text)
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                Clipboard.SetText(text, TextDataFormat.UnicodeText);
                return true;
            }
            catch (ExternalException)
            {
                await Task.Delay(30); // another app has the clipboard open
            }
        }
        return false;
    }

    static bool ClipboardHolds(string text)
    {
        try { return Clipboard.ContainsText() && Clipboard.GetText() == text; }
        catch (ExternalException) { return false; }
    }

    /// <summary>A copy of every clipboard format that could be read.</summary>
    sealed class ClipboardBackup
    {
        readonly DataObject? _data;
        ClipboardBackup(DataObject? data) => _data = data;

        public static ClipboardBackup Capture()
        {
            try
            {
                var source = Clipboard.GetDataObject();
                if (source == null) return new(null);
                var copy = new DataObject();
                var any = false;
                foreach (var format in source.GetFormats(false))
                {
                    try
                    {
                        var value = source.GetData(format, false);
                        if (value == null) continue;
                        copy.SetData(format, false, value);
                        any = true;
                    }
                    catch
                    {
                        // Some formats can't be copied out; skip them.
                    }
                }
                return new(any ? copy : null);
            }
            catch
            {
                return new(null);
            }
        }

        public void Restore()
        {
            try
            {
                if (_data == null) Clipboard.Clear();
                else Clipboard.SetDataObject(_data, copy: true, retryTimes: 5, retryDelay: 50);
            }
            catch
            {
                // Leaving the template on the clipboard is an acceptable fallback.
            }
        }
    }
}
