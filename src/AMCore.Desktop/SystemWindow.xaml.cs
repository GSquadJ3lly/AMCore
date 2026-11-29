using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using AMCore.Infrastructure;
using Serilog;

namespace AMCore.Desktop;

public partial class SystemWindow : Window
{
    private static readonly HttpClient Client = new();
    private readonly MainBranchUpdates updates = new(Client);
    private readonly CancellationTokenSource lifetime = new();
    private readonly string commit;
    private readonly Version version;
    private MainBuild? candidate;

    public SystemWindow()
    {
        InitializeComponent();
        var build = typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+', 2);
        version = Version.Parse(build[0]);
        commit = build.ElementAtOrDefault(1) ?? "";
        VersionText.Text = $"{version}   ·   {commit[..Math.Min(7, commit.Length)]}";
        Closed += (_, _) => { lifetime.Cancel(); Token.Clear(); };
    }

    private async void CheckUpdate(object sender, RoutedEventArgs e)
    {
        candidate = null;
        await Run("Windows-Build auf main wird geprüft …", async ct =>
        {
            candidate = await updates.Check(commit, Token.Password, ct);
            Message.Text = candidate == null ? "Der installierte Stand entspricht main." :
                $"Geprüfter Windows-Build {candidate.Commit[..7]} verfügbar.";
        });
    }

    private async void InstallUpdate(object sender, RoutedEventArgs e)
    {
        if (candidate is not { } target) return;
        await Run("Installer wird geladen und geprüft …", async ct =>
        {
            var latest = await updates.Check(commit, Token.Password, ct);
            if (latest != target)
            {
                candidate = latest;
                Message.Text = "Der main-Build hat sich geändert. Bitte das Update erneut prüfen.";
                return;
            }
            var folder = Directory.CreateTempSubdirectory("AMCore-Update-");
            var launched = false;
            try
            {
                var setup = await updates.Download(target, version, Token.Password, folder.FullName, ct);
                ct.ThrowIfCancellationRequested();
                var station = (StationViewModel)Owner.DataContext;
                if (station.Busy) throw new InvalidOperationException("Ein Bedienvorgang läuft. Bitte danach erneut installieren.");
                if (MessageBox.Show(this, $"Die Leitstelle wird geschlossen. Offene Meldungen: {station.OpenCount}. Jetzt das geprüfte Setup starten?",
                    "AMCore aktualisieren", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                {
                    Message.Text = "Installation abgebrochen.";
                    return;
                }
                using var process = Process.Start(new ProcessStartInfo(setup) { UseShellExecute = true })
                    ?? throw new InvalidOperationException("Setup konnte nicht gestartet werden.");
                launched = true;
                Log.Information("Update-Setup für Commit {Commit} gestartet", target.Commit);
                System.Windows.Application.Current.Shutdown();
            }
            finally
            {
                if (!launched) folder.Delete(true);
            }
        });
    }

    private async Task Run(string status, Func<CancellationToken, Task> action)
    {
        CheckButton.IsEnabled = InstallButton.IsEnabled = Token.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        Message.Text = status;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        limit.CancelAfter(TimeSpan.FromMinutes(10));
        try { await action(limit.Token); }
        catch (OperationCanceledException) { Message.Text = "Updateprüfung oder Download abgebrochen."; }
        catch (Exception ex)
        {
            Log.Error(ex, "Update fehlgeschlagen");
            Message.Text = ex.Message;
        }
        finally
        {
            Progress.Visibility = Visibility.Hidden;
            Token.IsEnabled = CheckButton.IsEnabled = true;
            InstallButton.IsEnabled = candidate != null;
        }
    }
}
