using System.IO;
using AMCore.Application;
using AMCore.Domain;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Windows.Media;
using Serilog;

namespace AMCore.Desktop;

public sealed partial class TreeItem(Asset asset) : ObservableObject
{
    [ObservableProperty] private bool expanded;
    [ObservableProperty] private bool selected;
    public Asset Asset { get; } = asset;
    public List<TreeItem> Children { get; } = [];
}

public sealed partial class StationViewModel(IStation station) : ObservableObject
{
    private Session session = new("", StationRole.Betrachter, "");
    private readonly Dictionary<string, string> settings = new();
    [ObservableProperty] private IReadOnlyList<TreeItem> roots = [];
    [ObservableProperty] private IReadOnlyList<Alarm> open = [];
    [ObservableProperty] private IReadOnlyList<Alarm> history = [];
    public string LastAction => Journal.FirstOrDefault() is { } last ? $"{last.LocalTime:HH:mm:ss}   {last.Action}   ·   {last.Actor}" : "Kein Journaleintrag";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(LastAction))] private IReadOnlyList<JournalEntry> journal = [];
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

    [ObservableProperty] private string inputName = "";
    [ObservableProperty] private string areaName = "";
    [ObservableProperty] private SignalKind signalKind = SignalKind.Brand;
    [ObservableProperty] private int openCount;
    [ObservableProperty] private int emergencyCount;
    [ObservableProperty] private int activeCount;
    [ObservableProperty] private AlarmDetail? detail;
    [ObservableProperty] private ObservableCollection<Alarm> stack = [];
    [ObservableProperty] private string account = Environment.UserName;
    [ObservableProperty] private string confirmation = "";
    [ObservableProperty] private string password = "";
    [ObservableProperty] private string sessionText = "Nicht angemeldet";
    [ObservableProperty] private string noteText = "";
    [ObservableProperty] private string companyName = "AMCore Sicherheit";
    [ObservableProperty] private string workplaceName = "Arbeitsplatz 1";
    [ObservableProperty] private string accentKey = "petrol";
    [ObservableProperty] private bool audioEnabled = true;
    [ObservableProperty] private bool compactMode;
    [ObservableProperty] private int refreshSeconds;
    [ObservableProperty] private IReadOnlyList<Session> users = [];
    [ObservableProperty] private IReadOnlyList<JournalEntry> audit = [];
    [ObservableProperty] private IReadOnlyList<PlanTemplate> plans = [];
    [ObservableProperty] private SignalKind planKind = SignalKind.Brand;
    [ObservableProperty] private bool scopedPlan;
    [ObservableProperty] private string planText = "";
    [ObservableProperty] private string newAccount = "";
    [ObservableProperty] private string newPassword = "";
    [ObservableProperty] private StationRole newRole = StationRole.Operator;
    [ObservableProperty] private string selectedUser = "";
    [ObservableProperty] private StationRole selectedRole = StationRole.Operator;
    [ObservableProperty] private string filterText = "";
    [ObservableProperty] private bool showEmergenciesOnly;
    [ObservableProperty] private Brush accentBrush = new SolidColorBrush(Color.FromRgb(0x4F, 0xC3, 0xB1));
    [ObservableProperty] private string status = "Bereit";
    [ObservableProperty] private string importSummary = "Noch keine Strukturdatei geprüft.";
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(ApplyImportCommand))] private IReadOnlyList<StructureNode>? pendingImport;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Available))] private bool busy;
    private IReadOnlyList<Asset> currentAssets = [];
    private IReadOnlyList<AreaAssignment> currentAreaAssignments = [];
    public bool Available => !Busy;
    public IntakeChannel[] Channels { get; } = [IntakeChannel.Telefon, IntakeChannel.Funk, IntakeChannel.VorOrt, IntakeChannel.EMail];
    [ObservableProperty] private IntakeChannel channel = IntakeChannel.Telefon;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(RecordReportCommand))] private string report = "";
    public SignalKind[] Kinds { get; } = Enum.GetValues<SignalKind>();
    public string Source => SelectedNode?.Asset.Name ?? "Objekt im Anlagenbaum auswählen";
    public string ChildLabel => Hierarchy.ChildOf(SelectedNode?.Asset.Kind)?.ToString() ?? "Keine Unterebene";
    public StationRole[] Roles { get; } = Enum.GetValues<StationRole>();
    public bool IsAdmin => session.IsAdmin;
    public bool HasSelection => SelectedAlarm != null;
    public bool CanActOnSelection => HasSelection && CanOperate;
    public bool CanOperate => session.CanOperate;
    public string CurrentOperator => session.Name;
    public string DetailTitle => Detail is null ? "Keine Meldung ausgewählt" : $"#{Detail.Alarm.Id} · {Detail.Alarm.Kind} · {Detail.Alarm.SourcePath}";
    public bool HasOpenSteps => Detail?.Steps.Any(x => x.State == StepState.Ausstehend) == true;

    private void NotifyRights()
    {
        OnPropertyChanged(nameof(IsAdmin));
        AddRootCommand.NotifyCanExecuteChanged();
        AddChildCommand.NotifyCanExecuteChanged();
        RenameCommand.NotifyCanExecuteChanged();
        ApplyImportCommand.NotifyCanExecuteChanged();
        MoveCommand.NotifyCanExecuteChanged();
        ArchiveCommand.NotifyCanExecuteChanged();
        RestoreCommand.NotifyCanExecuteChanged();
        CreateAreaCommand.NotifyCanExecuteChanged();
        RenameAreaCommand.NotifyCanExecuteChanged();
        DeleteAreaCommand.NotifyCanExecuteChanged();
        AssignAreaCommand.NotifyCanExecuteChanged();
        UnassignAreaCommand.NotifyCanExecuteChanged();

        OnPropertyChanged(nameof(CanOperate));
        OnPropertyChanged(nameof(CanActOnSelection));
        RecordReportCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CurrentOperator));
    }

    partial void OnSelectedNodeChanged(TreeItem? value)
    {
        OnPropertyChanged(nameof(Source));
        OnPropertyChanged(nameof(ChildLabel));
        AddChildCommand.NotifyCanExecuteChanged();
        RenameCommand.NotifyCanExecuteChanged();
        RecordReportCommand.NotifyCanExecuteChanged();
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
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(CanActOnSelection));
        if (value == null) { Detail = null; OnPropertyChanged(nameof(DetailTitle)); OnPropertyChanged(nameof(HasOpenSteps)); }
        if (value is not null) LoadDetail(value.Id);
    }

    partial void OnFilterTextChanged(string value) => ApplyFilter();
    partial void OnShowEmergenciesOnlyChanged(bool value) => ApplyFilter();

    private void LoadDetail(long alarmId)
    {
        try
        {
            Detail = station.Detail(alarmId);
            OnPropertyChanged(nameof(DetailTitle));
            OnPropertyChanged(nameof(HasOpenSteps));
        }
        catch (Exception e) { Status = "Detail konnte nicht geladen werden: " + e.Message; }
    }

    private void ApplyFilter()
    {
        var rows = Open.AsEnumerable();
        if (ShowEmergenciesOnly) rows = rows.Where(x => x.Priority == Priority.Notfall);
        if (!string.IsNullOrWhiteSpace(FilterText))
            rows = rows.Where(x => x.SourcePath.Contains(FilterText.Trim(), StringComparison.OrdinalIgnoreCase) ||
                x.Kind.ToString().Contains(FilterText.Trim(), StringComparison.OrdinalIgnoreCase));
        var id = SelectedAlarm?.Id;
        Stack = new ObservableCollection<Alarm>(rows);
        SelectedAlarm = Stack.FirstOrDefault(x => x.Id == id);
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
        var result = await Task.Run(() => (station.Alarms(true, count: Math.Max(100, Open.Count)), station.Alarms(false), station.Journal(), station.Counts()));
        (Open, History, Journal, (OpenCount, ActiveCount, EmergencyCount)) = result;
        ApplyFilter();
        if (SelectedAlarm is not null) LoadDetail(SelectedAlarm.Id);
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

    private bool HasName() => IsAdmin && !string.IsNullOrWhiteSpace(InputName);
    private bool CanRename() => SelectedNode != null && HasName();
    private bool CanAddChild() => CanRename() && Hierarchy.ChildOf(SelectedNode!.Asset.Kind) != null;
    private bool CanRecord() => CanOperate && SelectedNode != null && !string.IsNullOrWhiteSpace(Report);

    private bool CanMove() => IsAdmin && SelectedNode != null && SelectedNode.Asset.Kind != NodeKind.Kunde && SelectedMoveTarget != null;
    private bool CanArchive() => IsAdmin && SelectedNode != null;
    private bool CanRestore() => IsAdmin && SelectedArchiveRoot != null;
    private bool HasAreaName() => IsAdmin && !string.IsNullOrWhiteSpace(AreaName);
    private bool CanRenameArea() => SelectedArea != null && HasAreaName();
    private bool CanDeleteArea() => IsAdmin && SelectedArea != null;
    private bool CanAssignArea() => IsAdmin && SelectedNode != null && SelectedArea != null &&
        currentAreaAssignments.All(x => x.AssetId != SelectedNode.Asset.Id || x.AreaId != SelectedArea.Id);
    private bool CanUnassignArea() => IsAdmin && SelectedAreaAssignment != null;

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
        var added = await Task.Run(() => station.Add(session, parent, name));
        InputName = "";
        await LoadAsync(added.Id);
        Status = $"{added.Kind} angelegt: {added.Name}";
    });

    [RelayCommand(CanExecute = nameof(CanRename))]
    private Task Rename() => Execute(async () =>
    {
        var id = SelectedNode!.Asset.Id;
        var name = InputName;
        await Task.Run(() => station.Rename(session, id, name));
        InputName = "";
        await LoadAsync(id);
        Status = "Name gespeichert.";
    });

    [RelayCommand(CanExecute = nameof(CanMove))]
    private Task Move() => Execute(async () =>
    {
        var asset = SelectedNode!.Asset;
        var target = SelectedMoveTarget!;
        await Task.Run(() => station.Move(asset.Id, target.Id, session));
        await LoadAsync(asset.Id);
        Status = $"{asset.Kind} verschoben nach {target.Name}.";
    });

    [RelayCommand(CanExecute = nameof(CanArchive))]
    private Task Archive() => Execute(async () =>
    {
        var asset = SelectedNode!.Asset;
        await Task.Run(() => station.Archive(asset.Id, session));
        await LoadAsync(asset.ParentId);
        Status = $"{asset.Kind} archiviert: {asset.Name}";
    });

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private Task Restore() => Execute(async () =>
    {
        var asset = SelectedArchiveRoot!;
        await Task.Run(() => station.Restore(asset.Id, session));
        SelectedArchiveRoot = null;
        await LoadAsync(asset.Id);
        Status = $"{asset.Kind} wiederhergestellt: {asset.Name}";
    });

    [RelayCommand(CanExecute = nameof(HasAreaName))]
    private Task CreateArea() => Execute(async () =>
    {
        var created = await Task.Run(() => station.CreateArea(AreaName, session));
        AreaName = "";
        await LoadAreas(created.Id);
        Status = $"Bereich angelegt: {created.Name}";
    });

    [RelayCommand(CanExecute = nameof(CanRenameArea))]
    private Task RenameArea() => Execute(async () =>
    {
        var area = SelectedArea!;
        await Task.Run(() => station.RenameArea(area.Id, AreaName, session));
        AreaName = "";
        await LoadAreas(area.Id);
        Status = $"Bereich umbenannt: {SelectedArea!.Name}";
    });

    [RelayCommand(CanExecute = nameof(CanDeleteArea))]
    private Task DeleteArea() => Execute(async () =>
    {
        var area = SelectedArea!;
        await Task.Run(() => station.DeleteArea(area.Id, session));
        await LoadAreas();
        Status = $"Bereich gelöscht: {area.Name}";
    });

    [RelayCommand(CanExecute = nameof(CanAssignArea))]
    private Task AssignArea() => Execute(async () =>
    {
        var asset = SelectedNode!.Asset;
        var area = SelectedArea!;
        await Task.Run(() => station.AssignArea(asset.Id, area.Id, session));
        await LoadAreas(area.Id);
        Status = $"Bereich {area.Name} dem Objekt {asset.Name} zugeordnet.";
    });

    [RelayCommand(CanExecute = nameof(CanUnassignArea))]
    private Task UnassignArea() => Execute(async () =>
    {
        var assignment = SelectedAreaAssignment!;
        await Task.Run(() => station.UnassignArea(assignment.AssetId, assignment.AreaId, session));
        await LoadAreas(assignment.AreaId);
        Status = $"Bereichszuordnung entfernt: {assignment.AssetPath}";
    });

    [RelayCommand(CanExecute = nameof(CanRecord))]
    private Task RecordReport() => Execute(async () =>
    {
        var source = SelectedNode!.Asset.Id;
        var id = await Task.Run(() => station.RecordReport(session, source, SignalKind, Channel, Report));
        Report = "";
        await ReadEvents();
        Status = $"Meldung #{id} erfasst.";
    });

    [RelayCommand]
    private Task Refresh() => Execute(async () => { await ReadEvents(); Status = "Meldungen aktualisiert."; });

    [RelayCommand]
    private Task SetupAccount() => Execute(async () =>
    {
        await Task.Run(() => station.SetInitialPassword(Account, Password, Confirmation));
        Confirmation = "";
        Status = "Kennwort eingerichtet. Jetzt anmelden.";
    });

    [RelayCommand]
    private Task SignIn() => Execute(async () =>
    {
        var next = await Task.Run(() => station.SignIn(Account, Password));
        station.SignOut(session);
        session = next;
        SessionText = $"{session.Name} · {session.Role}";
        Password = "";
        NotifyRights();
        await LoadAdministration();
        Status = $"Angemeldet als {session.Name}.";
    });

    [RelayCommand]
    private Task SignOut() => Execute(() =>
    {
        station.SignOut(session);
        session = new Session("", StationRole.Betrachter, "");
        SessionText = "Nicht angemeldet";
        NotifyRights();
        Status = "Abgemeldet.";
        return Task.CompletedTask;
    });

    private async Task LoadAdministration()
    {
        var (users, plans, audit, stored) = await Task.Run(() => (station.Users(), station.Plans(), station.Audit(), station.Settings()));
        (Users, Plans, Audit) = (users, plans, audit);
        settings.Clear();
        foreach (var key in StationSettings.Allowed)
            settings[key] = stored.FirstOrDefault(x => x.Key == key)?.Value ?? StationSettings.Default(key);
        CompanyName = settings[StationSettings.Company];
        WorkplaceName = settings[StationSettings.StationName];
        AudioEnabled = settings[StationSettings.AudioEnabled] == "true";
        CompactMode = settings[StationSettings.Compact] == "true";
        RefreshSeconds = int.TryParse(settings[StationSettings.AutoRefresh], out var seconds) ? seconds : 0;
        AccentKey = settings[StationSettings.Accent];
        AccentBrush = new SolidColorBrush(AccentKey switch
        {
            "blau" => Color.FromRgb(0x5F, 0xA8, 0xD3),
            "bernstein" => Color.FromRgb(0xE0, 0xA9, 0x4F),
            _ => Color.FromRgb(0x4F, 0xC3, 0xB1)
        });
    }

    [RelayCommand]
    private Task BeginWork() => Execute(async () =>
    {
        if (SelectedAlarm?.Id is not long id) return;
        await Task.Run(() => station.BeginWork(session, id));
        await ReadEvents();
        Status = $"Meldung #{id} in Bearbeitung.";
    });

    [RelayCommand]
    private Task AddNote() => Execute(async () =>
    {
        if (SelectedAlarm?.Id is not long id) return;
        await Task.Run(() => station.AddNote(session, id, NoteText));
        NoteText = "";
        await ReadEvents();
        Status = "Notiz gespeichert.";
    });

    [RelayCommand]
    private Task CompleteStep(long stepId) => Execute(async () =>
    {
        if (SelectedAlarm?.Id is not long id) return;
        await Task.Run(() => station.CompleteStep(session, id, stepId));
        await ReadEvents();
        Status = "Maßnahme erledigt.";
    });

    [RelayCommand]
    private Task CompleteAlarm() => Execute(async () =>
    {
        if (SelectedAlarm?.Id is not long id) return;
        await Task.Run(() => station.CompleteAlarm(session, id, NoteText));
        NoteText = "";
        await ReadEvents();
        Status = $"Meldung #{id} abgeschlossen.";
    });

    [RelayCommand]
    private Task SavePlan() => Execute(async () =>
    {
        var steps = PlanText.Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line =>
            {
                var parts = line.Split('|');
                var due = parts.Length > 1 && int.TryParse(parts[1].Trim(), out var minutes) ? minutes : 0;
                return new PlanStep(0, parts[0].Trim(), due);
            }).ToList();
        long? scope = ScopedPlan ? SelectedNode?.Asset.Id ?? throw new InvalidOperationException("Bitte einen Kunden oder ein Objekt auswählen.") : null;
        await Task.Run(() => station.SavePlan(session, PlanKind, steps, scope));
        await LoadAdministration();
        Status = $"Maßnahmenplan {PlanKind} gespeichert.";
    });

    [RelayCommand]
    private Task CreateUser() => Execute(async () =>
    {
        await Task.Run(() => station.CreateUser(session, NewAccount, NewRole, NewPassword));
        NewAccount = "";
        NewPassword = "";
        await LoadAdministration();
        Status = "Benutzer angelegt.";
    });

    [RelayCommand]
    private Task ApplyRole() => Execute(async () =>
    {
        if (string.IsNullOrEmpty(SelectedUser)) return;
        await Task.Run(() => station.SetRole(session, SelectedUser, SelectedRole));
        await LoadAdministration();
        Status = "Rolle gespeichert.";
    });

    [RelayCommand]
    private Task SaveSettings() => Execute(async () =>
    {
        var values = new Dictionary<string, string>
        {
            [StationSettings.Company] = CompanyName,
            [StationSettings.StationName] = WorkplaceName,
            [StationSettings.AudioEnabled] = AudioEnabled ? "true" : "false",
            [StationSettings.Compact] = CompactMode ? "true" : "false",
            [StationSettings.AutoRefresh] = RefreshSeconds.ToString(),
            [StationSettings.Accent] = AccentKey
        };
        foreach (var (key, value) in values) await Task.Run(() => station.SaveSetting(session, key, value));
        await LoadAdministration();
        Status = "Einstellungen gespeichert.";
    });

    public Task CreateBackup(string folder) => Execute(async () =>
    {
        var file = await Task.Run(() => station.Backup(session, folder));
        Status = $"Sicherung erstellt: {file}";
    });

    private bool HasPendingImport() => IsAdmin && PendingImport is not null;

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
        var plan = await Task.Run(() => station.ImportStructure(session, nodes));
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
            if (openOnly) { Open = rows.Concat(page).ToList(); ApplyFilter(); }
            else History = rows.Concat(page).ToList();
            count = page.Count;
        }
        Status = count == 0 ? "Keine weiteren Einträge." : $"{count} weitere Einträge geladen.";

    });

}
