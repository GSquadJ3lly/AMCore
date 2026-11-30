using System.Windows;
using Microsoft.Win32;

namespace AMCore.Desktop;

public partial class MainWindow : Window
{
    private const string StructureFilter = "AMCore-Strukturdatei (*.json)|*.json";

    public MainWindow(StationViewModel model, UpdateViewModel update)
    {
        InitializeComponent();
        DataContext = model;
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(model.SessionText)) SessionToggle.IsChecked = string.IsNullOrEmpty(model.CurrentOperator);
            if (args.PropertyName == nameof(model.Password) && model.Password.Length == 0) PasswordInput.Clear();
            if (args.PropertyName == nameof(model.Confirmation) && model.Confirmation.Length == 0) ConfirmationInput.Clear();
        };
        UpdatePanel.DataContext = update;
    }

    private StationViewModel Model => (StationViewModel)DataContext;

    private void OpenIntake(object sender, RoutedEventArgs e) => IntakePage.IsSelected = true;

    private void OnConfirmationChanged(object sender, RoutedEventArgs e) =>
        Model.Confirmation = ((System.Windows.Controls.PasswordBox)sender).Password;

    private void OnPasswordChanged(object sender, RoutedEventArgs e) =>
        Model.Password = ((System.Windows.Controls.PasswordBox)sender).Password;

    private void OnNewPasswordChanged(object sender, RoutedEventArgs e) =>
        Model.NewPassword = ((System.Windows.Controls.PasswordBox)sender).Password;

    private void OnBackup(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Zielordner für die Datensicherung" };
        if (dialog.ShowDialog(this) == true) _ = Model.CreateBackup(dialog.FolderName);
    }

    private void SelectNode(object sender, RoutedPropertyChangedEventArgs<object> e) =>
        Model.SelectedNode = e.NewValue as TreeItem;

    // Fehler werden im ViewModel abgefangen, protokolliert und in der Statusleiste angezeigt.
    private void OnOpenReleases(object sender, RoutedEventArgs e) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(UpdateViewModel.ReleasesPage) { UseShellExecute = true });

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
