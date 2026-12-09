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
        RecomputeInfluence();
    }

    public WorldState World { get; }

    /// <summary>Increments whenever terrain tiles change so renderers can refresh cached backgrounds.</summary>
    public int TerrainVersion { get; private set; }

    public event Action<WorldEvent>? EventLogged;

    public static SimulationEngine CreateNew(int seed) => new(WorldGenerator.Generate(seed), seed);

    public void Tick()
    {
        World.Tick++;
        UpdateEnvironment();
        UpdateAnimals();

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

    private void UpdateEnvironment()
    {
        var berryPiles = 0;
        var magicPiles = 0;
        foreach (var pile in World.Piles)
        {
            if (pile.Type == ResourceType.Berry)
            {
                berryPiles++;
            }
            else if (pile.Type == ResourceType.Magic && !pile.FromSky)
            {
                magicPiles++;
            }
        }

        // Berries grow in forests.
        for (var attempt = 0; attempt < 5 && berryPiles < 220; attempt++)
        {
            var x = _rng.Next(World.Width);
            var y = _rng.Next(World.Height);
            if (World.TileAt(x, y) == TileType.Forest && PileAt(x, y) is null)
            {
                AddPile(x, y, ResourceType.Berry, 1 + _rng.Next(3), fromSky: false);
                berryPiles++;
            }
        }

        // Natural Christmas magic occasionally condenses on ice.
        if (magicPiles < 10 && _rng.NextDouble() < 0.06)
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

    private ResourcePile? PileAt(int x, int y)
    {
        foreach (var pile in World.Piles)
        {
            if (pile.X == x && pile.Y == y)
            {
                return pile;
            }
        }

        return null;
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

    private static bool IsFood(ResourceType type) => type is ResourceType.Berry or ResourceType.Cookie;

    internal static Concept ConceptFor(ResourceType type) => type switch
    {
        ResourceType.Cookie or ResourceType.Berry => Concept.Food,
        ResourceType.Magic => Concept.Energy,
        ResourceType.Gift => Concept.Gift,
        ResourceType.Tool => Concept.Tool,
        _ => Concept.Forest
    };

    internal static string Describe(ResourceType type) => type switch
    {
        ResourceType.Cookie => "cookies",
        ResourceType.Berry => "berries",
        ResourceType.Magic => "Christmas magic",
        ResourceType.Wood => "wood",
        ResourceType.Gift => "gifts",
        _ => "tools"
    };
}
