using SantaWorkshop.Shared;
using SantaWorkshop.Simulation;

namespace SantaWorkshop.Simulation.Tests;

public class SimulationTests
{
    private static SimulationEngine RunDays(int seed, int days)
    {
        var engine = SimulationEngine.CreateNew(seed);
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
        var engine = RunDays(4, 250);

        Assert.Contains(engine.World.Events, e => e.Key == "farm.discovered");
        Assert.True(engine.World.Elves.Count(e => e.KnowsFarming) >= 3);
        Assert.Contains(engine.World.Fields, f => !f.Wild && f.FarmerId is not null);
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

        engine.SpawnWolf(tree.X + 2, tree.Y);
        for (var i = 0; i < 40 * SimConstants.TicksPerDay; i++)
        {
            engine.Tick();
        }

        Assert.Contains(engine.World.Events, e => e.Key is "wolf.attack" or "wolf.kill" or "wolf.repelled.first" or "wolf.repelled");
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
