namespace SantaWorkshop.Shared;

public record MemoryEntry(
    DateTime Timestamp,
    string EventType,
    Guid RelatedElf,
    string Description,
    double EmotionalValue
);

public static class MemoryTypes
{
    public const string FoundFood = "Found food";
    public const string ReceivedGift = "Received a gift";
    public const string MetElf = "Met another elf";
    public const string WasAttacked = "Was attacked";
    public const string FoundLocation = "Found a new location";
    public const string Danger = "Danger";
    public const string Starving = "Starving";
    public const string LostFriend = "Lost a friend";
    public const string Built = "Built something";
    public const string Gathering = "Gathering";
    public const string Child = "Child born";
    public const string SharedFood = "Shared food";
    public const string SkyGift = "Gift from the sky";
}

/// <summary>A bounded memory store. Emotional memories survive longer than neutral ones.</summary>
public class MemorySystem
{
    public const int Capacity = 40;

    public List<MemoryEntry> Entries { get; set; } = [];

    public void Add(MemoryEntry entry)
    {
        Entries.Add(entry);
        if (Entries.Count <= Capacity)
        {
            return;
        }

        // Forget the least emotional memory among the older half.
        var candidates = Entries.Count / 2;
        var forgetIndex = 0;
        var weakest = double.MaxValue;
        for (var i = 0; i < candidates; i++)
        {
            var strength = Math.Abs(Entries[i].EmotionalValue);
            if (strength < weakest)
            {
                weakest = strength;
                forgetIndex = i;
            }
        }

        Entries.RemoveAt(forgetIndex);
    }

    public IEnumerable<MemoryEntry> Recent(int count) =>
        Entries.Skip(Math.Max(0, Entries.Count - count)).Reverse();

    public int Count(string eventType) => Entries.Count(e => e.EventType == eventType);

    /// <summary>Weighted average of emotional values, with newer memories weighted more strongly.</summary>
    public double Mood()
    {
        if (Entries.Count == 0)
        {
            return 0;
        }

        double sum = 0, weights = 0;
        for (var i = 0; i < Entries.Count; i++)
        {
            var weight = 1.0 + i;
            sum += Entries[i].EmotionalValue * weight;
            weights += weight;
        }

        return sum / weights;
    }
}
