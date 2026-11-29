using System.Windows;

namespace AMCore.Desktop;

public partial class MainWindow : Window
{
    public MainWindow(StationViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }

    private SystemWindow? settings;

    private void OpenSystem(object sender, RoutedEventArgs e)
    {
        if (settings != null) { settings.Activate(); return; }
        settings = new SystemWindow { Owner = this };
        settings.Closed += (_, _) => settings = null;
        settings.Show();
    }

    private void GoToJournal(object sender, RoutedEventArgs e) => WorkspaceTabs.SelectedIndex = 4;

    private void GoToObjects(object sender, RoutedEventArgs e) => WorkspaceTabs.SelectedIndex = 1;

    private void SelectNode(object sender, RoutedPropertyChangedEventArgs<object> e) =>
        ((StationViewModel)DataContext).SelectedNode = e.NewValue as TreeItem;
}
