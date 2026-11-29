using System.Text.Json;
using AMCore.Domain;

namespace AMCore.Application;

// Versionierter Speicher für Maßnahmenpläne. Die Position wird beim Schreiben neu vergeben.
public static class PlanBody
{
    public static string Write(IReadOnlyList<PlanStep> steps)
    {
        var normalized = new List<PlanStep>(steps.Count);
        foreach (var (step, index) in steps.Select((x, i) => (x, i)))
        {
            var text = TextRules.Free(step.Text, 500, required: true);
            if (step.DueMinutes is < 0 or > 10080) throw new ArgumentException("Frist je Schritt: 0 bis 10080 Minuten.");
            normalized.Add(new PlanStep(index + 1, text, step.DueMinutes));
        }
        return JsonSerializer.Serialize(normalized);
    }

    public static IReadOnlyList<PlanStep> Parse(string body)
    {
        try
        {
            var steps = JsonSerializer.Deserialize<List<PlanStep>>(body) ?? [];
            return steps.Select((x, i) => new PlanStep(i + 1, x.Text, x.DueMinutes)).ToList();
        }
        catch (JsonException e) { throw new InvalidOperationException("Der gespeicherte Maßnahmenplan ist beschädigt.", e); }
    }
}
