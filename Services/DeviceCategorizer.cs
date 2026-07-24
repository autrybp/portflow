namespace PortFlow.Services;

public static class DeviceCategorizer
{
    public static readonly string[] Categories =
    [
        "Storage",
        "Input",
        "Audio",
        "Imaging",
        "Network",
        "Mobile",
        "Security",
        "Hubs & controllers",
        "Other"
    ];

    public static string Categorize(string name, string deviceClass, string service, string hardwareId)
    {
        var text = $"{name} {deviceClass} {service} {hardwareId}".ToUpperInvariant();

        if (ContainsAny(text, "USBSTOR", "DISKDRIVE", "STORAGE", "MASS STORAGE", "FLASH DRIVE", "CARD READER"))
            return "Storage";
        if (ContainsAny(text, "KEYBOARD", "MOUSE", "HIDCLASS", "HIDUSB", "GAMEPAD", "JOYSTICK", "TOUCH"))
            return "Input";
        if (ContainsAny(text, "MEDIA", "AUDIO", "SOUND", "MICROPHONE", "HEADSET", "SPEAKER"))
            return "Audio";
        if (ContainsAny(text, "CAMERA", "IMAGE", "WEBCAM", "SCANNER", "USBVIDEO"))
            return "Imaging";
        if (ContainsAny(text, "NET", "NETWORK", "ETHERNET", "WI-FI", "WIFI", "RNDIS", "MODEM"))
            return "Network";
        if (ContainsAny(text, "PORTABLE", "ANDROID", "IPHONE", "MTP", "WPD", "PHONE"))
            return "Mobile";
        if (ContainsAny(text, "SECURITY", "SMARTCARD", "BIOMETRIC", "FINGERPRINT", "FIDO", "YUBIKEY"))
            return "Security";
        if (ContainsAny(text, "USB HUB", "ROOT_HUB", "HOST CONTROLLER", "USBXHCI", "USBEHCI", "USBHUB"))
            return "Hubs & controllers";

        return "Other";
    }

    private static bool ContainsAny(string source, params string[] terms) =>
        terms.Any(source.Contains);
}
