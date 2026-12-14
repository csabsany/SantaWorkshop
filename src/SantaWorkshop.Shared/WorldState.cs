namespace SantaWorkshop.Shared;

public static class SimConstants
{
    public const int MapWidth = 150;
    public const int MapHeight = 150;
    public const int InitialElves = 20;
    public const int TicksPerDay = 24;
    // Ages are set from the active world's settings by the simulation engine.
    public static int AdultAgeDays { get; set; } = 28;

    public static int ToddlerAgeDays => Math.Max(4, AdultAgeDays * 10 / 28);
    public const int MaxEvents = 1500;
    public const int VisionRadius = 6;

    /// <summary>How far an elf with a bow can shoot at prey, in tiles.</summary>
    public const int BowRange = 4;
    public static readonly DateTime Epoch = new(1, 12, 1);

    public static readonly string[] Syllables = ["ba", "bo", "ka", "ki", "la", "mi", "ra", "zu"];
}

public class WorldState
{
    public int Version { get; set; } = 1;

    public int Seed { get; set; }

    public int Width { get; set; } = SimConstants.MapWidth;

    public int Height { get; set; } = SimConstants.MapHeight;

    public TileType[] Tiles { get; set; } = [];

    public long Tick { get; set; }

    public SimulationSettings Settings { get; set; } = new();

    public List<Elf> Elves { get; set; } = [];

    public List<ResourcePile> Piles { get; set; } = [];

    public List<Building> Buildings { get; set; } = [];

    public List<Field> Fields { get; set; } = [];

    public List<Animal> Animals { get; set; } = [];

    public List<Settlement> Settlements { get; set; } = [];

    public List<WorldEvent> Events { get; set; } = [];

    public List<StatsSample> History { get; set; } = [];

    public List<WordOrigin> WordOrigins { get; set; } = [];

    public List<LexiconEra> Lexicon { get; set; } = [];

    public List<Family> Families { get; set; } = [];

    public List<Tradition> Traditions { get; set; } = [];

    public List<GatheringRecord> Gatherings { get; set; } = [];

    public List<string> Milestones { get; set; } = [];

    public int TotalBorn { get; set; }

    public int TotalDied { get; set; }

    public Guid? AdmiredElfId { get; set; }

    public int Day => (int)(Tick / SimConstants.TicksPerDay);

    public int Hour => (int)(Tick % SimConstants.TicksPerDay);

    public DateTime Now => SimConstants.Epoch.AddHours(Tick);

    public TileType TileAt(int x, int y) => Tiles[y * Width + x];

    public void SetTile(int x, int y, TileType type) => Tiles[y * Width + x] = type;

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public Elf? FindElf(Guid id)
    {
        foreach (var elf in Elves)
        {
            if (elf.Id == id)
            {
                return elf;
            }
        }

        return null;
    }
}
