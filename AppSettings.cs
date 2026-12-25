using System.IO;
using System.Text.Json;

namespace MawaqitAlexandria;

public sealed class AppSettings
{
    public string? AdhanFilePath { get; set; }
    public bool NotifyBeforeFiveMinutes { get; set; } = true;
    public bool NotifyAtPrayerTime { get; set; } = true;
    public bool PlayAdhanAudio { get; set; } = true;
    public bool ShowTaskbarWidget { get; set; } = true;
    public bool LockTaskbarWidgetPosition { get; set; } = false;
    public bool ShowDesktopWidget { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;
    public double? TaskbarWidgetLeft { get; set; }
    public double WidgetFontScale { get; set; } = 1.0;
    public double WidgetOpacity { get; set; } = 0.90;
    public string AccentColorHex { get; set; } = "#FBBF24";
    public double Volume { get; set; } = 0.85;

    private static readonly string SettingsDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MawaqitAlexandria");

    private static readonly string SettingsPath = Path.Combine(SettingsDir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                string json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch
        {
            // Fall back to defaults if file is corrupted
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // Ignore write errors
        }
    }
}
