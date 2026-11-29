using System.Windows;

namespace AMCore.Desktop;

public partial class MainWindow : Window
{
    public MainWindow(StationViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }

    private void SelectNode(object sender, RoutedPropertyChangedEventArgs<object> e) =>
        ((StationViewModel)DataContext).SelectedNode = e.NewValue as TreeItem;
}
