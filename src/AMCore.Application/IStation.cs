using AMCore.Domain;

namespace AMCore.Application;

public interface IStation
{
    void Initialize();
    IReadOnlyList<Asset> Assets();
    Asset Add(long? parentId, string name);
    void Rename(long id, string name);
    StructurePlan PreviewStructure(IReadOnlyList<StructureNode> nodes);
    StructurePlan ImportStructure(IReadOnlyList<StructureNode> nodes);
    long Receive(SimulatedSignal signal);
    bool Acknowledge(long id, string actor);
    IReadOnlyList<Alarm> Alarms(bool openOnly, long? beforeId = null, int count = 100);
    int OpenCount();
    IReadOnlyList<JournalEntry> Journal(long? beforeId = null, int count = 100);
}
