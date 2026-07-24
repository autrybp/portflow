using System.IO;
using System.Text.Json;
using PortFlow.Models;

namespace PortFlow.Services;

public sealed class DevicePreferencesStore
{
    private readonly string _filePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PortFlow",
        "devices.json");

    private Dictionary<string, DevicePreference> _preferences =
        new(StringComparer.OrdinalIgnoreCase);

    public void Load()
    {
        try
        {
            if (!File.Exists(_filePath))
                return;

            var json = File.ReadAllText(_filePath);
            var saved = JsonSerializer.Deserialize<Dictionary<string, DevicePreference>>(json);
            _preferences = saved is null
                ? new Dictionary<string, DevicePreference>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, DevicePreference>(saved, StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            _preferences = new Dictionary<string, DevicePreference>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public void Apply(UsbDevice device)
    {
        if (!_preferences.TryGetValue(device.InstanceId, out var preference))
            return;

        device.Alias = preference.Alias ?? string.Empty;
        device.Notes = preference.Notes ?? string.Empty;
        device.IsTrusted = preference.IsTrusted;
        if (!string.IsNullOrWhiteSpace(preference.Category))
            device.Category = preference.Category;
    }

    public void Save(UsbDevice device)
    {
        _preferences[device.InstanceId] = new DevicePreference
        {
            Alias = device.Alias,
            Category = device.Category,
            Notes = device.Notes,
            IsTrusted = device.IsTrusted
        };

        var directory = Path.GetDirectoryName(_filePath)!;
        Directory.CreateDirectory(directory);
        File.WriteAllText(_filePath, JsonSerializer.Serialize(_preferences, new JsonSerializerOptions
        {
            WriteIndented = true
        }));
    }

    private sealed class DevicePreference
    {
        public string? Alias { get; set; }
        public string? Category { get; set; }
        public string? Notes { get; set; }
        public bool IsTrusted { get; set; }
    }
}
