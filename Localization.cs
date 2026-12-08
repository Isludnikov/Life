using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Avalonia.Data;
using Life.Core;

namespace Life;

/// <summary>
/// The language of the window: texts from <see cref="Strings"/>, picked by <see cref="Culture"/>.
/// The language also sets <see cref="CultureInfo.CurrentUICulture"/>, so the messages of Life.Core follow it.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");
    public static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru");

    public static Loc Instance { get; } = new();

    private CultureInfo _culture = English;

    private Loc()
    {
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised after the language changed and the bound texts were told to update.</summary>
    public event Action? CultureChanged;

    public CultureInfo Culture
    {
        get => _culture;
        set
        {
            if (Equals(value, _culture)) return;
            _culture = value;
            Apply(value);
            // Bindings to the indexer listen for this name.
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            CultureChanged?.Invoke();
        }
    }

    /// <summary>The text of the key in the current language; the key itself when there is none.</summary>
    public string this[string key] => Strings.ResourceManager.GetString(key, _culture) ?? key;

    public string Format(string key, params object?[] args) =>
        string.Format(_culture, this[key], args);

    /// <summary>The name of a built-in figure in the current language; its own name when there is no translation.</summary>
    public string PresetName(Pattern pattern) =>
        Strings.ResourceManager.GetString(PresetKey(pattern.Name), _culture) ?? pattern.Name;

    /// <summary>The key of a preset's name: "Preset_" and the name with spaces and dashes as underscores.</summary>
    private static string PresetKey(string name) => "Preset_" + name.Replace(' ', '_').Replace('-', '_');

    /// <summary>Picks the saved language, or Russian on a Russian system, or English.</summary>
    public void Load()
    {
        var saved = Settings.ReadLanguage();
        var language = saved ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        _culture = language == Russian.TwoLetterISOLanguageName ? Russian : English;
        Apply(_culture);
    }

    /// <summary>Switches the language and remembers it for the next start.</summary>
    public void Choose(CultureInfo culture)
    {
        if (Equals(culture, _culture)) return;
        Culture = culture;
        Settings.WriteLanguage(culture.TwoLetterISOLanguageName);
    }

    private static void Apply(CultureInfo culture)
    {
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    /// <summary>The settings file, %APPDATA%/Life/settings.json; trouble reading or writing it is ignored.</summary>
    private static class Settings
    {
        // camelCase names: { "language": "ru" }.
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Life", "settings.json");

        public static string? ReadLanguage()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                return JsonSerializer.Deserialize<SettingsFile>(File.ReadAllText(FilePath), Json)?.Language;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                return null;
            }
        }

        public static void WriteLanguage(string language)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(new SettingsFile { Language = language }, Json));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The choice is just not remembered.
            }
        }
    }

    private sealed class SettingsFile
    {
        // ReSharper disable once PropertyCanBeMadeInitOnly.Local — set by the JSON reader.
        public string? Language { get; set; }
    }
}

/// <summary>
/// <c>{local:Tr Key}</c> in XAML: the text of the key in the current language, updated when the language changes.
/// </summary>
public sealed class TrExtension(string key)
{
    public string Key { get; } = key;

    public ReflectionBinding ProvideValue(IServiceProvider serviceProvider) =>
        new($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay };
}
