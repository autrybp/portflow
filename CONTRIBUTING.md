# Contributing to PortFlow

Thank you for helping improve PortFlow.

## Reporting bugs

Open a GitHub issue and include:

- Your Windows version
- The PortFlow release version
- What you expected to happen
- What happened instead
- Reproduction steps
- Screenshots or relevant device details, with serial numbers removed

Do not post sensitive hardware identifiers or security reports publicly.

## Development

PortFlow is a WPF application targeting .NET 10 on Windows.

```powershell
dotnet restore .\PortFlow.csproj
dotnet build .\PortFlow.csproj
dotnet run --project .\PortFlow.csproj
```

Please keep changes focused, preserve the no-administrator monitoring
experience, and avoid adding driver-changing behavior without a clear safety
review and explicit confirmation UI.

## Pull requests

Before opening a pull request:

1. Build the Release configuration with zero errors.
2. Test device arrival and removal behavior on Windows.
3. Explain user-visible behavior and any safety implications.
4. Update `CHANGELOG.md` for notable changes.
