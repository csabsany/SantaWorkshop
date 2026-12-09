namespace SantaWorkshop.Shared;

public class ResourcePile
{
    public Guid Id { get; set; }

    public int X { get; set; }

    public int Y { get; set; }

    public ResourceType Type { get; set; }

    public int Amount { get; set; }

    public int CreatedDay { get; set; }

    public bool FromSky { get; set; }

    public bool Discovered { get; set; }
}

public class Building
{
    public Guid Id { get; set; }

    public BuildingType Type { get; set; }

    public string Name { get; set; } = "";

    public int X { get; set; }

    public int Y { get; set; }

    public int WoodRequired { get; set; }

    public int WoodDelivered { get; set; }

    public int StoneRequired { get; set; }

    public int StoneDelivered { get; set; }

    /// <summary>For houses: the family that lives here.</summary>
    public Guid? OwnerFamilyId { get; set; }

    public bool Completed { get; set; }

    public Guid FounderId { get; set; }

    public int FoundedDay { get; set; }

    public int CompletedDay { get; set; }

    public Dictionary<ResourceType, int> Inventory { get; set; } = [];

    public List<Guid> Builders { get; set; } = [];

    public int Count(ResourceType type) => Inventory.TryGetValue(type, out var n) ? n : 0;

    public void Add(ResourceType type, int amount) => Inventory[type] = Count(type) + amount;

    public bool Take(ResourceType type, int amount = 1)
    {
        if (Count(type) < amount)
        {
            return false;
        }

        Inventory[type] = Count(type) - amount;
        return true;
    }

    public int FoodStored
    {
        get
        {
            var total = 0;
            foreach (var (type, count) in Inventory)
            {
                if (FoodInfo.IsFood(type))
                {
                    total += count;
                }
            }

            return total;
        }
    }

    public double Progress => WoodRequired + StoneRequired == 0
        ? 1
        : (double)(Math.Min(WoodDelivered, WoodRequired) + Math.Min(StoneDelivered, StoneRequired)) / (WoodRequired + StoneRequired);

    public bool NeedsWood => !Completed && WoodDelivered < WoodRequired;

    public bool NeedsStone => !Completed && StoneDelivered < StoneRequired;

    public static TileType TileFor(BuildingType type) => type switch
    {
        BuildingType.Storage => TileType.Storage,
        BuildingType.Workshop => TileType.Workshop,
        BuildingType.Bakery => TileType.Bakery,
        BuildingType.House => TileType.House,
        BuildingType.Wall => TileType.Wall,
        BuildingType.Shrine => TileType.Shrine,
        BuildingType.Castle => TileType.Castle,
        _ => TileType.ChristmasTree
    };
}

/// <summary>A cluster of buildings the chronicle recognises as a village or town.</summary>
public class Settlement
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public SettlementKind Kind { get; set; }

    public int X { get; set; }

    public int Y { get; set; }

    public int FoundedDay { get; set; }

    public int Buildings { get; set; }

    public int LastSeenDay { get; set; }
}

public class Family
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public int FoundedDay { get; set; }

    public int AnnouncedSize { get; set; }
}

public class WordOrigin
{
    public string Word { get; set; } = "";

    public Concept Concept { get; set; }

    public Guid InventorId { get; set; }

    public string InventorName { get; set; } = "";

    public int Day { get; set; }

    /// <summary>The word this one drifted from, if it emerged through mispronunciation.</summary>
    public string? DerivedFrom { get; set; }

    public int AnnouncedSpeakers { get; set; }

    public int PeakSpeakers { get; set; }

    public int LastSpokenDay { get; set; }
}

/// <summary>The word a majority of elves use for a concept during a period of history.</summary>
public class LexiconEra
{
    public Concept Concept { get; set; }

    public string Word { get; set; } = "";

    public int FromDay { get; set; }

    public int? UntilDay { get; set; }
}

public class Tradition
{
    public int Hour { get; set; }

    public string Description { get; set; } = "";

    public int StartedDay { get; set; }

    public int LastObservedDay { get; set; }

    public bool Active { get; set; } = true;
}

public record GatheringRecord(int Day, int Hour, int Attendees);

public record WorldEvent(
    long Tick,
    int Day,
    EventCategory Category,
    EventImportance Importance,
    string Message,
    string? Key = null,
    string[]? Args = null
);

/// <summary>One utterance from one elf to another, kept for observers (not saved).</summary>
public record Conversation(
    long Tick,
    Guid SpeakerId,
    string SpeakerName,
    Guid ListenerId,
    string ListenerName,
    string Word,
    Concept Concept,
    bool Understood,
    bool SharedPlace,
    bool Invented
);

public record StatsSample(
    int Day,
    int Population,
    double AverageHappiness,
    double AverageHunger,
    int KnownWords,
    int Families,
    int Buildings
);
