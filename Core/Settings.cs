using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Curfew;

public sealed class Settings
{
    public PowerAction Action { get; set; } = PowerAction.Shutdown;
    public bool AtMode { get; set; }
    public int Hours { get; set; }
    public int Minutes { get; set; } = 30;
    public int Seconds { get; set; }
    public int AtHour { get; set; } = 23;
    public int AtMinute { get; set; } = 30;
    public bool Force { get; set; }
    public bool Warn { get; set; } = true;
    public bool StayInTray { get; set; }
    /// <summary>system | light | dark</summary>
    public string Theme { get; set; } = "system";

    public static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Curfew");
    private static string FilePath => Path.Combine(Dir, "settings.json");

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new Settings();
        }
        catch { /* corrupt file → defaults */ }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch { /* not fatal */ }
    }
}
