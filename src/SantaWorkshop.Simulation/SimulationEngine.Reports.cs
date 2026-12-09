using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

public record WordUsage(string Word, Concept Concept, int Speakers, string? Inventor, int? Day, string? DerivedFrom, bool IsCommon);

public sealed partial class SimulationEngine
{
    /// <summary>Words currently spoken fluently by at least one living elf, most widespread first.</summary>
    public IReadOnlyList<WordUsage> GetWordUsage()
    {
        var speakers = new Dictionary<(string Word, Concept Concept), int>();
        foreach (var elf in World.Elves)
        {
            foreach (var word in elf.Vocabulary.Words)
            {
                if (word.Confidence >= Vocabulary.FluentThreshold)
                {
                    var key = (word.Word, word.Concept);
                    speakers[key] = speakers.GetValueOrDefault(key) + 1;
                }
            }
        }

        var common = World.Lexicon.Where(l => l.UntilDay is null).Select(l => (l.Word, l.Concept)).ToHashSet();
        return speakers
            .Select(kv =>
            {
                var origin = FindOrigin(kv.Key.Word, kv.Key.Concept);
                return new WordUsage(kv.Key.Word, kv.Key.Concept, kv.Value, origin?.InventorName, origin?.Day,
                    origin?.DerivedFrom, common.Contains(kv.Key));
            })
            .OrderByDescending(w => w.Speakers)
            .ThenBy(w => w.Word)
            .ToList();
    }

    public string? NameOf(Guid? id) => id is { } value ? World.FindElf(value)?.Name : null;

    public string? FamilyName(Guid? id) => id is { } value ? World.Families.FirstOrDefault(f => f.Id == value)?.Name : null;

    public Elf? ElfNear(int x, int y, int radius)
    {
        Elf? best = null;
        var bestDistance = radius + 1;
        foreach (var elf in World.Elves)
        {
            var distance = Distance(elf.X, elf.Y, x, y);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = elf;
            }
        }

        return best;
    }
}
