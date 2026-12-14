using System.Text.Json.Serialization;

namespace SantaWorkshop.Shared;

public class Elf
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Age in simulation days.</summary>
    public int Age { get; set; }

    /// <summary>0 = full, 1 = starving.</summary>
    public double Hunger { get; set; }

    /// <summary>0 = exhausted, 1 = fully rested.</summary>
    public double Energy { get; set; }

    public double Happiness { get; set; }

    public Personality Personality { get; set; } = new();

    public MemorySystem Memory { get; set; } = new();

    public Vocabulary Vocabulary { get; set; } = new();

    public RelationshipGraph Relationships { get; set; } = new();

    // --- Extended simulation state ---

    public double Health { get; set; } = 1;

    public int X { get; set; }

    public int Y { get; set; }

    public int MaxAge { get; set; }

    public int Generation { get; set; }

    public int BornDay { get; set; }

    public Guid? ParentA { get; set; }

    public Guid? ParentB { get; set; }

    public Guid? PartnerId { get; set; }

    public Guid? FamilyId { get; set; }

    /// <summary>Hat colour hue (0-360), blended from parents so lineages are visible on the map.</summary>
    public double Hue { get; set; }

    public ElfAction Action { get; set; }

    public int TargetX { get; set; }

    public int TargetY { get; set; }

    public Guid? TargetId { get; set; }

    public int ActionTicks { get; set; }

    public int ActionProgress { get; set; }

    public long LastSocialTick { get; set; }

    public long LastSpokeTick { get; set; }

    public int LastReproductionDay { get; set; } = -1000;

    public string? Utterance { get; set; }

    public Guid? UtteranceTo { get; set; }

    public long UtteranceTick { get; set; }

    public bool HasTool { get; set; }

    /// <summary>A crafted bow lets the elf hunt prey from several tiles away.</summary>
    public bool HasBow { get; set; }

    public bool KnowsFarming { get; set; }

    public bool KnowsHunting { get; set; }

    public ResourceType? LastFood { get; set; }

    /// <summary>Cached route (tile indices) toward the current target; recomputed after loading.</summary>
    [JsonIgnore]
    public List<int>? Path { get; set; }

    [JsonIgnore]
    public int PathTarget { get; set; } = -1;

    public Dictionary<ResourceType, int> Inventory { get; set; } = [];

    public List<KnownPlace> KnownPlaces { get; set; } = [];

    /// <summary>Strength of the habit to visit a gathering place at a given hour of day.</summary>
    public Dictionary<int, double> GatheringHabit { get; set; } = [];

    public Dictionary<Activity, double> Skills { get; set; } = [];

    public string? Role { get; set; }

    [JsonIgnore]
    public bool IsChild => Age < SimConstants.AdultAgeDays;

    [JsonIgnore]
    public bool IsToddler => Age < SimConstants.ToddlerAgeDays;

    [JsonIgnore]
    public bool IsAlive => Health > 0;

    public int Count(ResourceType type) => Inventory.TryGetValue(type, out var n) ? n : 0;

    public void AddItem(ResourceType type, int amount = 1) => Inventory[type] = Count(type) + amount;

    public bool TakeItem(ResourceType type, int amount = 1)
    {
        var have = Count(type);
        if (have < amount)
        {
            return false;
        }

        if (have == amount)
        {
            Inventory.Remove(type);
        }
        else
        {
            Inventory[type] = have - amount;
        }

        return true;
    }

    [JsonIgnore]
    public int FoodCarried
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

    [JsonIgnore]
    public int ItemsCarried => Inventory.Values.Sum();

    public double Skill(Activity activity) => Skills.TryGetValue(activity, out var value) ? value : 0;
}

/// <summary>A location an elf remembers in association with a concept.</summary>
public class KnownPlace
{
    public Concept Concept { get; set; }

    public int X { get; set; }

    public int Y { get; set; }

    public int Day { get; set; }

    /// <summary>True when learned from another elf instead of seen first-hand.</summary>
    public bool Heard { get; set; }
}
