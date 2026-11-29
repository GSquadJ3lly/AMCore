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
    [ObservableProperty] private IReadOnlyList<Asset> archiveRoots = [];
    [ObservableProperty] private IReadOnlyList<Asset> moveTargets = [];
    [ObservableProperty] private IReadOnlyList<Area> areas = [];
    [ObservableProperty] private IReadOnlyList<AreaAssignment> areaAssignments = [];
    [ObservableProperty] private TreeItem? selectedNode;
    [ObservableProperty] private Asset? selectedMoveTarget;
    [ObservableProperty] private Asset? selectedArchiveRoot;
    [ObservableProperty] private Area? selectedArea;
    [ObservableProperty] private AreaAssignment? selectedAreaAssignment;
    [ObservableProperty] private Alarm? selectedAlarm;
    [ObservableProperty] private IReadOnlyList<JournalEntry> selectedAlarmJournal = [];
    [ObservableProperty] private string inputName = "";
    [ObservableProperty] private string areaName = "";
    [ObservableProperty] private SignalKind signalKind = SignalKind.Brand;
    [ObservableProperty] private int openCount;
    [ObservableProperty] private string status = "Bereit";
    [ObservableProperty] private string importSummary = "Noch keine Strukturdatei geprüft.";
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(ApplyImportCommand))] private IReadOnlyList<StructureNode>? pendingImport;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Available))] private bool busy;
    private IReadOnlyList<Asset> currentAssets = [];
    private IReadOnlyList<AreaAssignment> currentAreaAssignments = [];
    public bool Available => !Busy;
    public SignalKind[] Kinds { get; } = Enum.GetValues<SignalKind>();
    public string Source => SelectedNode?.Asset.Name ?? "Objekt im Anlagenbaum auswählen";
    public string ChildLabel => Hierarchy.ChildOf(SelectedNode?.Asset.Kind)?.ToString() ?? "Keine Unterebene";
    public string AlarmSelection => SelectedAlarm is null ? "Keine Meldung ausgewählt" : $"Meldung #{SelectedAlarm.Id}";
    public string AlarmObjectPath => SelectedAlarm?.SourcePath ?? "—";
    public string AlarmKind => SelectedAlarm?.Kind.ToString() ?? "—";
    public string AlarmPriority => SelectedAlarm?.Priority.ToString() ?? "—";
    public string AlarmReceived => SelectedAlarm?.LocalTime.ToString("dd.MM.yyyy HH:mm:ss") ?? "—";
    public string AlarmStatus => SelectedAlarm?.Status ?? "—";
    public IReadOnlyList<string> ActionRecommendations => MeasuresFor(SelectedAlarm?.Kind);

    partial void OnSelectedNodeChanged(TreeItem? value)
    {
        OnPropertyChanged(nameof(Source));
        OnPropertyChanged(nameof(ChildLabel));
        AddChildCommand.NotifyCanExecuteChanged();
        RenameCommand.NotifyCanExecuteChanged();
        SimulateCommand.NotifyCanExecuteChanged();
        ArchiveCommand.NotifyCanExecuteChanged();
        AssignAreaCommand.NotifyCanExecuteChanged();
        UpdateMoveTargets();
    }
    partial void OnSelectedMoveTargetChanged(Asset? value) => MoveCommand.NotifyCanExecuteChanged();
    partial void OnSelectedArchiveRootChanged(Asset? value) => RestoreCommand.NotifyCanExecuteChanged();
    partial void OnSelectedAreaChanged(Area? value)
    {
        UpdateAreaView();
        RenameAreaCommand.NotifyCanExecuteChanged();
        DeleteAreaCommand.NotifyCanExecuteChanged();
        AssignAreaCommand.NotifyCanExecuteChanged();
    }
    partial void OnSelectedAreaAssignmentChanged(AreaAssignment? value) => UnassignAreaCommand.NotifyCanExecuteChanged();
    partial void OnAreaNameChanged(string value)
    {
        CreateAreaCommand.NotifyCanExecuteChanged();
        RenameAreaCommand.NotifyCanExecuteChanged();
    }
    partial void OnInputNameChanged(string value)
    {
        AddRootCommand.NotifyCanExecuteChanged();
        AddChildCommand.NotifyCanExecuteChanged();
        RenameCommand.NotifyCanExecuteChanged();
    }
    partial void OnSelectedAlarmChanged(Alarm? value)
    {
        AcknowledgeCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(AlarmSelection));
        OnPropertyChanged(nameof(AlarmObjectPath));
        OnPropertyChanged(nameof(AlarmKind));
        OnPropertyChanged(nameof(AlarmPriority));
        OnPropertyChanged(nameof(AlarmReceived));
        OnPropertyChanged(nameof(AlarmStatus));
        OnPropertyChanged(nameof(ActionRecommendations));
        SelectedAlarmJournal = value is null ? [] : Journal.Where(x => x.AlarmId == value.Id).Take(50).ToList();
    }

    public async Task LoadAsync(long? focusId = null)
    {
        var allAssets = await Task.Run(() => station.Assets(includeArchived: true));
        currentAssets = allAssets.Where(x => !x.IsArchived).ToList();
        var byId = allAssets.ToDictionary(x => x.Id);
        ArchiveRoots = allAssets.Where(x => x.ArchiveRootId == x.Id &&
            (x.ParentId is not long parentId || byId[parentId].ArchiveRootId is null)).ToList();
        SelectedArchiveRoot = null;
        var assets = currentAssets;
        var nodes = assets.ToDictionary(x => x.Id, x => new TreeItem(x));
        foreach (var item in nodes.Values)
            if (item.Asset.ParentId is long parent) nodes[parent].Children.Add(item);
        TreeItem? focus = null;
        if (focusId is long id && nodes.TryGetValue(id, out focus))
        {
            focus.Selected = true;
            var ancestor = focus.Asset.ParentId;
            while (ancestor is long parentId)
            {
                nodes[parentId].Expanded = true;
                ancestor = nodes[parentId].Asset.ParentId;
            }
        }
        Roots = nodes.Values.Where(x => x.Asset.ParentId == null).ToList();
        SelectedNode = focus;
        UpdateMoveTargets();
        await LoadAreas();
        await ReadEvents();
    }

    private async Task LoadAreas(long? selectedAreaId = null)
    {
        var result = await Task.Run(() => (station.Areas(), station.AreaAssignments()));
        Areas = result.Item1;
        currentAreaAssignments = result.Item2;
        var keepId = selectedAreaId ?? SelectedArea?.Id;
        SelectedArea = keepId is long id ? Areas.FirstOrDefault(x => x.Id == id) : null;
        UpdateAreaView();
    }

    private void UpdateAreaView()
    {
        AreaAssignments = SelectedArea is null
            ? currentAreaAssignments
            : currentAreaAssignments.Where(x => x.AreaId == SelectedArea.Id).ToList();
        if (SelectedAreaAssignment is not null &&
            AreaAssignments.All(x => x.AssetId != SelectedAreaAssignment.AssetId || x.AreaId != SelectedAreaAssignment.AreaId))
            SelectedAreaAssignment = null;
        UnassignAreaCommand.NotifyCanExecuteChanged();
        AssignAreaCommand.NotifyCanExecuteChanged();
    }

    private async Task ReadEvents()
    {
        var result = await Task.Run(() => (station.Alarms(true), station.Alarms(false), station.Journal(), station.OpenCount()));
        (Open, History, Journal, OpenCount) = result;
        SelectedAlarmJournal = SelectedAlarm is null ? [] : Journal.Where(x => x.AlarmId == SelectedAlarm.Id).Take(50).ToList();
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
    private bool CanMove() => SelectedNode != null && SelectedNode.Asset.Kind != NodeKind.Kunde && SelectedMoveTarget != null;
    private bool CanArchive() => SelectedNode != null;
    private bool CanRestore() => SelectedArchiveRoot != null;
    private bool HasAreaName() => !string.IsNullOrWhiteSpace(AreaName);
    private bool CanRenameArea() => SelectedArea != null && HasAreaName();
    private bool CanDeleteArea() => SelectedArea != null;
    private bool CanAssignArea() => SelectedNode != null && SelectedArea != null &&
        currentAreaAssignments.All(x => x.AssetId != SelectedNode.Asset.Id || x.AreaId != SelectedArea.Id);
    private bool CanUnassignArea() => SelectedAreaAssignment != null;

    private void UpdateMoveTargets()
    {
        if (SelectedNode is null)
        {
            MoveTargets = [];
            SelectedMoveTarget = null;
            MoveCommand.NotifyCanExecuteChanged();
            return;
        }
        var excluded = new HashSet<long> { SelectedNode.Asset.Id };
        var children = currentAssets.ToLookup(x => x.ParentId);
        var pending = new Stack<long>();
        pending.Push(SelectedNode.Asset.Id);
        while (pending.TryPop(out var id))
            foreach (var child in children[id])
            {
                excluded.Add(child.Id);
                pending.Push(child.Id);
            }
        MoveTargets = currentAssets.Where(x => !excluded.Contains(x.Id) &&
            x.Id != SelectedNode.Asset.ParentId && Hierarchy.ChildOf(x.Kind) == SelectedNode.Asset.Kind).ToList();
        if (SelectedMoveTarget is not null && MoveTargets.All(x => x.Id != SelectedMoveTarget.Id))
            SelectedMoveTarget = null;
        MoveCommand.NotifyCanExecuteChanged();
    }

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

    [RelayCommand(CanExecute = nameof(CanMove))]
    private Task Move() => Execute(async () =>
    {
        var asset = SelectedNode!.Asset;
        var target = SelectedMoveTarget!;
        await Task.Run(() => station.Move(asset.Id, target.Id, Environment.UserName));
        await LoadAsync(asset.Id);
        Status = $"{asset.Kind} verschoben nach {target.Name}.";
    });

    [RelayCommand(CanExecute = nameof(CanArchive))]
    private Task Archive() => Execute(async () =>
    {
        var asset = SelectedNode!.Asset;
        await Task.Run(() => station.Archive(asset.Id, Environment.UserName));
        await LoadAsync(asset.ParentId);
        Status = $"{asset.Kind} archiviert: {asset.Name}";
    });

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private Task Restore() => Execute(async () =>
    {
        var asset = SelectedArchiveRoot!;
        await Task.Run(() => station.Restore(asset.Id, Environment.UserName));
        SelectedArchiveRoot = null;
        await LoadAsync(asset.Id);
        Status = $"{asset.Kind} wiederhergestellt: {asset.Name}";
    });

    [RelayCommand(CanExecute = nameof(HasAreaName))]
    private Task CreateArea() => Execute(async () =>
    {
        var created = await Task.Run(() => station.CreateArea(AreaName, Environment.UserName));
        AreaName = "";
        await LoadAreas(created.Id);
        Status = $"Bereich angelegt: {created.Name}";
    });

    [RelayCommand(CanExecute = nameof(CanRenameArea))]
    private Task RenameArea() => Execute(async () =>
    {
        var area = SelectedArea!;
        await Task.Run(() => station.RenameArea(area.Id, AreaName, Environment.UserName));
        AreaName = "";
        await LoadAreas(area.Id);
        Status = $"Bereich umbenannt: {SelectedArea!.Name}";
    });

    [RelayCommand(CanExecute = nameof(CanDeleteArea))]
    private Task DeleteArea() => Execute(async () =>
    {
        var area = SelectedArea!;
        await Task.Run(() => station.DeleteArea(area.Id, Environment.UserName));
        await LoadAreas();
        Status = $"Bereich gelöscht: {area.Name}";
    });

    [RelayCommand(CanExecute = nameof(CanAssignArea))]
    private Task AssignArea() => Execute(async () =>
    {
        var asset = SelectedNode!.Asset;
        var area = SelectedArea!;
        await Task.Run(() => station.AssignArea(asset.Id, area.Id, Environment.UserName));
        await LoadAreas(area.Id);
        Status = $"Bereich {area.Name} dem Objekt {asset.Name} zugeordnet.";
    });

    [RelayCommand(CanExecute = nameof(CanUnassignArea))]
    private Task UnassignArea() => Execute(async () =>
    {
        var assignment = SelectedAreaAssignment!;
        await Task.Run(() => station.UnassignArea(assignment.AssetId, assignment.AreaId, Environment.UserName));
        await LoadAreas(assignment.AreaId);
        Status = $"Bereichszuordnung entfernt: {assignment.AssetPath}";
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
            return (StructureFile.Serialize(assets, station.AreaAssignments()), assets.Count);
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
            var areaCount = CountAreaAssignments(nodes);
            var lines = new List<string>
            {
                $"{plan.AdditionCount} neue Objekte, {plan.ExistingCount} bereits vorhanden (bleiben unverändert)."
            };
            if (areaCount > 0) lines.Add($"{areaCount} Bereichszuordnungen werden additiv abgeglichen.");
            lines.AddRange(plan.AddedPaths.Take(15).Select(x => "+ " + x));
            if (plan.AdditionCount > 15) lines.Add($"… und {plan.AdditionCount - 15} weitere.");
            ImportSummary = string.Join(Environment.NewLine, lines);
            if (plan.AdditionCount > 0 || areaCount > 0) PendingImport = nodes;
            Status = plan.AdditionCount > 0 || areaCount > 0
                ? $"Prüfung erfolgreich: {plan.AdditionCount} neue Objekte und Bereichszuordnungen bereit zur Übernahme."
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
        var areaCount = CountAreaAssignments(nodes);
        PendingImport = null;
        Log.Information("Struktur importiert: {Added} neue Objekte durch {Operator}", added, Environment.UserName);
        ImportSummary = $"Abgeglichen: {added} neue Objekte; {areaCount} Bereichszuordnungen additiv geprüft. Vorhandene Beziehungen blieben erhalten.";
        await LoadAsync();
        Status = $"Strukturimport abgeschlossen: {added} neue Objekte und {areaCount} Bereichszuordnungen geprüft.";
    });

    private static int CountAreaAssignments(IEnumerable<StructureNode> nodes) =>
        nodes.Sum(node => node.Areas.Count + CountAreaAssignments(node.Children));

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
        if (SelectedAlarm is not null)
            SelectedAlarmJournal = Journal.Where(x => x.AlarmId == SelectedAlarm.Id).Take(50).ToList();
    });

    private static IReadOnlyList<string> MeasuresFor(SignalKind? kind) => kind switch
    {
        SignalKind.Brand =>
        [
            "Pflicht: Objektinformation prüfen und Rückruf auslösen",
            "Pflicht: Feuerwehr/Intervention nach Maßnahmenplan informieren",
            "Optional: Benachrichtigung an Bereitschaft senden"
        ],
        SignalKind.Einbruch =>
        [
            "Pflicht: Verifikation laut Maßnahmenplan durchführen",
            "Pflicht: Interventionskraft disponieren",
            "Optional: Polizei nach Kundenfreigabe alarmieren"
        ],
        SignalKind.Überfall =>
        [
            "Pflicht: Sofortalarm gemäß Überfallplan starten",
            "Pflicht: Polizei ohne Verzögerung verständigen",
            "Pflicht: Lückenlose Protokollierung fortführen"
        ],
        SignalKind.Technik =>
        [
            "Pflicht: Störungsursache im Objektkontext prüfen",
            "Optional: Technischen Dienst benachrichtigen",
            "Optional: Wiedervorlage setzen"
        ],
        SignalKind.Störung =>
        [
            "Pflicht: Priorität und Auswirkung bewerten",
            "Optional: Kundenkontakt herstellen",
            "Optional: Maßnahme mit Kommentar abschließen"
        ],
        SignalKind.Sabotage =>
        [
            "Pflicht: Eskalation gemäß Sabotageplan einleiten",
            "Pflicht: Intervention veranlassen",
            "Pflicht: Alle Schritte im Protokoll dokumentieren"
        ],
        _ => ["Bitte Meldung auswählen, um Maßnahmen zu sehen."]
    };
}
