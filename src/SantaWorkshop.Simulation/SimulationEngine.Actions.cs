using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

public sealed partial class SimulationEngine
{
    private int ArrivalRange(Elf elf) => elf.Action switch
    {
        ElfAction.Socialize or ElfAction.GiveGift or ElfAction.FollowParent => 1,
        ElfAction.TendAnimal or ElfAction.Defend => 1,
        ElfAction.Hunt => FindAnimal(elf.TargetId) is null ? 0 : elf.HasBow ? SimConstants.BowRange : 1,
        ElfAction.Build or ElfAction.Bake or ElfAction.Craft or ElfAction.Deposit => 1,
        ElfAction.SeekFood or ElfAction.Collect => FindBuilding(elf.TargetId) is null ? 0 : 1,
        _ => 0
    };

    private void Move(Elf elf)
    {
        if (elf.TargetId is { } animalId && elf.Action is ElfAction.TendAnimal or ElfAction.Defend or ElfAction.Hunt)
        {
            var animal = FindAnimal(animalId);
            if (animal is null || Distance(elf.X, elf.Y, animal.X, animal.Y) > 20)
            {
                Idle(elf);
            }
            else
            {
                elf.TargetX = animal.X;
                elf.TargetY = animal.Y;
            }
        }

        if (elf.TargetId is { } id && elf.Action is ElfAction.Socialize or ElfAction.GiveGift or ElfAction.FollowParent)
        {
            var other = World.FindElf(id);
            if (other is null || Distance(elf, other) > 30)
            {
                Idle(elf);
            }
            else
            {
                elf.TargetX = other.X;
                elf.TargetY = other.Y;
            }
        }

        if (elf.Action != ElfAction.Idle && Distance(elf.X, elf.Y, elf.TargetX, elf.TargetY) > ArrivalRange(elf))
        {
            Step(elf);
        }

        if ((World.Tick + elf.Id.GetHashCode()) % 2 == 0)
        {
            Perceive(elf);
        }
    }

    private void Step(Elf elf)
    {
        if (!StepTowardTarget(elf))
        {
            // Unreachable (across water or rock): forget it as a destination and think again.
            foreach (var concept in Enum.GetValues<Concept>())
            {
                if (elf.KnownPlaces.Any(p => p.Concept == concept && Distance(p.X, p.Y, elf.TargetX, elf.TargetY) <= 1))
                {
                    ForgetPlace(elf, concept, elf.TargetX, elf.TargetY);
                }
            }

            Idle(elf);
            return;
        }

        if (World.TileAt(elf.X, elf.Y) == TileType.Ice && Chance(0.004))
        {
            FallThroughIce(elf);
        }
    }

    private void FallThroughIce(Elf elf)
    {
        elf.Energy = Math.Max(0, elf.Energy - 0.35);
        elf.Health = Math.Max(0.05, elf.Health - 0.15);
        elf.Happiness = Math.Max(0, elf.Happiness - 0.15);
        Remember(elf, MemoryTypes.Danger, Guid.Empty, "Fell through thin ice", -0.7);
        LearnPlace(elf, Concept.Danger, elf.X, elf.Y, heard: false);
        elf.Utterance = "!!";
        elf.UtteranceTick = World.Tick;
        var first = Milestone("ice");
        Log(EventCategory.Danger, first ? EventImportance.Major : EventImportance.Minor, first ? "ice.first" : "ice", elf.Name);
    }

    private void Perceive(Elf elf)
    {
        foreach (var pile in PilesAround(elf.X, elf.Y, SimConstants.VisionRadius))
        {
            if (Distance(elf.X, elf.Y, pile.X, pile.Y) > SimConstants.VisionRadius)
            {
                continue;
            }

            var concept = ConceptFor(pile.Type);
            if (LearnPlace(elf, concept, pile.X, pile.Y, heard: false))
            {
                if (concept == Concept.Food)
                {
                    Remember(elf, MemoryTypes.FoundFood, Guid.Empty, $"Found {Describe(pile.Type)}", 0.2);
                }
                else
                {
                    Remember(elf, MemoryTypes.FoundLocation, Guid.Empty, $"Found {Describe(pile.Type)}", 0.35);
                }
            }

            if (!pile.Discovered && (pile.FromSky || pile.Type == ResourceType.Magic))
            {
                pile.Discovered = true;
                var first = Milestone($"discover-{pile.Type}");
                Log(EventCategory.Discovery, first ? EventImportance.Major : EventImportance.Minor,
                    first ? "discover.first" : "discover", elf.Name, $"§r.{pile.Type}");
            }
        }

        if (World.TileAt(elf.X, elf.Y) == TileType.Forest && LearnPlace(elf, Concept.Forest, elf.X, elf.Y, heard: false))
        {
            Remember(elf, MemoryTypes.FoundLocation, Guid.Empty, "Found a forest", 0.1);
        }

        foreach (var field in World.Fields)
        {
            if (field.Ripe && Distance(elf.X, elf.Y, field.X, field.Y) <= SimConstants.VisionRadius)
            {
                LearnPlace(elf, Concept.Food, field.X, field.Y, heard: false);
            }
        }

        foreach (var building in World.Buildings)
        {
            if (building.Completed && Distance(elf.X, elf.Y, building.X, building.Y) <= SimConstants.VisionRadius)
            {
                LearnPlace(elf, Concept.Home, building.X, building.Y, heard: false);
            }
        }

        foreach (var animal in World.Animals)
        {
            if (!IsPrey(animal) || Distance(elf.X, elf.Y, animal.X, animal.Y) > SimConstants.VisionRadius)
            {
                continue;
            }

            if (LearnPlace(elf, Concept.Animal, animal.X, animal.Y, heard: false) && Milestone($"seen-{animal.Kind}"))
            {
                Log(EventCategory.Discovery, EventImportance.Normal, "animal.seen", elf.Name, $"§a.{animal.Kind}");
            }
        }
    }

    private void Interact(Elf elf)
    {
        ShareOrSteal(elf);
        TryAccidentalCatch(elf);
        if (elf.Action == ElfAction.Idle || Distance(elf.X, elf.Y, elf.TargetX, elf.TargetY) > ArrivalRange(elf))
        {
            return;
        }

        switch (elf.Action)
        {
            case ElfAction.SeekFood:
                ArriveSeekFood(elf);
                break;
            case ElfAction.Rest:
                ArriveRest(elf);
                break;
            case ElfAction.Socialize:
                ArriveSocialize(elf);
                break;
            case ElfAction.Gathering:
                ArriveGathering(elf);
                break;
            case ElfAction.Explore:
                AddSkill(elf, Activity.Exploring, 0.008);
                Idle(elf);
                break;
            case ElfAction.GatherWood:
                ArriveGatherWood(elf);
                break;
            case ElfAction.Build:
                ArriveBuild(elf);
                break;
            case ElfAction.Bake:
                ArriveBake(elf);
                break;
            case ElfAction.Craft:
                ArriveCraft(elf);
                break;
            case ElfAction.Deposit:
                ArriveDeposit(elf);
                break;
            case ElfAction.Collect:
                ArriveCollect(elf);
                break;
            case ElfAction.GiveGift:
                ArriveGiveGift(elf);
                break;
            case ElfAction.Farm:
                ArriveFarm(elf);
                break;
            case ElfAction.TendAnimal:
                ArriveTend(elf);
                break;
            case ElfAction.Flee:
                Idle(elf);
                break;
            case ElfAction.Hunt:
                ArriveHunt(elf);
                break;
            case ElfAction.Mine:
                ArriveMine(elf);
                break;
        }
    }

    /// <summary>Keeps a busy elf from re-planning while it works on its current task.</summary>
    private static void KeepBusy(Elf elf) => elf.ActionTicks = Math.Max(elf.ActionTicks, 2);

    private void TakeFromPile(Elf elf, ResourcePile pile, int amount)
    {
        amount = Math.Min(amount, pile.Amount);
        pile.Amount -= amount;
        if (pile.Amount <= 0)
        {
            World.Piles.Remove(pile);
        }

        elf.AddItem(pile.Type, amount);
    }

    private void ArriveSeekFood(Elf elf)
    {
        var field = FindField(elf.TargetId);
        if (field is not null)
        {
            if (field.Ripe)
            {
                Harvest(elf, field);
                Eat(elf);
            }

            Idle(elf);
            return;
        }

        var building = FindBuilding(elf.TargetId);
        if (building is not null)
        {
            var wanted = elf.Hunger > 0.6 ? 2 : 1;
            var took = 0;
            for (; took < wanted; took++)
            {
                var type = FoodInfo.Types.FirstOrDefault(t => building.Count(t) > 0, ResourceType.Wood);
                if (type == ResourceType.Wood || !building.Take(type))
                {
                    break;
                }

                elf.AddItem(type);
            }

            if (took > 0)
            {
                Eat(elf);
            }
            else
            {
                ForgetPlace(elf, Concept.Food, building.X, building.Y);
            }

            Idle(elf);
            return;
        }

        var pile = PileAt(elf.X, elf.Y);
        if (pile is not null && IsFood(pile.Type))
        {
            var amount = elf.Hunger > 0.7 ? 2 : 1 + (elf.Personality.Generosity > 0.5 ? 1 : 0);
            TakeFromPile(elf, pile, amount);
            Eat(elf);
            Idle(elf);
            return;
        }

        var visible = NearestVisiblePile(elf, p => IsFood(p.Type));
        if (visible is not null && elf.ActionTicks > 0)
        {
            SetAction(elf, ElfAction.SeekFood, visible.X, visible.Y, visible.Id, Math.Max(elf.ActionTicks, 15));
            return;
        }

        ForgetPlace(elf, Concept.Food, elf.X, elf.Y);
        Idle(elf);
    }

    private void ArriveRest(Elf elf)
    {
        elf.ActionProgress = 1;
        KeepBusy(elf);
        var shelter = FindBuilding(elf.TargetId);
        var sheltered = shelter is not null || IsNearBuilding(elf.X, elf.Y, 2);
        var homeBonus = shelter?.Type is BuildingType.House or BuildingType.Castle ? 0.02 : 0;
        elf.Energy = Math.Min(1, elf.Energy + (sheltered ? 0.06 : 0.035) + homeBonus);
        if (homeBonus > 0)
        {
            elf.Happiness = Math.Min(1, elf.Happiness + 0.002);
            ShareHome(elf, shelter!);
        }
        var rested = elf.Energy >= 0.95 && (!IsNight || elf.Energy >= 1);
        if (rested || (elf.Hunger > 0.85 && elf.Energy > 0.3))
        {
            Idle(elf);
        }
    }

    public bool IsNight => World.Hour >= 21 || World.Hour < 5;

    /// <summary>Elves sleeping under the same roof grow closer; couples may have children at home.</summary>
    private void ShareHome(Elf elf, Building home)
    {
        foreach (var other in World.Elves.ToArray())
        {
            if (other == elf || other.Action != ElfAction.Rest || other.TargetId != home.Id || Distance(elf, other) > 2)
            {
                continue;
            }

            elf.Relationships.Adjust(other.Id, 0.3);
            elf.LastSocialTick = World.Tick;
            if (IsNight && Chance(0.04))
            {
                TryReproduce(elf, other);
            }
        }
    }

    private bool IsNearBuilding(int x, int y, int range)
    {
        foreach (var building in World.Buildings)
        {
            if (building.Completed && Distance(x, y, building.X, building.Y) <= range)
            {
                return true;
            }
        }

        return false;
    }

    private void ArriveSocialize(Elf elf)
    {
        var other = elf.TargetId is { } id ? World.FindElf(id) : null;
        if (other is null)
        {
            Idle(elf);
            return;
        }

        KeepBusy(elf);
        elf.ActionProgress++;
        elf.LastSocialTick = World.Tick;
        other.LastSocialTick = World.Tick;

        if (elf.ActionProgress == 1 && Math.Abs(elf.Relationships.Get(other.Id)) < 1)
        {
            Remember(elf, MemoryTypes.MetElf, other.Id, $"Met {other.Name}", 0.15);
            Remember(other, MemoryTypes.MetElf, elf.Id, $"Met {elf.Name}", 0.15);
        }

        var similarity = elf.Personality.Similarity(other.Personality);
        var before = elf.Relationships.Get(other.Id);
        var after = elf.Relationships.Adjust(other.Id, (similarity - 0.5) * 6 + 0.4 + _rng.NextDouble() * 1.5);
        other.Relationships.Adjust(elf.Id, (similarity - 0.5) * 6 + 0.4 + _rng.NextDouble() * 1.5);
        if (before < RelationshipGraph.FriendThreshold && after >= RelationshipGraph.FriendThreshold)
        {
            Remember(elf, "Friendship", other.Id, $"Became friends with {other.Name}", 0.5);
        }

        if (elf.ActionProgress >= 4)
        {
            AddSkill(elf, Activity.Socializing, 0.015);
            TryReproduce(elf, other);
            Idle(elf);
        }
    }

    private void ArriveGathering(Elf elf)
    {
        var tree = FindBuilding(elf.TargetId);
        if (tree is null)
        {
            Idle(elf);
            return;
        }

        elf.ActionProgress++;
        elf.LastSocialTick = World.Tick;
        var attendees = 0;
        foreach (var other in World.Elves)
        {
            if (other != elf && other.Action == ElfAction.Gathering && other.TargetId == tree.Id
                && Distance(other.X, other.Y, tree.X, tree.Y) <= 3)
            {
                attendees++;
                elf.Relationships.Adjust(other.Id, 0.25);
            }
        }

        if (attendees >= 2)
        {
            elf.Happiness = Math.Min(1, elf.Happiness + 0.003 * Math.Min(attendees, 8));
            ReinforceHabit(elf, World.Hour, 0.0025 * Math.Pow(Math.Min(attendees, 12), 2));
        }

        var stay = Math.Min(20, 5 + (int)(elf.Personality.Sociability * 6) + attendees * 2);
        if (elf.ActionProgress < stay)
        {
            KeepBusy(elf);
            return;
        }

        if (attendees >= 2)
        {
            Remember(elf, MemoryTypes.Gathering, Guid.Empty, $"Gathered at {tree.Name} with {attendees} others", 0.3);
            var favourite = World.Elves
                .Where(o => o != elf && o.Action == ElfAction.Gathering && o.TargetId == tree.Id && Distance(elf, o) <= 3)
                .MaxBy(o => elf.Relationships.Get(o.Id));
            if (favourite is not null)
            {
                TryReproduce(elf, favourite);
            }
        }

        Idle(elf);
    }

    /// <summary>
    /// Habits compete: strengthening one hour weakens the others, so routines settle on a time of day
    /// instead of turning into a crowd that never leaves.
    /// </summary>
    private static void ReinforceHabit(Elf elf, int hour, double amount)
    {
        elf.GatheringHabit[hour] = (elf.GatheringHabit.TryGetValue(hour, out var h) ? h : 0) + amount;
        var total = elf.GatheringHabit.Values.Sum();
        if (total <= 1)
        {
            return;
        }

        foreach (var key in elf.GatheringHabit.Keys.ToList())
        {
            elf.GatheringHabit[key] /= total;
        }
    }

    private void ArriveGatherWood(Elf elf)
    {
        if (World.TileAt(elf.X, elf.Y) != TileType.Forest)
        {
            if (!BeginGatherWood(elf) || elf.Action != ElfAction.GatherWood || Distance(elf.X, elf.Y, elf.TargetX, elf.TargetY) == 0)
            {
                ForgetPlace(elf, Concept.Forest, elf.X, elf.Y);
                Idle(elf);
            }

            return;
        }

        KeepBusy(elf);
        elf.ActionProgress++;
        var required = Math.Max(1, (int)Math.Round(5 / (1 + elf.Skill(Activity.Chopping) * 1.5) / (elf.HasTool ? 2 : 1)));
        if (elf.ActionProgress < required)
        {
            return;
        }

        elf.ActionProgress = 0;
        elf.AddItem(ResourceType.Wood, HasReindeerNearby(elf) ? 2 : 1);
        AddSkill(elf, Activity.Chopping, 0.015);
        if (elf.HasTool && Chance(0.01))
        {
            elf.HasTool = false;
        }

        if (Chance(0.05))
        {
            World.SetTile(elf.X, elf.Y, TileType.Snow);
            TerrainVersion++;
        }

        if (elf.Count(ResourceType.Wood) < 3)
        {
            return;
        }

        if (!BeginBuild(elf) && !BeginDeposit(elf))
        {
            Idle(elf);
        }
    }

    private void ArriveBuild(Elf elf)
    {
        var site = FindBuilding(elf.TargetId);
        if (site is null || site.Completed)
        {
            Idle(elf);
            return;
        }

        var deliverStone = site.NeedsStone && elf.Count(ResourceType.Stone) > 0;
        var deliverWood = site.NeedsWood && elf.Count(ResourceType.Wood) > 0;
        if (!deliverStone && !deliverWood)
        {
            var next = site.NeedsWood ? BeginGatherWood(elf) : site.NeedsStone && BeginMine(elf);
            if (!next)
            {
                Idle(elf);
            }

            return;
        }

        KeepBusy(elf);
        elf.ActionProgress++;
        if (elf.ActionProgress < (elf.HasTool ? 1 : 2))
        {
            return;
        }

        elf.ActionProgress = 0;
        if (deliverStone)
        {
            elf.TakeItem(ResourceType.Stone);
            site.StoneDelivered++;
        }
        else
        {
            elf.TakeItem(ResourceType.Wood);
            site.WoodDelivered++;
        }

        if (!site.Builders.Contains(elf.Id))
        {
            site.Builders.Add(elf.Id);
        }

        AddSkill(elf, Activity.Building, 0.02);
        if (!site.NeedsWood && !site.NeedsStone)
        {
            CompleteBuilding(site);
            Idle(elf);
        }
    }

    private void ArriveMine(Elf elf)
    {
        if (CountNeighbours(elf.X, elf.Y, TileType.Rock) == 0)
        {
            if (!BeginMine(elf) || Distance(elf.X, elf.Y, elf.TargetX, elf.TargetY) == 0)
            {
                Idle(elf);
            }

            return;
        }

        KeepBusy(elf);
        elf.ActionProgress++;
        var required = Math.Max(2, (int)Math.Round(7 / (1 + elf.Skill(Activity.Mining) * 1.5) / (elf.HasTool ? 2 : 1)));
        if (elf.ActionProgress < required)
        {
            return;
        }

        elf.ActionProgress = 0;
        elf.AddItem(ResourceType.Stone);
        AddSkill(elf, Activity.Mining, 0.02);
        if (Milestone("first-stone"))
        {
            Log(EventCategory.Discovery, EventImportance.Normal, "stone.first", elf.Name);
        }

        if (elf.Count(ResourceType.Stone) >= 3 && !BeginBuild(elf) && !BeginDeposit(elf))
        {
            Idle(elf);
        }
    }

    private void ArriveBake(Elf elf)
    {
        var bakery = FindBuilding(elf.TargetId);
        if (bakery is null)
        {
            Idle(elf);
            return;
        }

        KeepBusy(elf);
        elf.ActionProgress++;
        var required = Math.Max(2, (int)Math.Round(6 / (1 + elf.Skill(Activity.Baking) * 2)));
        if (elf.ActionProgress < required)
        {
            return;
        }

        elf.ActionProgress = 0;
        int baked;
        if (bakery.Take(ResourceType.Magic))
        {
            baked = 4;
        }
        else if (PlantFood(bakery) >= 2)
        {
            // Any two of berries, mushrooms or nuts make a batch of cookies.
            for (var used = 0; used < 2;)
            {
                foreach (var type in new[] { ResourceType.Berry, ResourceType.Mushroom, ResourceType.Nut })
                {
                    if (used < 2 && bakery.Take(type))
                    {
                        used++;
                    }
                }
            }

            baked = 3;
        }
        else
        {
            Idle(elf);
            return;
        }

        bakery.Add(ResourceType.Cookie, baked);
        AddSkill(elf, Activity.Baking, 0.03);
        if (Milestone("first-cookies"))
        {
            Log(EventCategory.Building, EventImportance.Major, "bake.first", elf.Name, bakery.Name);
        }

        if (elf.Hunger > 0.5 && bakery.Take(ResourceType.Cookie))
        {
            elf.AddItem(ResourceType.Cookie);
            Eat(elf);
        }
    }

    private void ArriveCraft(Elf elf)
    {
        var workshop = FindBuilding(elf.TargetId);
        if (workshop is null || workshop.Count(ResourceType.Wood) < 3)
        {
            Idle(elf);
            return;
        }

        KeepBusy(elf);
        elf.ActionProgress++;
        var required = Math.Max(3, (int)Math.Round(10 / (1 + elf.Skill(Activity.Crafting) * 2)));
        if (elf.ActionProgress < required)
        {
            return;
        }

        workshop.Take(ResourceType.Wood, 3);
        AddSkill(elf, Activity.Crafting, 0.03);
        if (elf.HasTool && elf.KnowsHunting && !elf.HasBow)
        {
            // Hunters who already own a tool bend the next batch of wood into a bow.
            elf.HasBow = true;
            var firstBow = Milestone("first-bow");
            Log(EventCategory.Discovery, firstBow ? EventImportance.Major : EventImportance.Minor,
                firstBow ? "bow.first" : "bow.crafted", elf.Name);
            Remember(elf, "Discovery", Guid.Empty, "Made a bow to hunt from afar", 0.5);
            Idle(elf);
            return;
        }

        if (!elf.HasTool)
        {
            elf.HasTool = true;
        }
        else
        {
            workshop.Add(ResourceType.Tool, 1);
        }

        if (Milestone("first-tool"))
        {
            Log(EventCategory.Building, EventImportance.Major, "tool.first", elf.Name);
        }

        Idle(elf);
    }

    private void ArriveDeposit(Elf elf)
    {
        var building = FindBuilding(elf.TargetId);
        if (building is null)
        {
            Idle(elf);
            return;
        }

        var stored = 0;
        if (building.Type is BuildingType.Storage or BuildingType.Bakery)
        {
            foreach (var type in FoodInfo.Types)
            {
                while (elf.FoodCarried > 1 && elf.TakeItem(type))
                {
                    building.Add(type, 1);
                    stored++;
                }
            }
        }

        if (building.Type == BuildingType.Storage)
        {
            var stone = elf.Count(ResourceType.Stone);
            if (stone > 0 && elf.TakeItem(ResourceType.Stone, stone))
            {
                building.Add(ResourceType.Stone, stone);
            }
        }

        if (building.Type == BuildingType.Bakery)
        {
            var magic = elf.Count(ResourceType.Magic);
            if (magic > 0 && elf.TakeItem(ResourceType.Magic, magic))
            {
                building.Add(ResourceType.Magic, magic);
            }
        }

        if (building.Type == BuildingType.Workshop)
        {
            foreach (var type in new[] { ResourceType.Wood, ResourceType.Tool })
            {
                var count = elf.Count(type);
                if (count > 0 && elf.TakeItem(type, count))
                {
                    building.Add(type, count);
                }
            }
        }

        if (stored > 0 && Milestone("first-stored-food"))
        {
            Log(EventCategory.Society, EventImportance.Major, "store.first", elf.Name, building.Name);
        }

        Idle(elf);
    }

    private void ArriveCollect(Elf elf)
    {
        var building = FindBuilding(elf.TargetId);
        if (building is not null)
        {
            if (!elf.HasTool && building.Take(ResourceType.Tool))
            {
                elf.HasTool = true;
            }
            else if (NearestSite(elf, s => s.NeedsStone) is not null)
            {
                var stone = Math.Min(3, building.Count(ResourceType.Stone));
                if (stone > 0 && building.Take(ResourceType.Stone, stone))
                {
                    elf.AddItem(ResourceType.Stone, stone);
                    if (BeginBuild(elf))
                    {
                        return;
                    }
                }
            }

            Idle(elf);
            return;
        }

        var pile = PileAt(elf.X, elf.Y);
        if (pile is null)
        {
            foreach (var concept in new[] { Concept.Food, Concept.Gift, Concept.Tool, Concept.Energy })
            {
                ForgetPlace(elf, concept, elf.X, elf.Y);
            }

            Idle(elf);
            return;
        }

        switch (pile.Type)
        {
            case ResourceType.Gift:
                TakeFromPile(elf, pile, 1);
                if (!Chance(elf.Personality.Generosity))
                {
                    elf.TakeItem(ResourceType.Gift);
                    elf.Happiness = Math.Min(1, elf.Happiness + 0.3);
                    Remember(elf, MemoryTypes.ReceivedGift, Guid.Empty, "Found and opened a gift", 0.6);
                }
                else
                {
                    Remember(elf, MemoryTypes.FoundLocation, Guid.Empty, "Found a gift to share", 0.4);
                }

                break;
            case ResourceType.Tool:
                if (!elf.HasTool)
                {
                    pile.Amount--;
                    elf.HasTool = true;
                    if (pile.Amount <= 0)
                    {
                        World.Piles.Remove(pile);
                    }
                }
                else
                {
                    TakeFromPile(elf, pile, 1);
                }

                break;
            case ResourceType.Magic:
                TakeFromPile(elf, pile, 2);
                break;
            default:
                if (IsFood(pile.Type))
                {
                    TakeFromPile(elf, pile, Math.Max(1, 4 - elf.FoodCarried));
                }

                break;
        }

        Idle(elf);
    }

    private void ArriveGiveGift(Elf elf)
    {
        var receiver = elf.TargetId is { } id ? World.FindElf(id) : null;
        if (receiver is null || !elf.TakeItem(ResourceType.Gift))
        {
            Idle(elf);
            return;
        }

        receiver.Happiness = Math.Min(1, receiver.Happiness + 0.35);
        elf.Happiness = Math.Min(1, elf.Happiness + 0.1);
        receiver.Relationships.Adjust(elf.Id, 25);
        elf.Relationships.Adjust(receiver.Id, 8);
        Remember(receiver, MemoryTypes.ReceivedGift, elf.Id, $"Received a gift from {elf.Name}", 0.7);
        Remember(elf, "Gave a gift", receiver.Id, $"Gave a gift to {receiver.Name}", 0.4);
        var first = Milestone("first-gift-given");
        Log(EventCategory.Society, first ? EventImportance.Major : EventImportance.Minor,
            first ? "gift.first" : "gift", elf.Name, receiver.Name);
        Idle(elf);
    }

    private void ShareOrSteal(Elf elf)
    {
        if (elf.IsToddler || (World.Tick + elf.Id.GetHashCode()) % 3 != 0)
        {
            return;
        }

        if (elf.FoodCarried > 0 && elf.Hunger < 0.6)
        {
            foreach (var other in World.Elves)
            {
                if (other == elf || other.Hunger < 0.55 || other.FoodCarried > 0 || Distance(elf, other) > 1)
                {
                    continue;
                }

                var ownChild = other.ParentA == elf.Id || other.ParentB == elf.Id;
                var opinion = elf.Relationships.Get(other.Id);
                var probability = ownChild ? 0.9 : elf.Personality.Generosity * Math.Clamp(0.3 + opinion / 100, 0, 1.2) * 0.5;
                if (!Chance(probability))
                {
                    continue;
                }

                var type = FoodInfo.Types.First(t => elf.Count(t) > 0);
                elf.TakeItem(type);
                other.AddItem(type);
                Eat(other);
                other.Relationships.Adjust(elf.Id, ownChild ? 5 : 15);
                elf.Relationships.Adjust(other.Id, 3);
                Remember(other, MemoryTypes.SharedFood, elf.Id, $"{elf.Name} shared food with me", 0.45);
                Remember(elf, MemoryTypes.SharedFood, other.Id, $"Shared food with {other.Name}", 0.2);
                if (!ownChild)
                {
                    var first = Milestone("first-sharing");
                    Log(EventCategory.Society, first ? EventImportance.Major : EventImportance.Minor,
                        first ? "share.first" : "share", elf.Name, other.Name);
                }

                return;
            }

            return;
        }

        var p = elf.Personality;
        if (elf.Hunger < 0.8 || elf.FoodCarried > 0 || p.Generosity > 0.35 || p.Courage < 0.45 || !Chance(0.1))
        {
            return;
        }

        foreach (var victim in World.Elves)
        {
            if (victim == elf || victim.FoodCarried == 0 || Distance(elf, victim) > 1 || elf.Relationships.Get(victim.Id) > 15)
            {
                continue;
            }

            var type = FoodInfo.Types.First(t => victim.Count(t) > 0);
            victim.TakeItem(type);
            elf.AddItem(type);
            Eat(elf);
            victim.Relationships.Adjust(elf.Id, -35);
            victim.Happiness = Math.Max(0, victim.Happiness - 0.15);
            Remember(victim, MemoryTypes.WasAttacked, elf.Id, $"{elf.Name} stole my food", -0.6);
            Remember(elf, "Stole food", victim.Id, $"Took food from {victim.Name}", 0.05);
            foreach (var witness in World.Elves)
            {
                if (witness != elf && witness != victim && Distance(witness, elf) <= 5)
                {
                    witness.Relationships.Adjust(elf.Id, -10);
                }
            }

            var first = Milestone("first-theft");
            Log(EventCategory.Danger, first ? EventImportance.Major : EventImportance.Normal,
                first ? "theft.first" : "theft", elf.Name, victim.Name);
            return;
        }
    }
}
