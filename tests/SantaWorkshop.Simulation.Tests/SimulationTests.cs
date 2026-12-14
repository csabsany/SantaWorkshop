using SantaWorkshop.Shared;
using SantaWorkshop.Simulation;

namespace SantaWorkshop.Simulation.Tests;

public class SimulationTests
{
    private static SimulationEngine RunDays(int seed, int days)
    {
        // A smaller map keeps the long-running tests fast; behaviour does not depend on map size.
        var engine = SimulationEngine.CreateNew(seed, new SimulationSettings { MapSize = 100 });
        for (var i = 0; i < days * SimConstants.TicksPerDay; i++)
        {
            engine.Tick();
        }

        return engine;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void LongRun_SocietySurvivesAndDevelops(int seed)
    {
        var engine = RunDays(seed, 250);
        var stats = engine.GetStatistics();

        Assert.True(stats.Population > 0, "the elves should not die out within 250 days");
        Assert.True(stats.TotalBorn > 0, "elves should reproduce");
        Assert.True(stats.Buildings > 1, "elves should build something beyond the first tree");
        Assert.NotEmpty(engine.World.Lexicon);
        Assert.Contains(engine.World.Elves, e => e.Generation > 0);
    }

    [Fact]
    public void Language_EmergesAndIsShared()
    {
        var engine = RunDays(7, 60);

        var shared = engine.GetWordUsage().Where(w => w.Speakers >= 3).ToList();
        Assert.NotEmpty(shared);
        Assert.All(shared, w => Assert.All(w.Word.Chunk(2), syllable =>
            Assert.Contains(new string(syllable), SimConstants.Syllables)));
    }

    [Fact]
    public void SaveAndLoad_RoundTripsWorldAndKeepsRunning()
    {
        var engine = RunDays(11, 40);
        var json = SaveSerializer.Serialize(engine.World);

        var restored = SaveSerializer.Deserialize(json);

        Assert.NotNull(restored);
        Assert.Equal(engine.World.Tick, restored.Tick);
        Assert.Equal(engine.World.Elves.Count, restored.Elves.Count);
        var original = engine.World.Elves[0];
        var copy = restored.Elves[0];
        Assert.Equal(original.Name, copy.Name);
        Assert.Equal(original.Vocabulary.Words.Count, copy.Vocabulary.Words.Count);
        Assert.Equal(original.Relationships.Opinions.Count, copy.Relationships.Opinions.Count);
        Assert.Equal(original.Memory.Entries.Count, copy.Memory.Entries.Count);
        Assert.Equal(engine.World.Tiles, restored.Tiles);

        var resumed = new SimulationEngine(restored);
        for (var i = 0; i < 5 * SimConstants.TicksPerDay; i++)
        {
            resumed.Tick();
        }

        Assert.True(resumed.World.Day >= 45);
    }

    [Fact]
    public void Events_AreLocalizedInBothLanguages_AndSomeAreEmergent()
    {
        var engine = RunDays(2, 50);
        var tree = engine.World.Buildings[0];
        engine.SpawnReindeer(tree.X + 4, tree.Y + 4);
        engine.SpawnWolf(tree.X + 10, tree.Y);
        for (var i = 0; i < 250 * SimConstants.TicksPerDay; i++)
        {
            engine.Tick();
        }

        Assert.All(engine.World.Events, entry =>
        {
            Assert.NotNull(entry.Key);
            var hungarian = Texts.Describe(Texts.Hungarian, entry);
            var english = Texts.Describe(Texts.English, entry);
            Assert.NotEqual(entry.Key, hungarian);
            Assert.Equal(entry.Message, english);
            Assert.DoesNotContain("§", hungarian);
        });
        Assert.Contains(engine.World.Events, Texts.IsEmergent);
        Assert.NotEmpty(engine.Conversations);
    }

    [Fact]
    public void Farming_IsDiscoveredFromWildBushesAndSpreads()
    {
        var engines = new[] { 4, 1, 2 }.Select(seed => RunDays(seed, 250)).ToList();

        Assert.Contains(engines, e => e.World.Events.Any(ev => ev.Key == "farm.discovered"));
        Assert.Contains(engines, e => e.World.Elves.Count(elf => elf.KnowsFarming) >= 3);
        Assert.Contains(engines, e => e.World.Fields.Any(f => !f.Wild && f.FarmerId is not null));
    }

    [Fact]
    public void Animals_ReindeerGetTamedAndWolvesThreatenElves()
    {
        var engine = RunDays(2, 40);
        var tree = engine.World.Buildings[0];
        engine.SpawnReindeer(tree.X + 3, tree.Y + 3);
        for (var i = 0; i < 80 * SimConstants.TicksPerDay; i++)
        {
            engine.Tick();
        }

        Assert.Contains(engine.World.Animals, a => a.Kind == AnimalKind.Reindeer && a.TamedBy is not null);

        var elf = engine.World.Elves.First(e => !e.IsChild);
        engine.SpawnWolf(elf.X + 2, elf.Y);
        for (var i = 0; i < 10 * SimConstants.TicksPerDay; i++)
        {
            engine.Tick();
        }

        Assert.Contains(engine.World.Elves, e => e.Memory.Entries.Any(m =>
            m.Description is "Saw a wolf" or "Attacked by a wolf" or "Drove away a wolf together"));
    }

    [Fact]
    public void Water_AndRock_AreNeverEntered_AndAnimalsStayOutOfWalls()
    {
        var engine = SimulationEngine.CreateNew(1);
        var world = engine.World;
        Assert.Contains(world.Tiles, t => t == TileType.Water);
        for (var day = 0; day < 150; day++)
        {
            for (var t = 0; t < SimConstants.TicksPerDay; t++)
            {
                engine.Tick();
            }

            Assert.All(world.Elves, e => Assert.DoesNotContain(world.TileAt(e.X, e.Y), new[] { TileType.Water, TileType.Rock }));
            Assert.All(world.Animals, a => Assert.DoesNotContain(world.TileAt(a.X, a.Y), new[] { TileType.Water, TileType.Rock, TileType.Wall }));
        }
    }

    [Fact]
    public void Hunting_IsDiscovered_AndVillagesForm()
    {
        var engines = new[] { 1, 2, 4 }.Select(seed => RunDays(seed, 200)).ToList();

        Assert.Contains(engines, e => e.World.Elves.Any(elf => elf.KnowsHunting));
        Assert.Contains(engines, e => e.World.Buildings.Any(b => b.Completed && b.Type == BuildingType.House));
        Assert.Contains(engines, e => e.World.Settlements.Count > 0);
    }

    [Fact]
    public void Bows_AreCraftedByHunters_AndSurviveSaving()
    {
        var engines = new[] { 1, 2, 4 }.Select(seed =>
        {
            var engine = RunDays(seed, 60);
            foreach (var elf in engine.World.Elves.Where(e => !e.IsChild))
            {
                elf.KnowsHunting = true;
                elf.HasTool = true;
                elf.Skills[Activity.Hunting] = 0.5;
            }

            var tree = engine.World.Buildings[0];
            for (var day = 0; day < 150; day++)
            {
                if (day % 25 == 0)
                {
                    // Keep prey around so hunting stays attractive while bows are crafted.
                    engine.SpawnLokatepe(tree.X + 6, tree.Y + 6);
                }

                for (var t = 0; t < SimConstants.TicksPerDay; t++)
                {
                    engine.Tick();
                }
            }

            return engine;
        }).ToList();

        var withBow = engines.FirstOrDefault(e => e.World.Elves.Any(elf => elf.HasBow));
        Assert.NotNull(withBow);
        Assert.Contains(withBow.World.Events, ev => ev.Key is "bow.first");

        var restored = SaveSerializer.Deserialize(SaveSerializer.Serialize(withBow.World))!;
        Assert.Contains(restored.Elves, e => e.HasBow);
    }

    [Fact]
    public void Settings_ShapeNewWorlds_AndSurviveSaving()
    {
        var settings = new SimulationSettings { MapSize = 80, InitialElves = 10 };
        settings.ApplyPreset(PopulationLevel.High);
        var engine = SimulationEngine.CreateNew(3, settings);

        Assert.Equal(80, engine.World.Width);
        Assert.Equal(80 * 80, engine.World.Tiles.Length);
        Assert.Equal(10, engine.World.Elves.Count);
        Assert.Equal(24, SimConstants.AdultAgeDays);

        var restored = SaveSerializer.Deserialize(SaveSerializer.Serialize(engine.World))!;
        Assert.Equal(PopulationLevel.High, restored.Settings.Preset);
        Assert.Equal(settings.Fertility, restored.Settings.Fertility);
        Assert.Equal(settings.MaxPopulation, restored.Settings.MaxPopulation);

        // Restore the default ages for the other tests sharing the static constants.
        _ = SimulationEngine.CreateNew(1);
    }

    [Fact]
    public void Deserialize_RejectsCorruptSave()
    {
        Assert.Null(SaveSerializer.Deserialize("{ not json"));
    }

    [Fact]
    public void PlayerDrop_CreatesSkyResourceAndLogsEvent()
    {
        var engine = SimulationEngine.CreateNew(5);
        var events = engine.World.Events.Count;

        engine.DropCookies(10, 10);

        var pile = Assert.Single(engine.World.Piles, p => p.Type == ResourceType.Cookie);
        Assert.True(pile.FromSky);
        Assert.Equal(8, pile.Amount);
        Assert.Equal(events + 1, engine.World.Events.Count);
        Assert.Equal(EventCategory.Player, engine.World.Events[^1].Category);
    }

    [Fact]
    public void Personality_InheritanceStaysWithinRange()
    {
        var rng = new Random(3);
        var a = new Personality { Curiosity = 0.6, Generosity = 0, Courage = 1, Sociability = 0.5, Intelligence = 0.2 };
        var b = new Personality { Curiosity = 0.8, Generosity = 0, Courage = 1, Sociability = 0.5, Intelligence = 0.4 };

        for (var i = 0; i < 200; i++)
        {
            var child = Personality.Inherit(a, b, rng);
            Assert.InRange(child.Curiosity, 0.6 - 0.08, 0.8 + 0.08);
            Assert.InRange(child.Generosity, 0, 0.08);
            Assert.InRange(child.Courage, 0.92, 1);
        }
    }
}
