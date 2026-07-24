namespace PortFlow.Models;

public sealed class DeviceHistoryRecord
{
    public required string InstanceId { get; set; }
    public string Name { get; set; } = "Unknown USB device";
    public string Category { get; set; } = "Other";
    public string Manufacturer { get; set; } = string.Empty;
    public DateTime FirstSeen { get; set; }
    public DateTime LastConnected { get; set; }
    public DateTime? LastDisconnected { get; set; }
    public int ConnectionCount { get; set; }
    public bool IsConnected { get; set; }

    public string StateText => IsConnected ? "Connected" : "Disconnected";
    public string LastDisconnectedText => LastDisconnected?.ToString("g") ?? "—";
}
