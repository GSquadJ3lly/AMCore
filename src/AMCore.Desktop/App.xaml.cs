using System.IO;
using System.Net.Http;
using System.Windows;
using AMCore.Application;
using AMCore.Infrastructure;

using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AMCore.Desktop;

public partial class App : System.Windows.Application
{
    public static string LicenseHolder { get; private set; } = "";
    private ServiceProvider? services;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var folder = Environment.GetEnvironmentVariable("AMCORE_DATA_DIR")
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AMCore");
            Directory.CreateDirectory(folder);
            var holder = LicenseActivation.Open(folder);
            if (holder == null) { Shutdown(); return; }
            LicenseHolder = holder;
            Log.Logger = new LoggerConfiguration().WriteTo.File(Path.Combine(folder, "logs", "betrieb-.log"),
                rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14).CreateLogger();
            services = new ServiceCollection().AddSingleton(TimeProvider.System)
                .AddSingleton<IStation>(sp => new SqliteStation(Path.Combine(folder, "station.db"), sp.GetRequiredService<TimeProvider>()))
                .AddSingleton<StationViewModel>()
                .AddSingleton(new UpdateViewModel(new UpdateService(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) },
                    UpdateService.DefaultFeed, UpdateService.DefaultRepository), Path.Combine(folder, "updates"))).AddSingleton<MainWindow>().BuildServiceProvider();
            await Task.Run(services.GetRequiredService<IStation>().Initialize);
            var model = services.GetRequiredService<StationViewModel>();
            await model.LoadAsync();
            MainWindow = services.GetRequiredService<MainWindow>();
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Start der Arbeitsstation fehlgeschlagen");
            MessageBox.Show("Arbeitsstation konnte nicht geöffnet werden. " + ex.GetBaseException().Message,
                "AMCore · Startfehler", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        services?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
