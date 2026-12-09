using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

/// <summary>
/// Runs the world. Each tick executes, for every elf:
/// UpdateNeeds → ProcessMemories → MakeDecision → Move → Interact → Communicate,
/// followed by CreateEvents for world-level analysis.
/// </summary>
public sealed partial class SimulationEngine
{
    private readonly Random _rng;
    private readonly Dictionary<Guid, double> _influence = [];

    public SimulationEngine(WorldState world, int? seed = null)
    {
        World = world;
        _rng = new Random(seed ?? HashCode.Combine(world.Seed, world.Tick, Environment.TickCount));
        ApplySettings(announce: false);
        RebuildComponents();
        RecomputeInfluence();
    }

    public WorldState World { get; }

    /// <summary>Increments whenever terrain tiles change so renderers can refresh cached backgrounds.</summary>
    public int TerrainVersion { get; private set; }

    public event Action<WorldEvent>? EventLogged;

    public static SimulationEngine CreateNew(int seed, SimulationSettings? settings = null) =>
        new(WorldGenerator.Generate(seed, settings), seed);

    /// <summary>The adjustable rules of the world. Call <see cref="ApplySettings"/> after changing them.</summary>
    public SimulationSettings Settings => World.Settings;

    /// <summary>Validates the settings and makes them take effect; logs a chronicle entry if requested.</summary>
    public void ApplySettings(bool announce)
    {
        World.Settings.Normalize();
        SimConstants.AdultAgeDays = World.Settings.AdultAgeDays;
        if (announce)
        {
            Log(EventCategory.Player, EventImportance.Normal, "player.settings", $"§pop.{World.Settings.Preset}");
        }
    }

    private double FertilityFactor => World.Settings.Fertility;

    private double FoodFactor => World.Settings.WildFood;

    public int MaxPopulation => World.Settings.MaxPopulation;

    /// <summary>Map area relative to the original 100×100 world, so nature scales with the land.</summary>
    private double AreaScale => World.Width * World.Height / 10000.0;

    public void Tick()
    {
        World.Tick++;
        RebuildPileGrid();
        UpdateEnvironment();
        UpdateAnimals();
        RefreshWolves();

        foreach (var elf in World.Elves.ToArray())
        {
            if (!elf.IsAlive)
            {
                continue;
            }

            UpdateNeeds(elf);
            if (!elf.IsAlive)
            {
                continue;
            }

            ProcessMemories(elf);
            MakeDecision(elf);
            Move(elf);
            Interact(elf);
            Communicate(elf);
        }

        CreateEvents();
    }

    public double InfluenceOf(Guid id) => _influence.TryGetValue(id, out var value) ? value : 0;

    // ---------------------------------------------------------------- Player actions

    public void DropCookies(int x, int y) => PlayerDrop(x, y, ResourceType.Cookie, 8, "player.cookies");

    public void AddMagic(int x, int y) => PlayerDrop(x, y, ResourceType.Magic, 4, "player.magic");

    public void SpawnGift(int x, int y) => PlayerDrop(x, y, ResourceType.Gift, 3, "player.gift");

    public void SpawnTool(int x, int y) => PlayerDrop(x, y, ResourceType.Tool, 2, "player.tool");

    private void PlayerDrop(int x, int y, ResourceType type, int amount, string key)
    {
        x = Math.Clamp(x, 0, World.Width - 1);
        y = Math.Clamp(y, 0, World.Height - 1);
        var pile = AddPile(x, y, type, amount, fromSky: true);
        if (pile is null)
        {
            return;
        }

        Log(EventCategory.Player, EventImportance.Minor, key, pile.X.ToString(), pile.Y.ToString());
        AnswerAtShrine(pile.X, pile.Y);
        var concept = ConceptFor(type);
        foreach (var elf in World.Elves)
        {
            if (Distance(elf.X, elf.Y, pile.X, pile.Y) <= 8)
            {
                Remember(elf, MemoryTypes.SkyGift, Guid.Empty, $"Saw {Describe(type)} fall from the sky", 0.35);
                LearnPlace(elf, concept, pile.X, pile.Y, heard: false);
            }
        }
    }

    // ---------------------------------------------------------------- Environment

    /// <summary>
    /// A gift that falls near a shrine while elves are gathered there feels like an answer from the sky.
    /// The elves cannot know the player exists; this is how belief can take root.
    /// </summary>
    private void AnswerAtShrine(int x, int y)
    {
        var shrine = World.Buildings.FirstOrDefault(b => b.Completed && b.Type == BuildingType.Shrine && Distance(b.X, b.Y, x, y) <= 8);
        if (shrine is null)
        {
            return;
        }

        var worshippers = World.Elves.Where(e => e.Action == ElfAction.Gathering && e.TargetId == shrine.Id
                                                 && Distance(e.X, e.Y, shrine.X, shrine.Y) <= 3).ToList();
        if (worshippers.Count < 2)
        {
            return;
        }

        foreach (var elf in worshippers)
        {
            elf.Happiness = Math.Min(1, elf.Happiness + 0.2);
            Remember(elf, "Answered", Guid.Empty, "The sky answered at the shrine", 0.8);
            elf.GatheringHabit[World.Hour] = Math.Min(1, (elf.GatheringHabit.TryGetValue(World.Hour, out var h) ? h : 0) + 0.3);
        }

        var first = Milestone("sky-answered");
        Log(EventCategory.Society, first ? EventImportance.Major : EventImportance.Minor,
            first ? "sky.answered.first" : "sky.answered", worshippers.Count.ToString(), shrine.Name);
    }

    private void UpdateEnvironment()
    {
        var plantPiles = 0;
        var magicPiles = 0;
        foreach (var pile in World.Piles)
        {
            if (FoodInfo.IsPlantFood(pile.Type))
            {
                plantPiles++;
            }
            else if (pile.Type == ResourceType.Magic && !pile.FromSky)
            {
                magicPiles++;
            }
        }

        // Berries, mushrooms and nuts grow in forests; nuts at the sunny forest edge.
        var attempts = (int)Math.Round(8 * AreaScale * FoodFactor);
        var plantCap = 300 * AreaScale * FoodFactor;
        for (var attempt = 0; attempt < attempts && plantPiles < plantCap; attempt++)
        {
            var x = _rng.Next(World.Width);
            var y = _rng.Next(World.Height);
            if (World.TileAt(x, y) != TileType.Forest || PileAt(x, y) is not null)
            {
                continue;
            }

            var roll = _rng.NextDouble();
            var type = roll < 0.55 ? ResourceType.Berry
                : roll < 0.8 ? ResourceType.Mushroom
                : CountNeighbours(x, y, TileType.Snow) > 0 ? ResourceType.Nut : ResourceType.Berry;
            AddPile(x, y, type, 1 + _rng.Next(type == ResourceType.Nut ? 2 : 3), fromSky: false);
            plantPiles++;
        }

        // Natural Christmas magic occasionally condenses on ice.
        if (magicPiles < 10 * AreaScale && _rng.NextDouble() < 0.06 * AreaScale)
        {
            var x = _rng.Next(World.Width);
            var y = _rng.Next(World.Height);
            if (World.TileAt(x, y) == TileType.Ice && PileAt(x, y) is null)
            {
                AddPile(x, y, ResourceType.Magic, 1, fromSky: false);
            }
        }

        // Forests slowly regrow next to existing trees.
        if (_rng.NextDouble() < 0.08)
        {
            var x = _rng.Next(1, World.Width - 1);
            var y = _rng.Next(1, World.Height - 1);
            if (World.TileAt(x, y) == TileType.Snow && PileAt(x, y) is null && CountNeighbours(x, y, TileType.Forest) >= 2)
            {
                World.SetTile(x, y, TileType.Forest);
                TerrainVersion++;
            }
        }
    }

    private int CountNeighbours(int x, int y, TileType type)
    {
        var count = 0;
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dy != 0) && World.InBounds(x + dx, y + dy) && World.TileAt(x + dx, y + dy) == type)
                {
                    count++;
                }
            }
        }

        return count;
    }

    // ---------------------------------------------------------------- Helpers

    private Guid NewId()
    {
        Span<byte> bytes = stackalloc byte[16];
        _rng.NextBytes(bytes);
        return new Guid(bytes);
    }

    internal static int Distance(int x1, int y1, int x2, int y2) => Math.Max(Math.Abs(x1 - x2), Math.Abs(y1 - y2));

    internal static int Distance(Elf a, Elf b) => Distance(a.X, a.Y, b.X, b.Y);

    private bool Chance(double probability) => _rng.NextDouble() < probability;

    private void Log(EventCategory category, EventImportance importance, string key, params string[] args)
    {
        var entry = new WorldEvent(World.Tick, World.Day, category, importance, Texts.Format(Texts.English, key, args), key, args);
        World.Events.Add(entry);
        if (World.Events.Count > SimConstants.MaxEvents)
        {
            // Keep major history forever-ish; drop the oldest minor/normal events first.
            var index = World.Events.FindIndex(e => e.Importance != EventImportance.Major);
            World.Events.RemoveAt(index >= 0 ? index : 0);
        }

        EventLogged?.Invoke(entry);
    }

    /// <summary>Returns true the first time a milestone key is reached.</summary>
    private bool Milestone(string key)
    {
        if (World.Milestones.Contains(key))
        {
            return false;
        }

        World.Milestones.Add(key);
        return true;
    }

    private void Remember(Elf elf, string type, Guid related, string description, double emotion) =>
        elf.Memory.Add(new MemoryEntry(World.Now, type, related, description, emotion));

    private bool LearnPlace(Elf elf, Concept concept, int x, int y, bool heard)
    {
        foreach (var place in elf.KnownPlaces)
        {
            if (place.Concept == concept && Distance(place.X, place.Y, x, y) <= 3)
            {
                place.Day = World.Day;
                if (!heard)
                {
                    place.Heard = false;
                }

                return false;
            }
        }

        elf.KnownPlaces.Add(new KnownPlace { Concept = concept, X = x, Y = y, Day = World.Day, Heard = heard });
        var sameConcept = elf.KnownPlaces.Where(p => p.Concept == concept).ToList();
        if (sameConcept.Count > 4)
        {
            elf.KnownPlaces.Remove(sameConcept.MinBy(p => p.Day)!);
        }

        return true;
    }

    private void ForgetPlace(Elf elf, Concept concept, int x, int y) =>
        elf.KnownPlaces.RemoveAll(p => p.Concept == concept && Distance(p.X, p.Y, x, y) <= 3);

    private ResourcePile?[] _pileGrid = [];

    /// <summary>Indexes piles by tile once per tick, so lookups and vision checks don't scan every pile.</summary>
    private void RebuildPileGrid()
    {
        if (_pileGrid.Length != World.Width * World.Height)
        {
            _pileGrid = new ResourcePile?[World.Width * World.Height];
        }
        else
        {
            Array.Clear(_pileGrid);
        }

        foreach (var pile in World.Piles)
        {
            _pileGrid[pile.Y * World.Width + pile.X] = pile;
        }
    }

    private ResourcePile? PileAt(int x, int y)
    {
        if (_pileGrid.Length == 0)
        {
            RebuildPileGrid();
        }

        // Piles emptied during this tick stay in the grid until the next rebuild; treat them as gone.
        var pile = _pileGrid[y * World.Width + x];
        return pile is { Amount: > 0 } ? pile : null;
    }

    /// <summary>Visits every pile within a square radius, using the tile index.</summary>
    private IEnumerable<ResourcePile> PilesAround(int x, int y, int radius)
    {
        if (_pileGrid.Length == 0)
        {
            RebuildPileGrid();
        }

        for (var py = Math.Max(0, y - radius); py <= Math.Min(World.Height - 1, y + radius); py++)
        {
            for (var px = Math.Max(0, x - radius); px <= Math.Min(World.Width - 1, x + radius); px++)
            {
                var pile = _pileGrid[py * World.Width + px];
                if (pile is { Amount: > 0 })
                {
                    yield return pile;
                }
            }
        }
    }

    private ResourcePile? AddPile(int x, int y, ResourceType type, int amount, bool fromSky)
    {
        for (var radius = 0; radius <= 4; radius++)
        {
            for (var dy = -radius; dy <= radius; dy++)
            {
                for (var dx = -radius; dx <= radius; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                    {
                        continue;
                    }

                    var px = x + dx;
                    var py = y + dy;
                    if (!World.InBounds(px, py) || IsBuildingTile(px, py) || BuildingAt(px, py) is not null)
                    {
                        continue;
                    }

                    var existing = PileAt(px, py);
                    if (existing is not null && existing.Type == type)
                    {
                        existing.Amount += amount;
                        existing.FromSky |= fromSky;
                        return existing;
                    }

                    if (existing is null)
                    {
                        var pile = new ResourcePile
                        {
                            Id = NewId(), X = px, Y = py, Type = type, Amount = amount, CreatedDay = World.Day, FromSky = fromSky
                        };
                        World.Piles.Add(pile);
                        if (_pileGrid.Length == World.Width * World.Height)
                        {
                            _pileGrid[py * World.Width + px] = pile;
                        }

                        return pile;
                    }
                }
            }
        }

        return null;
    }

    private bool IsBuildingTile(int x, int y) => World.TileAt(x, y) is not (TileType.Snow or TileType.Forest or TileType.Ice);

    private Building? BuildingAt(int x, int y)
    {
        foreach (var building in World.Buildings)
        {
            if (building.X == x && building.Y == y)
            {
                return building;
            }
        }

        return null;
    }

    private Building? FindBuilding(Guid? id)
    {
        if (id is null)
        {
            return null;
        }

        foreach (var building in World.Buildings)
        {
            if (building.Id == id)
            {
                return building;
            }
        }

        return null;
    }

    private ResourcePile? FindPile(Guid? id)
    {
        if (id is null)
        {
            return null;
        }

        foreach (var pile in World.Piles)
        {
            if (pile.Id == id)
            {
                return pile;
            }
        }

        return null;
    }

    private static bool IsFood(ResourceType type) => FoodInfo.IsFood(type);

    internal static Concept ConceptFor(ResourceType type) => type switch
    {
        _ when FoodInfo.IsFood(type) => Concept.Food,
        ResourceType.Magic => Concept.Energy,
        ResourceType.Gift => Concept.Gift,
        ResourceType.Tool => Concept.Tool,
        _ => Concept.Forest
    };

    internal static string Describe(ResourceType type) => type switch
    {
        ResourceType.Cookie => "cookies",
        ResourceType.Berry => "berries",
        ResourceType.Mushroom => "mushrooms",
        ResourceType.Nut => "nuts",
        ResourceType.Meat => "meat",
        ResourceType.Stone => "stone",
        ResourceType.Magic => "Christmas magic",
        ResourceType.Wood => "wood",
        ResourceType.Gift => "gifts",
        _ => "tools"
    };
}
