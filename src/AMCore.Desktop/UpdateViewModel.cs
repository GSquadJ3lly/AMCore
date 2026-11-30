using System.Diagnostics;
using System.IO;
using System.Reflection;
using AMCore.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;

namespace AMCore.Desktop;

public sealed partial class UpdateViewModel(UpdateService service, string folder) : ObservableObject
{
    private static readonly AppVersion Current = ReadCurrent();
    private UpdateRelease? release;

    [ObservableProperty] private string message = "Noch nicht nach Updates gesucht.";
    [ObservableProperty] private double downloadFraction;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(CheckCommand))] [NotifyCanExecuteChangedFor(nameof(InstallCommand))] private bool busy;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(InstallCommand))] private bool updateReady;

    public string CurrentVersionText => $"Installierte Version: {Current}";
    public static string ReleasesPage => UpdateService.ReleasesPage.ToString();

    private static AppVersion ReadCurrent()
    {
        var text = typeof(UpdateViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        return AppVersion.TryParse(text, out var version) ? version : default;
    }

    // Updates werden nur eingespielt, wenn die laufende EXE die per Setup installierte Kopie ist.
    private static bool IsInstalledCopy()
    {
        var installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "AMCore", "AMCore.Desktop.exe");
        return Environment.ProcessPath is { } running &&
            string.Equals(Path.GetFullPath(running), installed, StringComparison.OrdinalIgnoreCase);
    }

    private bool CanCheck() => !Busy;
    private bool CanInstall() => !Busy && UpdateReady;

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task Check()
    {
        Busy = true;
        UpdateReady = false;
        release = null;
        DownloadFraction = 0;
        try
        {
            Message = "Suche nach Updates …";
            var found = await service.CheckAsync(Current);
            if (found is null)
            {
                Message = $"AMCore {Current} ist aktuell.";
                return;
            }
            release = found;
            UpdateReady = true;
            Message = $"Version {found.Version} ist verfügbar (installiert: {Current})." + Environment.NewLine +
                "Beim Installieren wird AMCore beendet und startet danach neu. Meldungen und Journal bleiben erhalten." +
                (found.Notes.Length > 0 ? Environment.NewLine + Environment.NewLine + found.Notes : "");
        }
        catch (Exception e)
        {
            Log.Warning(e, "Updateprüfung fehlgeschlagen");
            Message = "Updateprüfung fehlgeschlagen: " + e.Message;
        }
        finally { Busy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task Install()
    {
        var target = release;
        if (target is null) return;
        if (!IsInstalledCopy())
        {
            Message = "Updates werden nur für die installierte Version eingespielt. Bitte AMCore einmal mit dem Setup installieren und über den Startmenüeintrag starten.";
            return;
        }
        Busy = true;
        try
        {
            DownloadFraction = 0;
            Message = $"Version {target.Version} wird heruntergeladen …";
            var download = await service.DownloadAsync(target, folder, new Progress<double>(value => DownloadFraction = value));
            if (!UpdateService.Verify(download))
                throw new UpdateException("Die heruntergeladene Datei hat sich verändert. Das Update wurde verworfen.");
            Log.Information("Update {Version} wird installiert", target.Version);
            Message = "Installation läuft. AMCore wird beendet und startet danach neu.";
            var start = new ProcessStartInfo(download.FilePath) { UseShellExecute = false };
            foreach (var argument in new[] { "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/CLOSEAPPLICATIONS", "/Relaunch=1" })
                start.ArgumentList.Add(argument);
            using var process = Process.Start(start) ?? throw new UpdateException("Der Installer konnte nicht gestartet werden.");
            System.Windows.Application.Current.Shutdown();
        }
        catch (Exception e)
        {
            Log.Error(e, "Update fehlgeschlagen");
            Message = "Update fehlgeschlagen: " + e.Message;
        }
        finally { Busy = false; }
    }
}
