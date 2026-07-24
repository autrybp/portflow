namespace PortFlow.Models;

public sealed class UsbVolumeInfo
{
    public required string RootPath { get; init; }
    public string Label { get; init; } = "Removable drive";
    public string FileSystem { get; init; } = string.Empty;
    public long TotalBytes { get; init; }
    public long FreeBytes { get; init; }
    public string Vendor { get; init; } = string.Empty;
    public string Product { get; init; } = string.Empty;
    public string SerialNumber { get; init; } = string.Empty;

    public string CapacityText => FormatBytes(TotalBytes);
    public string FreeText => FormatBytes(FreeBytes);
    public double UsedPercent => TotalBytes == 0
        ? 0
        : Math.Clamp((TotalBytes - FreeBytes) * 100d / TotalBytes, 0, 100);

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = (double)bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return $"{value:0.#} {units[unit]}";
    }
}
