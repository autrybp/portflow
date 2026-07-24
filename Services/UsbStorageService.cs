using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using PortFlow.Models;
using Microsoft.Win32.SafeHandles;

namespace PortFlow.Services;

public sealed class UsbStorageService
{
    private const uint IoctlStorageQueryProperty = 0x002D1400;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const int BusTypeUsb = 7;

    public IReadOnlyList<UsbVolumeInfo> EnumerateUsbVolumes()
    {
        var volumes = new List<UsbVolumeInfo>();

        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady)
                    continue;

                var descriptor = ReadDescriptor(drive.Name);
                if (drive.DriveType != DriveType.Removable && descriptor.BusType != BusTypeUsb)
                    continue;

                volumes.Add(new UsbVolumeInfo
                {
                    RootPath = drive.RootDirectory.FullName,
                    Label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? "Removable drive" : drive.VolumeLabel,
                    FileSystem = drive.DriveFormat,
                    TotalBytes = drive.TotalSize,
                    FreeBytes = drive.AvailableFreeSpace,
                    Vendor = descriptor.Vendor,
                    Product = descriptor.Product,
                    SerialNumber = descriptor.Serial
                });
            }
            catch
            {
                // A volume can disappear while it is being inspected.
            }
        }

        return volumes;
    }

    public void AssignVolumes(IReadOnlyList<UsbDevice> devices, IReadOnlyList<UsbVolumeInfo> volumes)
    {
        var storageDevices = devices.Where(device => device.Category == "Storage").ToList();
        var available = volumes.ToList();

        foreach (var device in storageDevices)
        {
            var best = available
                .Select(volume => new { Volume = volume, Score = MatchScore(device, volume) })
                .OrderByDescending(candidate => candidate.Score)
                .FirstOrDefault();

            if (best is not null && best.Score > 0)
            {
                device.Volume = best.Volume;
                available.Remove(best.Volume);
            }
        }

        if (storageDevices.Count == 1 && volumes.Count == 1 && storageDevices[0].Volume is null)
            storageDevices[0].Volume = volumes[0];
    }

    private static int MatchScore(UsbDevice device, UsbVolumeInfo volume)
    {
        var deviceText = Normalize($"{device.InstanceId} {device.HardwareId} {device.Name} {device.Manufacturer}");
        var score = 0;
        var serial = Normalize(volume.SerialNumber);
        var product = Normalize(volume.Product);
        var vendor = Normalize(volume.Vendor);

        if (serial.Length >= 4 && deviceText.Contains(serial))
            score += 8;
        if (product.Length >= 4 && deviceText.Contains(product))
            score += 4;
        if (vendor.Length >= 3 && deviceText.Contains(vendor))
            score += 2;

        return score;
    }

    private static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private static StorageDescriptor ReadDescriptor(string rootPath)
    {
        var devicePath = $@"\\.\{rootPath.TrimEnd('\\')}";
        using var handle = NativeMethods.CreateFile(
            devicePath, 0, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (handle.IsInvalid)
            return default;

        var query = new byte[8];
        var output = new byte[1024];
        if (!NativeMethods.DeviceIoControl(
                handle, IoctlStorageQueryProperty, query, query.Length,
                output, output.Length, out var returned, IntPtr.Zero)
            || returned < 32)
            return default;

        return new StorageDescriptor(
            BitConverter.ToInt32(output, 28),
            ReadOffsetString(output, BitConverter.ToInt32(output, 12)),
            ReadOffsetString(output, BitConverter.ToInt32(output, 16)),
            ReadOffsetString(output, BitConverter.ToInt32(output, 24)));
    }

    private static string ReadOffsetString(byte[] buffer, int offset)
    {
        if (offset <= 0 || offset >= buffer.Length)
            return string.Empty;

        var end = Array.IndexOf(buffer, (byte)0, offset);
        if (end < 0)
            end = buffer.Length;
        return Encoding.ASCII.GetString(buffer, offset, end - offset).Trim();
    }

    private readonly record struct StorageDescriptor(int BusType, string Vendor, string Product, string Serial);

    private static class NativeMethods
    {
        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern SafeFileHandle CreateFile(
            string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes,
            uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeviceIoControl(
            SafeFileHandle device, uint controlCode,
            byte[] input, int inputSize, byte[] output, int outputSize,
            out int bytesReturned, IntPtr overlapped);
    }
}
