using AMCore.Domain;

namespace AMCore.Application;

public interface IStation
{
    void Initialize();
    IReadOnlyList<Asset> Assets(bool includeArchived = false);
    Asset Add(Session admin, long? parentId, string name);
    void Rename(Session admin, long id, string name);
    IReadOnlyList<Area> Areas();
    IReadOnlyList<AreaAssignment> AreaAssignments(long? assetId = null, long? areaId = null);
    Area CreateArea(string name, Session admin);
    void RenameArea(long areaId, string name, Session admin);
    void DeleteArea(long areaId, Session admin);
    void AssignArea(long assetId, long areaId, Session admin);
    void UnassignArea(long assetId, long areaId, Session admin);
    void Move(long id, long? newParentId, Session admin);
    void Archive(long id, Session admin);
    void Restore(long id, Session admin);
    StructurePlan PreviewStructure(IReadOnlyList<StructureNode> nodes);
    StructurePlan ImportStructure(Session admin, IReadOnlyList<StructureNode> nodes);
    long RecordReport(Session session, long assetId, SignalKind kind, IntakeChannel channel, string report);
    (int Open, int Active, int Emergency) Counts();
    IReadOnlyList<Alarm> Alarms(bool openOnly, long? beforeId = null, int count = 100);
    int OpenCount();
    IReadOnlyList<JournalEntry> Journal(long? beforeId = null, int count = 100);

    // Sitzung und Rollen. Ohne Admin wird beim ersten Start ein lokaler Administrator für das Windows-Konto angelegt.
    void SetInitialPassword(string account, string password, string confirmation);
    void SignOut(Session session);
    Session SignIn(string account, string? password);
    bool HasUsers();
    IReadOnlyList<Session> Users();
    void CreateUser(Session admin, string account, StationRole role, string? password);
    void SetRole(Session admin, string account, StationRole role);

    // Operatormodul: Bearbeitung, Notiz und Maßnahmen.
    AlarmDetail Detail(long alarmId);
    bool BeginWork(Session session, long alarmId);
    void AddNote(Session session, long alarmId, string note);
    void CompleteStep(Session session, long alarmId, long stepId);
    void CompleteAlarm(Session session, long alarmId, string note);
    IReadOnlyList<PlanTemplate> Plans();
    void SavePlan(Session admin, SignalKind kind, IReadOnlyList<PlanStep> steps, long? scopeAssetId = null);

    // Administration: Einstellungen, Verlauf und Sicherung.
    IReadOnlyList<SettingEntry> Settings();
    void SaveSetting(Session admin, string key, string value);
    IReadOnlyList<JournalEntry> Audit(long? beforeId = null, int count = 100);
    string Backup(Session admin, string folder);
}
