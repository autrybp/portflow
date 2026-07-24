using System.IO;
using System.Text;
using System.Text.Json;
using PortFlow.Models;

namespace PortFlow.Services;

public sealed class DeviceHistoryStore
{
    private readonly string _filePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PortFlow",
        "history.json");

    private Dictionary<string, DeviceHistoryRecord> _records =
        new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<DeviceHistoryRecord> Records => _records.Values
        .OrderByDescending(record => record.IsConnected)
        .ThenByDescending(record => record.LastConnected)
        .ToList();

    public void Load()
    {
        try
        {
            if (!File.Exists(_filePath))
                return;

            var saved = JsonSerializer.Deserialize<Dictionary<string, DeviceHistoryRecord>>(
                File.ReadAllText(_filePath));
            if (saved is not null)
                _records = new Dictionary<string, DeviceHistoryRecord>(saved, StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            _records = new Dictionary<string, DeviceHistoryRecord>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public void UpdateSnapshot(IReadOnlyCollection<UsbDevice> currentDevices)
    {
        var now = DateTime.Now;
        var currentIds = currentDevices
            .Select(device => device.InstanceId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var record in _records.Values.Where(record =>
                     record.IsConnected && !currentIds.Contains(record.InstanceId)))
        {
            record.IsConnected = false;
            record.LastDisconnected = now;
        }

        foreach (var device in currentDevices)
        {
            if (!_records.TryGetValue(device.InstanceId, out var record))
            {
                record = new DeviceHistoryRecord
                {
                    InstanceId = device.InstanceId,
                    FirstSeen = now,
                    LastConnected = now,
                    ConnectionCount = 1
                };
                _records[device.InstanceId] = record;
            }
            else if (!record.IsConnected)
            {
                record.ConnectionCount++;
                record.LastConnected = now;
            }

            record.Name = device.DisplayName;
            record.Category = device.Category;
            record.Manufacturer = device.Manufacturer;
            record.IsConnected = true;
        }

        Save();
    }

    public void UpdateDeviceLabel(UsbDevice device)
    {
        if (!_records.TryGetValue(device.InstanceId, out var record))
            return;

        record.Name = device.DisplayName;
        record.Category = device.Category;
        Save();
    }

    public void ExportCsv(string destination)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Device,Category,Manufacturer,First seen,Last connected,Last disconnected,Connections,State,Instance ID");
        foreach (var record in Records)
        {
            csv.AppendLine(string.Join(",",
                Csv(record.Name),
                Csv(record.Category),
                Csv(record.Manufacturer),
                Csv(record.FirstSeen.ToString("s")),
                Csv(record.LastConnected.ToString("s")),
                Csv(record.LastDisconnected?.ToString("s") ?? string.Empty),
                record.ConnectionCount,
                Csv(record.StateText),
                Csv(record.InstanceId)));
        }

        File.WriteAllText(destination, csv.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            File.WriteAllText(_filePath, JsonSerializer.Serialize(_records, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
        }
        catch
        {
            // Monitoring should continue even when the history file is temporarily unavailable.
        }
    }

    private static string Csv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
}
