using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using PortFlow.Models;

namespace PortFlow.Services;

public sealed class UsbDeviceService
{
    private const int DigcfPresent = 0x00000002;
    private const int DigcfAllClasses = 0x00000004;
    private const int ErrorNoMoreItems = 259;
    private const int ErrorInsufficientBuffer = 122;

    private const uint SpdrpDeviceDesc = 0x00000000;
    private const uint SpdrpHardwareId = 0x00000001;
    private const uint SpdrpService = 0x00000004;
    private const uint SpdrpClass = 0x00000007;
    private const uint SpdrpDriver = 0x00000009;
    private const uint SpdrpMfg = 0x0000000B;
    private const uint SpdrpFriendlyName = 0x0000000C;
    private const uint SpdrpLocationInformation = 0x0000000D;
    private const uint SpdrpEnumeratorName = 0x00000016;

    private const uint CrSuccess = 0;
    private const uint DnStarted = 0x00000008;

    public EjectResult RequestSafeEject(string instanceId)
    {
        var locateResult = NativeMethods.CM_Locate_DevNode(
            out var devInst, instanceId, 0);
        if (locateResult != CrSuccess)
            return new EjectResult(false, "Windows could not locate this device.");

        var vetoName = new StringBuilder(512);
        var result = NativeMethods.CM_Request_Device_Eject(
            devInst, out var vetoType, vetoName, vetoName.Capacity, 0);

        if (result == CrSuccess)
            return new EjectResult(true, "Windows accepted the safe-eject request.");

        var detail = vetoName.Length > 0 ? $" {vetoName}" : string.Empty;
        return new EjectResult(
            false,
            $"Windows is still using this device ({vetoType}).{detail}".Trim());
    }

    public IReadOnlyList<UsbDevice> EnumeratePresentDevices()
    {
        var devices = new List<UsbDevice>();
        var deviceInfoSet = NativeMethods.SetupDiGetClassDevs(
            IntPtr.Zero, null, IntPtr.Zero, DigcfPresent | DigcfAllClasses);

        if (deviceInfoSet == NativeMethods.InvalidHandleValue)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows could not enumerate devices.");

        try
        {
            for (uint index = 0; ; index++)
            {
                var data = new SpDevInfoData { CbSize = (uint)Marshal.SizeOf<SpDevInfoData>() };
                if (!NativeMethods.SetupDiEnumDeviceInfo(deviceInfoSet, index, ref data))
                {
                    var error = Marshal.GetLastWin32Error();
                    if (error == ErrorNoMoreItems)
                        break;
                    continue;
                }

                var instanceId = ReadInstanceId(deviceInfoSet, ref data);
                var enumerator = ReadProperty(deviceInfoSet, ref data, SpdrpEnumeratorName);
                var hardwareId = ReadProperty(deviceInfoSet, ref data, SpdrpHardwareId);
                var location = ReadProperty(deviceInfoSet, ref data, SpdrpLocationInformation);

                if (!IsUsbDevice(instanceId, enumerator, hardwareId, location))
                    continue;

                var description = ReadProperty(deviceInfoSet, ref data, SpdrpDeviceDesc);
                var friendlyName = ReadProperty(deviceInfoSet, ref data, SpdrpFriendlyName);
                var deviceClass = ReadProperty(deviceInfoSet, ref data, SpdrpClass);
                var service = ReadProperty(deviceInfoSet, ref data, SpdrpService);
                var statusResult = NativeMethods.CM_Get_DevNode_Status(
                    out var status, out _, data.DevInst, 0);

                var name = FirstNonEmpty(friendlyName, description, "Unknown USB device");
                devices.Add(new UsbDevice
                {
                    InstanceId = instanceId,
                    Name = name,
                    Description = description,
                    DeviceClass = deviceClass,
                    Manufacturer = CleanManufacturer(ReadProperty(deviceInfoSet, ref data, SpdrpMfg)),
                    Driver = ReadProperty(deviceInfoSet, ref data, SpdrpDriver),
                    Location = location,
                    Enumerator = enumerator,
                    HardwareId = hardwareId,
                    IsWorking = statusResult == CrSuccess && (status & DnStarted) != 0,
                    Category = DeviceCategorizer.Categorize(name, deviceClass, service, hardwareId)
                });
            }
        }
        finally
        {
            NativeMethods.SetupDiDestroyDeviceInfoList(deviceInfoSet);
        }

        return devices
            .GroupBy(device => device.InstanceId, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(device => device.Category)
            .ThenBy(device => device.Name)
            .ToList();
    }

    private static bool IsUsbDevice(string instanceId, string enumerator, string hardwareId, string location)
    {
        return instanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)
            || instanceId.StartsWith("USBSTOR\\", StringComparison.OrdinalIgnoreCase)
            || enumerator.Equals("USB", StringComparison.OrdinalIgnoreCase)
            || enumerator.Equals("USBSTOR", StringComparison.OrdinalIgnoreCase)
            || hardwareId.Contains("USB\\", StringComparison.OrdinalIgnoreCase)
            || location.Contains("USB", StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadInstanceId(IntPtr deviceInfoSet, ref SpDevInfoData data)
    {
        NativeMethods.SetupDiGetDeviceInstanceId(deviceInfoSet, ref data, null, 0, out var required);
        if (required == 0)
            return string.Empty;

        var buffer = new StringBuilder((int)required);
        return NativeMethods.SetupDiGetDeviceInstanceId(
            deviceInfoSet, ref data, buffer, required, out _) ? buffer.ToString() : string.Empty;
    }

    private static string ReadProperty(IntPtr deviceInfoSet, ref SpDevInfoData data, uint property)
    {
        NativeMethods.SetupDiGetDeviceRegistryProperty(
            deviceInfoSet, ref data, property, out _, null, 0, out var requiredSize);

        if (requiredSize == 0 || Marshal.GetLastWin32Error() is not (ErrorInsufficientBuffer or 0))
            return string.Empty;

        var buffer = new byte[requiredSize];
        if (!NativeMethods.SetupDiGetDeviceRegistryProperty(
                deviceInfoSet, ref data, property, out _, buffer, requiredSize, out _))
            return string.Empty;

        return Encoding.Unicode.GetString(buffer).TrimEnd('\0').Split('\0')[0].Trim();
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;

    private static string CleanManufacturer(string manufacturer) =>
        manufacturer.Replace("(Standard system devices)", "Microsoft", StringComparison.OrdinalIgnoreCase);

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevInfoData
    {
        public uint CbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    private static class NativeMethods
    {
        public static readonly IntPtr InvalidHandleValue = new(-1);

        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", SetLastError = true,
            CharSet = CharSet.Unicode)]
        public static extern IntPtr SetupDiGetClassDevs(
            IntPtr classGuid, string? enumerator, IntPtr hwndParent, int flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiEnumDeviceInfo(
            IntPtr deviceInfoSet, uint memberIndex, ref SpDevInfoData deviceInfoData);

        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInstanceIdW", SetLastError = true,
            CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiGetDeviceInstanceId(
            IntPtr deviceInfoSet,
            ref SpDevInfoData deviceInfoData,
            StringBuilder? deviceInstanceId,
            uint deviceInstanceIdSize,
            out uint requiredSize);

        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceRegistryPropertyW",
            SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiGetDeviceRegistryProperty(
            IntPtr deviceInfoSet,
            ref SpDevInfoData deviceInfoData,
            uint property,
            out uint propertyRegDataType,
            byte[]? propertyBuffer,
            uint propertyBufferSize,
            out uint requiredSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

        [DllImport("cfgmgr32.dll")]
        public static extern uint CM_Get_DevNode_Status(
            out uint status, out uint problemNumber, uint devInst, uint flags);

        [DllImport("cfgmgr32.dll", EntryPoint = "CM_Locate_DevNodeW", CharSet = CharSet.Unicode)]
        public static extern uint CM_Locate_DevNode(
            out uint devInst, string deviceId, uint flags);

        [DllImport("cfgmgr32.dll", EntryPoint = "CM_Request_Device_EjectW", CharSet = CharSet.Unicode)]
        public static extern uint CM_Request_Device_Eject(
            uint devInst,
            out uint vetoType,
            StringBuilder vetoName,
            int vetoNameLength,
            uint flags);
    }
}

public readonly record struct EjectResult(bool Success, string Message);
