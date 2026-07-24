using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using PortFlow.Models;
using PortFlow.Services;
using MessageBox = System.Windows.MessageBox;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;

namespace PortFlow;

public partial class HistoryWindow : Window
{
    private readonly DeviceHistoryStore _history;

    public HistoryWindow(DeviceHistoryStore history)
    {
        InitializeComponent();
        _history = history;
        Records = history.Records;
        DataContext = this;
    }

    public IReadOnlyList<DeviceHistoryRecord> Records { get; }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export PortFlow connection history",
            Filter = "CSV file (*.csv)|*.csv",
            FileName = $"PortFlow-history-{DateTime.Now:yyyy-MM-dd}.csv",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            _history.ExportCsv(dialog.FileName);
            Process.Start(new ProcessStartInfo("explorer.exe")
            {
                UseShellExecute = true,
                Arguments = $"/select,\"{dialog.FileName}\""
            });
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                $"The history could not be exported.\n\n{exception.Message}",
                "Export failed",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}
