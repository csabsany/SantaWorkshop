using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

public sealed partial class SimulationEngine
{
    private static readonly int[] AdoptionMilestones = [3, 5, 10, 20, 40, 80, 150];
    private static readonly int[] FamilyMilestones = [3, 5, 8, 12, 20, 30, 50];

    // ---------------------------------------------------------------- Buildings

    private bool TryProposeBuilding(Elf elf)
    {
        if (World.Buildings.Count(b => !b.Completed) >= 2)
        {
            return false;
        }

        var neighbours = World.Elves.Count(o => o != elf && Distance(elf, o) <= 10);
        if (neighbours < 2)
        {
            return false;
        }

        var type = ChooseBuildingNeed(elf, neighbours);
        if (type is null)
        {
            return false;
        }

        var spot = type == BuildingType.Wall ? SettlementCentre(elf) : FreeSpotNear(elf.X, elf.Y, 4, type == BuildingType.House ? 2 : 3);
        if (spot is null)
        {
            return false;
        }

        var nameConcept = type switch
        {
            BuildingType.Bakery => Concept.Food,
            BuildingType.Workshop => Concept.Tool,
            BuildingType.ChristmasTree => Concept.Friend,
            BuildingType.Wall => Concept.Danger,
            BuildingType.Shrine => Concept.Gift,
            _ => Concept.Home
        };
        var name = type == BuildingType.House && FamilyName(elf.FamilyId) is { } family
            ? family
            : NameGenerator.Capitalize(elf.Vocabulary.BestWordFor(nameConcept)?.Word ?? InventWord(elf, nameConcept, null));
        var (wood, stone) = type switch
        {
            BuildingType.Storage => (18, 0),
            BuildingType.Workshop => (22, 0),
            BuildingType.Bakery => (26, 0),
            BuildingType.House => (12, 0),
            BuildingType.Wall => (20, 30),
            BuildingType.Shrine => (15, 15),
            BuildingType.Castle => (35, 45),
            _ => (12, 0)
        };
        var site = new Building
        {
            Id = NewId(),
            Type = type.Value,
            Name = name,
            X = spot.Value.X,
            Y = spot.Value.Y,
            WoodRequired = wood,
            StoneRequired = stone,
            OwnerFamilyId = type == BuildingType.House ? elf.FamilyId : null,
            FounderId = elf.Id,
            FoundedDay = World.Day
        };
        World.Buildings.Add(site);
        LearnPlace(elf, Concept.Home, site.X, site.Y, heard: false);
        Log(EventCategory.Building, EventImportance.Normal, "build.start", elf.Name, $"§b.{site.Type}", site.Name);
        if (!BeginGatherWood(elf))
        {
            Idle(elf);
        }

        return true;
    }

    /// <summary>
    /// Every building answers a need the proposing elf itself perceives: a family without a roof, memories of
    /// wolf attacks, gifts that fell from the sky, a leader with a large village.
    /// </summary>
    private BuildingType? ChooseBuildingNeed(Elf elf, int neighbours)
    {
        const int reach = 24;
        int NearestOf(BuildingType type) => World.Buildings
            .Where(b => b.Type == type)
            .Select(b => Distance(elf.X, elf.Y, b.X, b.Y))
            .DefaultIfEmpty(int.MaxValue)
            .Min();

        var nearby = World.Buildings.Count(b => b.Completed && Distance(elf.X, elf.Y, b.X, b.Y) <= 10);
        var candidates = new List<BuildingType>();
        if (NearestOf(BuildingType.Storage) > reach && World.Day >= 3)
        {
            candidates.Add(BuildingType.Storage);
        }

        if (elf.FamilyId is { } familyId && !elf.IsChild
            && World.Elves.Count(e => e.FamilyId == familyId) >= 3
            && !World.Buildings.Any(b => b.Type == BuildingType.House && b.OwnerFamilyId == familyId))
        {
            candidates.Add(BuildingType.House);
        }

        if (NearestOf(BuildingType.Bakery) > reach && NearestOf(BuildingType.Storage) <= reach
            && (elf.KnownPlaces.Any(p => p.Concept == Concept.Energy) || elf.Memory.Count(MemoryTypes.Starving) > 0 || Chance(0.2)))
        {
            candidates.Add(BuildingType.Bakery);
        }

        if (NearestOf(BuildingType.Workshop) > reach && NearestOf(BuildingType.Storage) <= reach
            && (elf.HasTool || elf.Skill(Activity.Chopping) > 0.25 || Chance(0.15)))
        {
            candidates.Add(BuildingType.Workshop);
        }

        var fear = elf.Memory.Count(MemoryTypes.WasAttacked) + elf.Memory.Entries.Count(m => m.Description == "Saw a wolf");
        if (fear >= 2 && nearby >= 5 && NearestOf(BuildingType.Wall) > 15)
        {
            candidates.Add(BuildingType.Wall);
        }

        if (NearestOf(BuildingType.Shrine) > reach && World.Elves.Count >= 12
            && (elf.Memory.Count(MemoryTypes.SkyGift) >= 2 || World.Traditions.Any(t => t.Active)))
        {
            candidates.Add(BuildingType.Shrine);
        }

        if (World.AdmiredElfId == elf.Id && NearestOf(BuildingType.Castle) > 30 && nearby >= 8
            && NearestOf(BuildingType.Wall) <= 15 && World.Elves.Count >= 25)
        {
            candidates.Add(BuildingType.Castle);
        }

        if (neighbours >= 10 * World.Buildings.Count(b => b.Type == BuildingType.ChristmasTree && Distance(elf.X, elf.Y, b.X, b.Y) <= reach))
        {
            candidates.Add(BuildingType.ChristmasTree);
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        return Chance(0.7) ? candidates[0] : candidates[_rng.Next(candidates.Count)];
    }

    private (int X, int Y)? FreeSpotNear(int cx, int cy, int range, int spacing)
    {
        for (var attempt = 0; attempt < 25; attempt++)
        {
            var x = cx + _rng.Next(-range, range + 1);
            var y = cy + _rng.Next(-range, range + 1);
            if (World.InBounds(x, y) && World.TileAt(x, y) == TileType.Snow && PileAt(x, y) is null && FieldAt(x, y) is null
                && Reachable(cx, cy, x, y) && World.Buildings.All(b => Distance(b.X, b.Y, x, y) >= spacing))
            {
                return (x, y);
            }
        }

        return null;
    }

    private (int X, int Y)? SettlementCentre(Elf elf)
    {
        var around = World.Buildings.Where(b => b.Completed && Distance(elf.X, elf.Y, b.X, b.Y) <= 12).ToList();
        if (around.Count == 0)
        {
            return null;
        }

        var cx = (int)around.Average(b => b.X);
        var cy = (int)around.Average(b => b.Y);
        for (var radius = 0; radius <= 4; radius++)
        {
            if (FreeSpotNear(cx, cy, radius, 2) is { } spot)
            {
                return spot;
            }
        }

        return null;
    }

    /// <summary>A completed wall becomes a ring of wall tiles around the village. Elves pass through its gates; animals cannot.</summary>
    private void RaiseWallRing(Building wall)
    {
        var inside = World.Buildings.Where(b => b != wall && b.Completed && Distance(b.X, b.Y, wall.X, wall.Y) <= 12).ToList();
        var radius = Math.Clamp(inside.Select(b => Math.Sqrt(Math.Pow(b.X - wall.X, 2) + Math.Pow(b.Y - wall.Y, 2))).DefaultIfEmpty(3).Max() + 2.5, 5, 12);
        for (var y = (int)(wall.Y - radius - 1); y <= wall.Y + radius + 1; y++)
        {
            for (var x = (int)(wall.X - radius - 1); x <= wall.X + radius + 1; x++)
            {
                var distance = Math.Sqrt(Math.Pow(x - wall.X, 2) + Math.Pow(y - wall.Y, 2));
                if (Math.Abs(distance - radius) < 0.55 && World.InBounds(x, y)
                    && World.TileAt(x, y) is TileType.Snow or TileType.Forest or TileType.Ice
                    && FieldAt(x, y) is null && BuildingAt(x, y) is null)
                {
                    World.SetTile(x, y, TileType.Wall);
                }
            }
        }
    }

    private void CompleteBuilding(Building building)
    {
        building.Completed = true;
        building.CompletedDay = World.Day;
        if (building.Type == BuildingType.Wall)
        {
            RaiseWallRing(building);
        }
        else
        {
            World.SetTile(building.X, building.Y, Building.TileFor(building.Type));
        }

        TerrainVersion++;

        var first = Milestone($"first-building-{building.Type}");
        if (first && building.Type is BuildingType.Wall or BuildingType.Shrine or BuildingType.Castle)
        {
            Log(EventCategory.Building, EventImportance.Major, $"{building.Type.ToString().ToLowerInvariant()}.first",
                building.Name, building.Builders.Count.ToString());
        }
        else if (first)
        {
            Log(EventCategory.Building, EventImportance.Major, "build.first", $"§b.{building.Type}", building.Name, building.Builders.Count.ToString());
        }
        else
        {
            Log(EventCategory.Building, EventImportance.Normal, "build.done", $"§b.{building.Type}", building.Name);
        }

        foreach (var elf in World.Elves)
        {
            var helped = building.Builders.Contains(elf.Id);
            if (helped || Distance(elf.X, elf.Y, building.X, building.Y) <= 10)
            {
                LearnPlace(elf, Concept.Home, building.X, building.Y, heard: false);
            }

            if (helped)
            {
                Remember(elf, MemoryTypes.Built, Guid.Empty, $"Helped build {building.Name}", 0.5);
                foreach (var other in building.Builders)
                {
                    if (other != elf.Id)
                    {
                        elf.Relationships.Adjust(other, 5);
                    }
                }
            }
        }
    }

    // ---------------------------------------------------------------- Life and death

    private void TryReproduce(Elf a, Elf b)
    {
        if (World.Elves.Count >= MaxPopulation)
        {
            return;
        }

        bool Ready(Elf e) => !e.IsChild
                             && e.Age <= e.MaxAge * 0.8
                             && e.Hunger < 0.55
                             && e.Happiness > 0.42
                             && World.Day - e.LastReproductionDay >= World.Settings.ReproductionCooldownDays;

        if (!Ready(a) || !Ready(b) || a.Relationships.Get(b.Id) < World.Settings.PairingThreshold || b.Relationships.Get(a.Id) < World.Settings.PairingThreshold)
        {
            return;
        }

        if (a.ParentA == b.Id || a.ParentB == b.Id || b.ParentA == a.Id || b.ParentB == a.Id
            || (a.ParentA is not null && (a.ParentA == b.ParentA || a.ParentA == b.ParentB)))
        {
            return;
        }

        var probability = (0.18 * (a.Personality.Sociability + b.Personality.Sociability) / 2 + 0.05) * FertilityFactor;
        if (World.Elves.Count < 15)
        {
            // A dwindling group: every child matters more.
            probability *= 2.5;
        }
        bool Committed(Elf e, Elf other) => e.PartnerId is { } partner && partner != other.Id && World.FindElf(partner) is not null;
        if (Committed(a, b) || Committed(b, a))
        {
            probability *= 0.15;
        }

        if (!Chance(probability))
        {
            return;
        }

        var first = BirthChild(a, b);
        if (Chance(World.Settings.TwinChance) && World.Elves.Count < MaxPopulation)
        {
            var twin = BirthChild(a, b);
            Log(EventCategory.Birth, EventImportance.Normal, "birth.twins", first.Name, twin.Name, a.Name, b.Name);
        }
    }

    private Elf BirthChild(Elf a, Elf b)
    {
        var takenNames = World.Elves.Select(e => e.Name).ToHashSet();
        var child = new Elf
        {
            Id = NewId(),
            Name = NameGenerator.ForChild(_rng, a.Name, b.Name, takenNames),
            Age = 0,
            MaxAge = World.Settings.MinLifespan + _rng.Next(0, World.Settings.LifespanRange + 1),
            Hunger = 0.2,
            Energy = 1,
            Happiness = 0.7,
            Personality = Personality.Inherit(a.Personality, b.Personality, _rng),
            Hue = (MixHue(a.Hue, b.Hue) + _rng.NextDouble() * 24 - 12 + 360) % 360,
            X = a.X,
            Y = a.Y,
            Generation = Math.Max(a.Generation, b.Generation) + 1,
            BornDay = World.Day,
            ParentA = a.Id,
            ParentB = b.Id,
            LastSocialTick = World.Tick
        };

        // Children inherit fragments of each parent's vocabulary.
        foreach (var parent in new[] { a, b })
        {
            foreach (var word in parent.Vocabulary.Words)
            {
                if (word.Confidence >= Vocabulary.FluentThreshold && Chance(0.5))
                {
                    child.Vocabulary.Strengthen(word.Word, word.Concept, word.Confidence * 0.5);
                }
            }

            child.Relationships.Adjust(parent.Id, 80);
            parent.Relationships.Adjust(child.Id, 80);
            parent.LastReproductionDay = World.Day;
            parent.Happiness = Math.Min(1, parent.Happiness + 0.2);
            Remember(parent, MemoryTypes.Child, child.Id, $"{child.Name} was born", 0.9);
            foreach (var sibling in World.Elves)
            {
                if (sibling.ParentA == parent.Id || sibling.ParentB == parent.Id)
                {
                    child.Relationships.Adjust(sibling.Id, 20);
                    sibling.Relationships.Adjust(child.Id, 20);
                }
            }
        }

        if (a.PartnerId is null && b.PartnerId is null)
        {
            a.PartnerId = b.Id;
            b.PartnerId = a.Id;
        }

        child.FamilyId = a.FamilyId ?? b.FamilyId ?? FoundFamily(a, b);
        a.FamilyId ??= child.FamilyId;
        b.FamilyId ??= child.FamilyId;

        World.Elves.Add(child);
        World.TotalBorn++;

        var family = World.Families.FirstOrDefault(f => f.Id == child.FamilyId);
        if (Milestone("first-birth"))
        {
            if (family is null)
            {
                Log(EventCategory.Birth, EventImportance.Major, "birth.first", child.Name, a.Name, b.Name);
            }
            else
            {
                Log(EventCategory.Birth, EventImportance.Major, "birth.firstFamily", child.Name, family.Name, a.Name, b.Name);
            }
        }
        else if (Milestone($"generation-{child.Generation}"))
        {
            Log(EventCategory.Birth, EventImportance.Major, "birth.generation", child.Name, (child.Generation + 1).ToString());
        }
        else if (family is null)
        {
            Log(EventCategory.Birth, EventImportance.Normal, "birth", child.Name, a.Name, b.Name);
        }
        else
        {
            Log(EventCategory.Birth, EventImportance.Normal, "birth.family", child.Name, family.Name, a.Name, b.Name);
        }

        return child;
    }

    private static double MixHue(double a, double b)
    {
        var diff = ((b - a + 540) % 360) - 180;
        return (a + diff / 2 + 360) % 360;
    }

    private Guid FoundFamily(Elf a, Elf b)
    {
        var word = a.Vocabulary.BestWordFor(Concept.Home)?.Word
                   ?? b.Vocabulary.BestWordFor(Concept.Friend)?.Word
                   ?? a.Name[..Math.Min(2, a.Name.Length)].ToLowerInvariant() + b.Name[..Math.Min(2, b.Name.Length)].ToLowerInvariant();
        var name = NameGenerator.Capitalize(word) + (Chance(0.5) ? "kin" : "");
        if (World.Families.Any(f => f.Name == name))
        {
            name += SimConstants.Syllables[_rng.Next(SimConstants.Syllables.Length)];
        }

        var family = new Family { Id = NewId(), Name = name, FoundedDay = World.Day };
        World.Families.Add(family);
        return family.Id;
    }

    private void Die(Elf elf, string cause)
    {
        elf.Health = 0;
        World.Elves.Remove(elf);
        World.TotalDied++;

        foreach (var (type, count) in elf.Inventory)
        {
            if (count > 0 && type != ResourceType.Gift)
            {
                AddPile(elf.X, elf.Y, type, count, fromSky: false);
            }
        }

        foreach (var other in World.Elves)
        {
            var opinion = other.Relationships.Get(elf.Id);
            var bond = other.PartnerId == elf.Id ? 100 : opinion;
            if (bond >= RelationshipGraph.FriendThreshold)
            {
                Remember(other, MemoryTypes.LostFriend, elf.Id, $"Mourned {elf.Name}", -0.8 * bond / 100);
                other.Happiness = Math.Max(0, other.Happiness - 0.2 * bond / 100);
            }

            if (other.PartnerId == elf.Id)
            {
                other.PartnerId = null;
            }
        }

        var first = Milestone("first-death");
        Log(EventCategory.Death, first ? EventImportance.Major : EventImportance.Normal,
            first ? "death.first" : "death", elf.Name, $"§cause.{cause}", elf.Age.ToString());

        if (World.Elves.Count == 0)
        {
            Log(EventCategory.World, EventImportance.Major, "extinct");
        }
    }

    // ---------------------------------------------------------------- Chronicle

    private void CreateEvents()
    {
        RecordGatherings();
        if (World.Tick % SimConstants.TicksPerDay != 0)
        {
            return;
        }

        AgeElves();
        RotFood();
        GrowFields();
        DailyAnimals();
        AnalyseLexicon();
        AnalyseFamilies();
        RecomputeInfluence();
        AnalyseLeadership();
        AnalyseSpecialists();
        AnalyseTraditions();
        AnalyseSettlements();
        RecordStatistics();
    }

    private void RecordGatherings()
    {
        foreach (var tree in World.Buildings)
        {
            if (!IsGatheringPlace(tree))
            {
                continue;
            }

            var attendees = World.Elves.Count(e => e.Action == ElfAction.Gathering && e.TargetId == tree.Id
                                                   && Distance(e.X, e.Y, tree.X, tree.Y) <= 3);
            if (attendees < Math.Max(3, World.Elves.Count / 6))
            {
                continue;
            }

            if (!World.Gatherings.Any(g => g.Day == World.Day && g.Hour == World.Hour))
            {
                World.Gatherings.Add(new GatheringRecord(World.Day, World.Hour, attendees));
                if (Milestone("first-gathering"))
                {
                    Log(EventCategory.Society, EventImportance.Major, "gathering.first", attendees.ToString(), tree.Name);
                }
            }
        }
    }

    private void AgeElves()
    {
        foreach (var elf in World.Elves.ToArray())
        {
            elf.Age++;
            if (elf.Age == SimConstants.AdultAgeDays)
            {
                Log(EventCategory.Birth, EventImportance.Minor, "grownup", elf.Name);
                InheritFarming(elf);
                InheritHunting(elf);
            }

            if (elf.Age > elf.MaxAge && Chance(0.12))
            {
                Die(elf, "old age");
            }
        }
    }

    private void RotFood()
    {
        foreach (var pile in World.Piles.ToList())
        {
            if (FoodInfo.ShelfLife(pile.Type) is not { } life || World.Day - pile.CreatedDay <= life)
            {
                continue;
            }

            World.Piles.Remove(pile);
            if (pile.Type == ResourceType.Berry)
            {
                MaybeSprout(pile.X, pile.Y, 0.35);
            }
        }
    }

    /// <summary>
    /// Groups buildings that stand close together. A group with a house is a village, a large one a town.
    /// The name comes from the elves' own word for home in that area.
    /// </summary>
    private void AnalyseSettlements()
    {
        var buildings = World.Buildings.Where(b => b.Completed).ToList();
        var group = new int[buildings.Count];
        for (var i = 0; i < group.Length; i++)
        {
            group[i] = i;
        }

        int Root(int i) => group[i] == i ? i : group[i] = Root(group[i]);
        for (var i = 0; i < buildings.Count; i++)
        {
            for (var j = i + 1; j < buildings.Count; j++)
            {
                if (Distance(buildings[i].X, buildings[i].Y, buildings[j].X, buildings[j].Y) <= 7)
                {
                    group[Root(i)] = Root(j);
                }
            }
        }

        foreach (var cluster in Enumerable.Range(0, buildings.Count).GroupBy(Root).Select(g => g.Select(i => buildings[i]).ToList()))
        {
            var houses = cluster.Count(b => b.Type == BuildingType.House);
            if (cluster.Count < 4 || houses == 0)
            {
                continue;
            }

            var cx = (int)cluster.Average(b => b.X);
            var cy = (int)cluster.Average(b => b.Y);
            var kind = cluster.Count >= 12 && houses >= 3 ? SettlementKind.Town : SettlementKind.Village;
            var settlement = World.Settlements.Where(s => Distance(s.X, s.Y, cx, cy) <= 10).MinBy(s => Distance(s.X, s.Y, cx, cy));
            if (settlement is null)
            {
                settlement = new Settlement
                {
                    Id = NewId(), Name = SettlementName(cx, cy), Kind = kind, X = cx, Y = cy, FoundedDay = World.Day
                };
                World.Settlements.Add(settlement);
                var first = Milestone("first-village");
                Log(EventCategory.Society, first ? EventImportance.Major : EventImportance.Normal,
                    first ? "village.first" : "village", settlement.Name, cluster.Count.ToString());
            }
            else if (kind == SettlementKind.Town && settlement.Kind == SettlementKind.Village)
            {
                settlement.Kind = SettlementKind.Town;
                Log(EventCategory.Society, Milestone("first-town") ? EventImportance.Major : EventImportance.Normal,
                    "town", settlement.Name, cluster.Count.ToString());
            }

            settlement.X = cx;
            settlement.Y = cy;
            settlement.Buildings = cluster.Count;
            settlement.LastSeenDay = World.Day;
        }

        foreach (var abandoned in World.Settlements.Where(s => World.Day - s.LastSeenDay > 30).ToList())
        {
            World.Settlements.Remove(abandoned);
            Log(EventCategory.Society, EventImportance.Normal, "village.abandoned", abandoned.Name);
        }
    }

    private string SettlementName(int x, int y)
    {
        var words = World.Elves.Where(e => Distance(e.X, e.Y, x, y) <= 15)
            .Select(e => e.Vocabulary.BestWordFor(Concept.Home)?.Word)
            .Where(w => w is not null)
            .GroupBy(w => w!)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .ToList();
        var name = NameGenerator.Capitalize(words.FirstOrDefault() ?? SimConstants.Syllables[_rng.Next(8)] + SimConstants.Syllables[_rng.Next(8)]);
        while (World.Settlements.Any(s => s.Name == name))
        {
            name += SimConstants.Syllables[_rng.Next(SimConstants.Syllables.Length)];
        }

        return name;
    }

    private void AnalyseLexicon()
    {
        var speakers = new Dictionary<(string Word, Concept Concept), int>();
        var anyKnowledge = new HashSet<string>();
        foreach (var elf in World.Elves)
        {
            foreach (var word in elf.Vocabulary.Words)
            {
                anyKnowledge.Add(word.Word);
                if (word.Confidence >= Vocabulary.FluentThreshold)
                {
                    var key = (word.Word, word.Concept);
                    speakers[key] = speakers.GetValueOrDefault(key) + 1;
                }
            }
        }

        foreach (var origin in World.WordOrigins)
        {
            var count = speakers.GetValueOrDefault((origin.Word, origin.Concept));
            origin.PeakSpeakers = Math.Max(origin.PeakSpeakers, count);
            var milestone = AdoptionMilestones.LastOrDefault(m => count >= m);
            if (milestone > origin.AnnouncedSpeakers)
            {
                origin.AnnouncedSpeakers = milestone;
                Log(EventCategory.Language, milestone >= 20 ? EventImportance.Major : EventImportance.Normal,
                    "adopted", milestone.ToString(), origin.Word, $"§c.{origin.Concept}", origin.InventorName);
            }
        }

        var historic = World.Lexicon.Select(l => l.Word).ToHashSet();
        World.WordOrigins.RemoveAll(o => !anyKnowledge.Contains(o.Word) && !historic.Contains(o.Word) && World.Day - o.Day > 5);

        var population = World.Elves.Count;
        foreach (var concept in Enum.GetValues<Concept>())
        {
            var top = speakers.Where(s => s.Key.Concept == concept).OrderByDescending(s => s.Value).FirstOrDefault();
            var current = World.Lexicon.LastOrDefault(l => l.Concept == concept && l.UntilDay is null);
            if (top.Value < 3 || top.Value < population * 0.3 || current?.Word == top.Key.Word)
            {
                continue;
            }

            var meaning = $"§c.{concept}";
            if (current is not null)
            {
                // Hysteresis: a new word must clearly overtake the established one.
                var currentSpeakers = speakers.GetValueOrDefault((current.Word, concept));
                if (top.Value < currentSpeakers * 1.25 + 1)
                {
                    continue;
                }

                current.UntilDay = World.Day;
                Log(EventCategory.Language, EventImportance.Major, "lexicon.replaced", top.Key.Word, current.Word, meaning);
            }
            else
            {
                Log(EventCategory.Language, EventImportance.Major, "lexicon.new", top.Key.Word, meaning, top.Value.ToString());
            }

            World.Lexicon.Add(new LexiconEra { Concept = concept, Word = top.Key.Word, FromDay = World.Day });
        }
    }

    private void AnalyseFamilies()
    {
        foreach (var family in World.Families.ToList())
        {
            var size = World.Elves.Count(e => e.FamilyId == family.Id);
            if (size == 0)
            {
                if (family.AnnouncedSize > 0)
                {
                    Log(EventCategory.Society, EventImportance.Normal, "family.gone", family.Name);
                }

                World.Families.Remove(family);
                continue;
            }

            var milestone = FamilyMilestones.LastOrDefault(m => size >= m);
            if (milestone > family.AnnouncedSize)
            {
                var first = family.AnnouncedSize == 0;
                family.AnnouncedSize = milestone;
                Log(EventCategory.Society, milestone >= 12 ? EventImportance.Major : EventImportance.Normal,
                    first ? "family.formed" : "family.grown",
                    first ? size.ToString() : family.Name,
                    first ? family.Name : milestone.ToString());
            }
        }
    }

    private void RecomputeInfluence()
    {
        _influence.Clear();
        var population = World.Elves.Count;
        if (population < 2)
        {
            return;
        }

        foreach (var elf in World.Elves)
        {
            foreach (var (id, opinion) in elf.Relationships.Opinions)
            {
                if (opinion > 0)
                {
                    _influence[id] = _influence.GetValueOrDefault(id) + opinion / (population - 1);
                }
            }
        }
    }

    private void AnalyseLeadership()
    {
        if (_influence.Count == 0)
        {
            return;
        }

        var (topId, topScore) = _influence.MaxBy(kv => kv.Value);
        var currentScore = World.AdmiredElfId is { } current && World.FindElf(current) is not null
            ? InfluenceOf(current)
            : -1;
        if (topId == World.AdmiredElfId || topScore < 18 || topScore < currentScore * 1.15)
        {
            return;
        }

        var elf = World.FindElf(topId);
        if (elf is null)
        {
            return;
        }

        World.AdmiredElfId = topId;
        var first = Milestone("first-leader");
        Log(EventCategory.Society, first ? EventImportance.Major : EventImportance.Normal, first ? "leader.first" : "leader", elf.Name);
    }

    private static string RoleName(Activity activity) => activity switch
    {
        Activity.Chopping => "woodcutter",
        Activity.Building => "builder",
        Activity.Baking => "baker",
        Activity.Crafting => "toolmaker",
        Activity.Exploring => "explorer",
        Activity.Farming => "farmer",
        Activity.Hunting => "hunter",
        Activity.Mining => "stonemason",
        _ => "storyteller"
    };

    private void AnalyseSpecialists()
    {
        foreach (var elf in World.Elves)
        {
            if (elf.IsChild || elf.Skills.Count == 0)
            {
                continue;
            }

            var ordered = elf.Skills.OrderByDescending(s => s.Value).ToList();
            var best = ordered[0];
            var second = ordered.Count > 1 ? ordered[1].Value : 0;
            string? role = best.Value >= 0.5 && best.Value >= second * 1.6 ? RoleName(best.Key) : null;
            if (role is null || role == elf.Role)
            {
                if (role is null && elf.Role is not null && best.Value < 0.35)
                {
                    elf.Role = null;
                }

                continue;
            }

            elf.Role = role;
            var first = Milestone($"first-role-{role}");
            Log(EventCategory.Society, first ? EventImportance.Major : EventImportance.Minor,
                first ? "role.first" : "role", elf.Name, $"§role.{role}");
        }
    }

    private void AnalyseTraditions()
    {
        World.Gatherings.RemoveAll(g => World.Day - g.Day > 30);

        bool GatheredNear(int hour, int day) =>
            World.Gatherings.Any(g => g.Day == day && Math.Abs(g.Hour - hour) <= 1);

        foreach (var tradition in World.Traditions.Where(t => t.Active))
        {
            if (Enumerable.Range(World.Day - 10, 10).Any(d => GatheredNear(tradition.Hour, d)))
            {
                tradition.LastObservedDay = World.Day;
            }
            else
            {
                tradition.Active = false;
                Log(EventCategory.Society, EventImportance.Normal, "tradition.gone", $"§tr.{Texts.TimeOfDay(tradition.Hour)}");
            }
        }

        // A tradition is a recurring peak of attendance at a particular hour, not a crowd that never leaves.
        var recentDays = Enumerable.Range(World.Day - 14, 14).ToList();
        var recent = World.Gatherings.Where(g => g.Day >= World.Day - 14 && g.Day < World.Day).ToList();
        var attendanceByHour = Enumerable.Range(0, SimConstants.TicksPerDay)
            .Select(hour => recent.Where(g => g.Hour == hour).Sum(g => g.Attendees))
            .ToArray();
        var meanAttendance = attendanceByHour.Average();

        var best = Enumerable.Range(0, SimConstants.TicksPerDay)
            .Select(hour => (Hour: hour, Days: recentDays.Count(d => recent.Any(g => g.Day == d && Math.Abs(g.Hour - hour) <= 1))))
            .Where(x => attendanceByHour[x.Hour] >= meanAttendance * 1.6)
            .OrderByDescending(x => attendanceByHour[x.Hour])
            .FirstOrDefault();
        if (best.Days >= 8 && !World.Traditions.Any(t => t.Active && Math.Abs(t.Hour - best.Hour) <= 2))
        {
            var hour = best.Hour;
            var tradition = new Tradition
            {
                Hour = hour,
                Description = Texts.Tradition(Texts.English, Texts.TimeOfDay(hour)),
                StartedDay = World.Day,
                LastObservedDay = World.Day
            };
            World.Traditions.Add(tradition);
            var first = Milestone("first-tradition");
            Log(EventCategory.Society, EventImportance.Major, first ? "tradition.first" : "tradition", $"§tr.{Texts.TimeOfDay(hour)}");
        }
    }

    private void RecordStatistics()
    {
        var stats = GetStatistics();
        World.History.Add(new StatsSample(World.Day, stats.Population, stats.AverageHappiness, stats.AverageHunger,
            stats.KnownWords, stats.Families, stats.Buildings));

        if (World.History.Count > 2000)
        {
            // Thin out old history so saves stay small but long-term trends remain visible.
            World.History = World.History.Where((_, i) => i % 2 == 0 || i >= World.History.Count - 500).ToList();
        }

        var population = stats.Population;
        foreach (var milestone in new[] { 30, 50, 75, 100, 150, 200 })
        {
            if (population >= milestone && Milestone($"population-{milestone}"))
            {
                Log(EventCategory.World, EventImportance.Major, "population", milestone.ToString());
            }
        }

        if (World.Day > 0 && World.Day % 100 == 0)
        {
            Log(EventCategory.World, EventImportance.Major, "century",
                World.Day.ToString(), population.ToString(), stats.KnownWords.ToString());
        }
    }

    public WorldStatistics GetStatistics()
    {
        var elves = World.Elves;
        var words = new HashSet<string>();
        foreach (var elf in elves)
        {
            foreach (var word in elf.Vocabulary.Words)
            {
                if (word.Confidence >= Vocabulary.FluentThreshold)
                {
                    words.Add(word.Word);
                }
            }
        }

        var families = elves.Where(e => e.FamilyId is not null).GroupBy(e => e.FamilyId).Count(g => g.Count() >= 2);
        return new WorldStatistics(
            World.Day,
            elves.Count,
            elves.Count == 0 ? 0 : elves.Average(e => e.Happiness),
            elves.Count == 0 ? 0 : elves.Average(e => e.Hunger),
            words.Count,
            families,
            World.Buildings.Count(b => b.Completed),
            elves.Count == 0 ? 0 : elves.Max(e => e.Generation) + 1,
            World.TotalBorn,
            World.TotalDied);
    }
}

public record WorldStatistics(
    int Day,
    int Population,
    double AverageHappiness,
    double AverageHunger,
    int KnownWords,
    int Families,
    int Buildings,
    int Generations,
    int TotalBorn,
    int TotalDied);
