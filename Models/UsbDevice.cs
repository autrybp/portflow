using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PortFlow.Models;

public sealed class UsbDevice : INotifyPropertyChanged
{
    private string _alias = string.Empty;
    private string _category = "Other";
    private string _notes = string.Empty;
    private bool _isTrusted;
    private bool _isNew;
    private UsbVolumeInfo? _volume;

    public required string InstanceId { get; init; }
    public required string Name { get; init; }
    public string Description { get; init; } = string.Empty;
    public string DeviceClass { get; init; } = string.Empty;
    public string Manufacturer { get; init; } = string.Empty;
    public string Driver { get; init; } = string.Empty;
    public string Location { get; init; } = string.Empty;
    public string Enumerator { get; init; } = string.Empty;
    public string HardwareId { get; init; } = string.Empty;
    public bool IsWorking { get; init; }
    public DateTime ConnectedAt { get; set; } = DateTime.Now;

    public string Alias
    {
        get => _alias;
        set { _alias = value; OnPropertyChanged(); OnPropertyChanged(nameof(DisplayName)); }
    }

    public string Category
    {
        get => _category;
        set { _category = value; OnPropertyChanged(); OnPropertyChanged(nameof(CategoryInitial)); }
    }

    public string Notes
    {
        get => _notes;
        set { _notes = value; OnPropertyChanged(); }
    }

    public bool IsTrusted
    {
        get => _isTrusted;
        set { _isTrusted = value; OnPropertyChanged(); }
    }

    public bool IsNew
    {
        get => _isNew;
        set { _isNew = value; OnPropertyChanged(); }
    }

    public string DisplayName => string.IsNullOrWhiteSpace(Alias) ? Name : Alias;
    public string CategoryInitial => Category switch
    {
        "Storage" => "S",
        "Input" => "I",
        "Audio" => "A",
        "Imaging" => "C",
        "Network" => "N",
        "Mobile" => "M",
        "Security" => "K",
        "Hubs & controllers" => "H",
        _ => "U"
    };
    public string StatusText => IsWorking ? "Working normally" : "Needs attention";
    public string ConnectedText => IsNew ? "Connected just now" : $"Seen {ConnectedAt:t}";

    public UsbVolumeInfo? Volume
    {
        get => _volume;
        set
        {
            _volume = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasVolume));
            OnPropertyChanged(nameof(VolumeSummary));
        }
    }

    public bool HasVolume => Volume is not null;
    public string VolumeSummary => Volume is null
        ? string.Empty
        : $"{Volume.RootPath}  •  {Volume.Label}  •  {Volume.FreeText} free";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
