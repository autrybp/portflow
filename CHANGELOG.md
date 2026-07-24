# Changelog

All notable changes to PortFlow are documented here.

## [1.0.1] - 2026-07-24

### Changed

- Relicensed PortFlow under the GNU General Public License version 3
  (`GPL-3.0-only`) for this and future releases.
- Updated project and public documentation to describe the GPL v3 terms.

## [1.0.0] - 2026-07-24

### Added

- Native Windows USB enumeration using SetupAPI
- Live device arrival and removal monitoring
- Automatic USB device categorization
- Newly connected review queue with dismiss and configure actions
- Search and category filtering
- Per-device aliases, notes, category overrides, and trusted labels
- Working and warning health indicators
- Windows Device Manager integration
- System-tray monitoring and connect/disconnect notifications
- Optional start with Windows
- Persistent local device connection history and CSV export
- Removable-volume capacity, free-space, filesystem, Explorer, and safe-eject
  actions

### Notes

- PortFlow stores its settings and history locally in
  `%LOCALAPPDATA%\PortFlow`.
- The trusted-device flag is an organizational label and does not modify
  Windows security policy.
- The initial release is not digitally code-signed.
