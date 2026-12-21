using System.Text.Json;
using System.Text.Json.Serialization;

namespace Templator;

/// <summary>Modifier keys. Values match the Win32 RegisterHotKey flags.</summary>
[Flags]
public enum Mod { None = 0, Alt = 1, Ctrl = 2, Shift = 4, Win = 8 }

public readonly record struct HotkeyCombo(Mod Modifiers, Keys Key)
{
    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(Mod.Ctrl)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(Mod.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(Mod.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(Mod.Win)) parts.Add("Win");
        parts.Add(KeyChoices.Name(Key));
        return string.Join("+", parts);
    }
}

public sealed class Template
{
    /// <summary>The text that gets pasted.</summary>
    public string Text { get; set; } = "";
    /// <summary>Name shown in the picker when several templates share a hotkey.</summary>
    public string Label { get; set; } = "";
    public Mod Modifiers { get; set; }
    public Keys Key { get; set; }

    [JsonIgnore] public HotkeyCombo Combo => new(Modifiers, Key);

    /// <summary>The label, or the start of the text when no label was given.</summary>
    [JsonIgnore]
    public string DisplayName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Label)) return Label.Trim();
            var firstLine = Text.Split('\n')[0].Trim();
            return firstLine.Length > 40 ? firstLine[..40] + "…" : firstLine;
        }
    }
}

/// <summary>The keys offered as the second part of a hotkey.</summary>
public static class KeyChoices
{
    public static readonly IReadOnlyList<Keys> All = Build();

    static List<Keys> Build()
    {
        var keys = new List<Keys>();
        for (var k = Keys.D0; k <= Keys.D9; k++) keys.Add(k);
        for (var k = Keys.A; k <= Keys.Z; k++) keys.Add(k);
        for (var k = Keys.F1; k <= Keys.F12; k++) keys.Add(k);
        for (var k = Keys.NumPad0; k <= Keys.NumPad9; k++) keys.Add(k);
        keys.AddRange(new[] { Keys.Insert, Keys.Home, Keys.End, Keys.PageUp, Keys.PageDown, Keys.Space });
        return keys;
    }

    public static string Name(Keys key) => key switch
    {
        >= Keys.D0 and <= Keys.D9 => ((char)('0' + (key - Keys.D0))).ToString(),
        >= Keys.NumPad0 and <= Keys.NumPad9 => "Num " + (key - Keys.NumPad0),
        Keys.PageUp => "PageUp",
        Keys.PageDown => "PageDown",
        _ => key.ToString(),
    };

    public static bool IsFunctionKey(Keys key) => key is >= Keys.F1 and <= Keys.F24;
}

/// <summary>Loads and saves templates as JSON in the user's AppData folder.</summary>
public sealed class TemplateStore
{
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Templator", "templates.json");

    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public string FilePath { get; }
    public List<Template> Templates { get; private set; } = new();
    /// <summary>The user's light/dark choice, saved alongside the templates.</summary>
    public bool DarkTheme { get; set; }

    public TemplateStore(string filePath) => FilePath = filePath;

    /// <summary>Loads the file. A missing file starts with examples; an unreadable one is set aside and reported.</summary>
    public string? Load()
    {
        if (!File.Exists(FilePath))
        {
            Templates = Examples();
            Save();
            return null;
        }
        try
        {
            var data = JsonSerializer.Deserialize<StoreFile>(File.ReadAllText(FilePath), Options);
            Templates = data?.Templates ?? new();
            DarkTheme = data?.DarkTheme ?? false;
            return null;
        }
        catch (Exception ex)
        {
            var backup = FilePath + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            File.Copy(FilePath, backup, overwrite: true);
            Templates = new();
            return $"Your templates file could not be read ({ex.Message}).\n\nA copy was kept at:\n{backup}";
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var json = JsonSerializer.Serialize(new StoreFile { Templates = Templates, DarkTheme = DarkTheme }, Options);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, FilePath, overwrite: true);
    }

    static List<Template> Examples() => new()
    {
        new Template
        {
            Label = "Greeting",
            Text = "Hello,\r\n\r\nThank you for reaching out.\r\n\r\nBest regards,",
            Modifiers = Mod.Ctrl | Mod.Shift, Key = Keys.D1,
        },
        new Template
        {
            Label = "Sign-off",
            Text = "Kind regards,\r\nYour Name",
            Modifiers = Mod.Ctrl | Mod.Shift, Key = Keys.D1,
        },
    };

    sealed class StoreFile
    {
        public int Version { get; set; } = 1;
        public bool DarkTheme { get; set; }
        public List<Template> Templates { get; set; } = new();
    }
}
