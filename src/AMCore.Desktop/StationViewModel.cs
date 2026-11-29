using System.IO;
using AMCore.Application;
using AMCore.Domain;
using AMCore.Simulator;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;

namespace AMCore.Desktop;

public sealed partial class TreeItem(Asset asset) : ObservableObject
{
    [ObservableProperty] private bool expanded;
    [ObservableProperty] private bool selected;
    public Asset Asset { get; } = asset;
    public List<TreeItem> Children { get; } = [];
}

public sealed partial class StationViewModel(IStation station, PanelSimulator simulator) : ObservableObject
{
    [ObservableProperty] private IReadOnlyList<TreeItem> roots = [];
    [ObservableProperty] private IReadOnlyList<Alarm> open = [];
    [ObservableProperty] private IReadOnlyList<Alarm> history = [];
    [ObservableProperty] private IReadOnlyList<JournalEntry> journal = [];
    [ObservableProperty] private TreeItem? selectedNode;
    [ObservableProperty] private Alarm? selectedAlarm;
    [ObservableProperty] private string inputName = "";
    [ObservableProperty] private SignalKind signalKind = SignalKind.Brand;
    [ObservableProperty] private int openCount;
    [ObservableProperty] private string status = "Bereit";
    [ObservableProperty] private string importSummary = "Noch keine Strukturdatei geprüft.";
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(ApplyImportCommand))] private IReadOnlyList<StructureNode>? pendingImport;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Available))] private bool busy;
    public bool Available => !Busy;
    public SignalKind[] Kinds { get; } = Enum.GetValues<SignalKind>();
    public string Source => SelectedNode?.Asset.Name ?? "Objekt im Anlagenbaum auswählen";
    public string ChildLabel => Hierarchy.ChildOf(SelectedNode?.Asset.Kind)?.ToString() ?? "Keine Unterebene";

    partial void OnSelectedNodeChanged(TreeItem? value)
    {
        OnPropertyChanged(nameof(Source));
        OnPropertyChanged(nameof(ChildLabel));
        AddChildCommand.NotifyCanExecuteChanged();
        RenameCommand.NotifyCanExecuteChanged();
        SimulateCommand.NotifyCanExecuteChanged();
    }
    partial void OnInputNameChanged(string value)
    {
        AddRootCommand.NotifyCanExecuteChanged();
        AddChildCommand.NotifyCanExecuteChanged();
        RenameCommand.NotifyCanExecuteChanged();
    }
    partial void OnSelectedAlarmChanged(Alarm? value) => AcknowledgeCommand.NotifyCanExecuteChanged();

    public async Task LoadAsync(long? focusId = null)
    {
        var assets = await Task.Run(station.Assets);
        var nodes = assets.ToDictionary(x => x.Id, x => new TreeItem(x));
        foreach (var item in nodes.Values)
            if (item.Asset.ParentId is long parent) nodes[parent].Children.Add(item);
        if (focusId is long id && nodes.TryGetValue(id, out var focus))
        {
            focus.Selected = true;
            var ancestor = focus.Asset.ParentId;
            while (ancestor is long parentId)
            {
                nodes[parentId].Expanded = true;
                ancestor = nodes[parentId].Asset.ParentId;
            }
        }
        SelectedNode = null;
        Roots = nodes.Values.Where(x => x.Asset.ParentId == null).ToList();
        await ReadEvents();
    }

    private async Task ReadEvents()
    {
        var result = await Task.Run(() => (station.Alarms(true), station.Alarms(false), station.Journal(), station.OpenCount()));
        (Open, History, Journal, OpenCount) = result;
    }

    private async Task Execute(Func<Task> work)
    {
        if (Busy) return;
        Busy = true;
        try { await work(); }
        catch (Exception ex)
        {
            Log.Error(ex, "Bedienvorgang fehlgeschlagen");
            Status = "Fehler: " + ex.Message;
        }
        finally { Busy = false; }
    }

    private bool HasName() => !string.IsNullOrWhiteSpace(InputName);
    private bool CanRename() => SelectedNode != null && HasName();
    private bool CanAddChild() => CanRename() && Hierarchy.ChildOf(SelectedNode!.Asset.Kind) != null;
    private bool HasSource() => SelectedNode != null;
    private bool HasAlarm() => SelectedAlarm != null;

    [RelayCommand(CanExecute = nameof(HasName))]
    private Task AddRoot() => Add(null);
    [RelayCommand(CanExecute = nameof(CanAddChild))]
    private Task AddChild() => Add(SelectedNode!.Asset.Id);
    private Task Add(long? parent) => Execute(async () =>
    {
        var name = InputName;
        var added = await Task.Run(() => station.Add(parent, name));
        InputName = "";
        await LoadAsync(added.Id);
        Status = $"{added.Kind} angelegt: {added.Name}";
    });

    [RelayCommand(CanExecute = nameof(CanRename))]
    private Task Rename() => Execute(async () =>
    {
        var id = SelectedNode!.Asset.Id;
        var name = InputName;
        await Task.Run(() => station.Rename(id, name));
        InputName = "";
        await LoadAsync(id);
        Status = "Name gespeichert.";
    });

    [RelayCommand(CanExecute = nameof(HasSource))]
    private Task Simulate() => Execute(async () =>
    {
        var signal = simulator.Emit(SelectedNode!.Asset.Id, SignalKind);
        var id = await Task.Run(() => station.Receive(signal));
        await ReadEvents();
        Status = $"Simulationsmeldung #{id} gespeichert.";
    });

    [RelayCommand(CanExecute = nameof(HasAlarm))]
    private Task Acknowledge() => Execute(async () =>
    {
        var id = SelectedAlarm!.Id;
        var changed = await Task.Run(() => station.Acknowledge(id, Environment.UserName));
        await ReadEvents();
        Status = changed ? $"Meldung #{id} quittiert." : $"Meldung #{id} war bereits quittiert.";
    });

    [RelayCommand]
    private Task Refresh() => Execute(async () => { await ReadEvents(); Status = "Meldungen aktualisiert."; });

    private bool HasPendingImport() => PendingImport is not null;

    public Task ExportStructure(string path) => Execute(async () =>
    {
        var (json, count) = await Task.Run(() =>
        {
            var assets = station.Assets();
            return (StructureFile.Serialize(assets), assets.Count);
        });
        var temp = path + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temp, json);
            File.Move(temp, path, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        Status = $"{count} Objekte exportiert: {path}";
    });

    public Task PreviewStructure(string path) => Execute(async () =>
    {
        PendingImport = null;
        try
        {
            if (new FileInfo(path).Length > StructureFile.MaxBytes)
                throw new StructureFormatException([$"Die Datei überschreitet {StructureFile.MaxBytes / 1_000_000} MB."]);
            var text = await File.ReadAllTextAsync(path);
            var nodes = await Task.Run(() => StructureFile.Parse(text));
            var plan = await Task.Run(() => station.PreviewStructure(nodes));
            var lines = new List<string>
            {
                $"{plan.AdditionCount} neue Objekte, {plan.ExistingCount} bereits vorhanden (bleiben unverändert)."
            };
            lines.AddRange(plan.AddedPaths.Take(15).Select(x => "+ " + x));
            if (plan.AdditionCount > 15) lines.Add($"… und {plan.AdditionCount - 15} weitere.");
            ImportSummary = string.Join(Environment.NewLine, lines);
            if (plan.AdditionCount > 0) PendingImport = nodes;
            Status = plan.AdditionCount > 0
                ? $"Prüfung erfolgreich: {plan.AdditionCount} neue Objekte bereit zur Übernahme."
                : "Prüfung erfolgreich: Es gibt nichts zu übernehmen.";
        }
        catch (StructureFormatException e)
        {
            ImportSummary = "Die Datei wurde abgelehnt. Es wurde nichts verändert." + Environment.NewLine +
                string.Join(Environment.NewLine, e.Problems.Select(x => "• " + x));
            Status = $"Strukturdatei abgelehnt ({e.Problems.Count} Hinweise).";
        }
    });

    [RelayCommand(CanExecute = nameof(HasPendingImport))]
    private Task ApplyImport() => Execute(async () =>
    {
        var nodes = PendingImport!;
        var plan = await Task.Run(() => station.ImportStructure(nodes));
        var added = plan.AdditionCount;
        PendingImport = null;
        Log.Information("Struktur importiert: {Added} neue Objekte durch {Operator}", added, Environment.UserName);
        ImportSummary = $"Übernommen: {added} neue Objekte angelegt. Vorhandene Objekte blieben unverändert.";
        await LoadAsync();
        Status = $"Strukturimport abgeschlossen: {added} neue Objekte.";
    });

    [RelayCommand]
    private Task More(string view) => Execute(async () =>
    {
        int count;
        if (view == "journal")
        {
            var cursor = Journal.LastOrDefault()?.Id;
            var page = await Task.Run(() => station.Journal(cursor));
            Journal = Journal.Concat(page).ToList();
            count = page.Count;
        }
        else
        {
            bool openOnly = view == "open";
            var rows = openOnly ? Open : History;
            var cursor = rows.LastOrDefault()?.Id;
            var page = await Task.Run(() => station.Alarms(openOnly, cursor));
            if (openOnly) Open = rows.Concat(page).ToList(); else History = rows.Concat(page).ToList();
            count = page.Count;
        }
        Status = count == 0 ? "Keine weiteren Einträge." : $"{count} weitere Einträge geladen.";
    });
}
