using System.Windows;
using Microsoft.Win32;

namespace AMCore.Desktop;

public partial class MainWindow : Window
{
    private const string StructureFilter = "AMCore-Strukturdatei (*.json)|*.json";

    public MainWindow(StationViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }

    private StationViewModel Model => (StationViewModel)DataContext;

    private SystemWindow? settings;

    private void OpenSystem(object sender, RoutedEventArgs e)
    {
        if (settings != null) { settings.Activate(); return; }
        settings = new SystemWindow { Owner = this };
        settings.Closed += (_, _) => settings = null;
        settings.Show();
    }

    private void SelectNode(object sender, RoutedPropertyChangedEventArgs<object> e) =>
        Model.SelectedNode = e.NewValue as TreeItem;

    // Fehler werden im ViewModel abgefangen, protokolliert und in der Statusleiste angezeigt.
    private async void OnExportStructure(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Struktur exportieren", Filter = StructureFilter, DefaultExt = ".json", AddExtension = true,
            OverwritePrompt = true, FileName = $"AMCore-Struktur-{DateTime.Now:yyyyMMdd-HHmm}.json"
        };
        if (dialog.ShowDialog(this) == true) await Model.ExportStructure(dialog.FileName);
    }

    private async void OnPreviewStructure(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Strukturdatei prüfen", Filter = StructureFilter, CheckFileExists = true };
        if (dialog.ShowDialog(this) == true) await Model.PreviewStructure(dialog.FileName);
    }
}
