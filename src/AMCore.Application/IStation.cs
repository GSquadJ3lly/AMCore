using AMCore.Domain;

namespace AMCore.Application;

public interface IStation
{
    void Initialize();
    IReadOnlyList<Asset> Assets(bool includeArchived = false);
    Asset Add(long? parentId, string name);
    void Rename(long id, string name);
    IReadOnlyList<Area> Areas();
    IReadOnlyList<AreaAssignment> AreaAssignments(long? assetId = null, long? areaId = null);
    Area CreateArea(string name, string actor);
    void RenameArea(long areaId, string name, string actor);
    void DeleteArea(long areaId, string actor);
    void AssignArea(long assetId, long areaId, string actor);
    void UnassignArea(long assetId, long areaId, string actor);
    void Move(long id, long? newParentId, string actor);
    void Archive(long id, string actor);
    void Restore(long id, string actor);
    StructurePlan PreviewStructure(IReadOnlyList<StructureNode> nodes);
    StructurePlan ImportStructure(IReadOnlyList<StructureNode> nodes);
    long Receive(SimulatedSignal signal);
    bool Acknowledge(long id, string actor);
    IReadOnlyList<Alarm> Alarms(bool openOnly, long? beforeId = null, int count = 100);
    int OpenCount();
    IReadOnlyList<JournalEntry> Journal(long? beforeId = null, int count = 100);
}
