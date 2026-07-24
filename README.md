# PortFlow

PortFlow is a free and open-source USB device dashboard for Windows. It shows
the USB hardware currently connected to your PC, organizes it into useful
categories, highlights devices that need attention, and gives newly connected
devices their own review queue.

[Download PortFlow for Windows](https://github.com/autrybp/portflow/releases/latest/download/PortFlow.exe)

## Highlights

- Live USB connect and disconnect monitoring
- Separate newly connected device queue
- Categories for storage, input, audio, imaging, network, mobile, security,
  hubs/controllers, and other devices
- Green health indicators for working devices and amber warnings for devices
  Windows cannot start or recognize
- Search and category filters
- Custom names, notes, category overrides, and trusted-device labels
- Local connection history with first seen, last connected, last removed, and
  connection counts
- CSV history export
- USB storage capacity, free space, filesystem, Explorer, and safe eject
- System-tray monitoring and optional start with Windows
- Direct access to Windows Device Manager properties

PortFlow does not upload device information. Preferences and history stay on
your PC under `%LOCALAPPDATA%\PortFlow`.

## Requirements

- Windows 10 or Windows 11, 64-bit
- No administrator access required for normal monitoring
- No separate .NET installation required when using the release executable

## Install

1. Download [`PortFlow.exe`](https://github.com/autrybp/portflow/releases/latest/download/PortFlow.exe).
2. Place it in a folder where you want to keep it.
3. Double-click it to run.

The current release is not digitally code-signed, so Windows SmartScreen may
show an **Unknown publisher** message. If you downloaded it from this official
repository, choose **More info** and then **Run anyway**.

Closing the main window keeps PortFlow monitoring in the notification area.
Right-click its tray icon and choose **Exit** to stop it completely.

## Build from source

Install the .NET 10 SDK, then run:

```powershell
dotnet build .\PortFlow.csproj
dotnet run --project .\PortFlow.csproj
```

To produce a self-contained Windows executable:

```powershell
dotnet publish .\PortFlow.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## Safety

PortFlow can request a standard Windows safe eject for storage devices. It does
not disable hardware, uninstall devices, replace drivers, or bypass Windows
security controls. Those operations remain in Device Manager.

The **trusted** label is an organizational label chosen by the user; it is not
a security allowlist.

## Contributing

Bug reports, feature ideas, and pull requests are welcome. See
[CONTRIBUTING.md](CONTRIBUTING.md) before submitting a change. For security
issues, follow [SECURITY.md](SECURITY.md) instead of opening a public issue.

## License

PortFlow is free software licensed under the
[GNU General Public License version 3](LICENSE) (`GPL-3.0-only`). You may use,
study, modify, and redistribute it under the GPL v3 terms. Distributed and
modified versions must preserve the same freedoms and provide corresponding
source code as required by the license.
