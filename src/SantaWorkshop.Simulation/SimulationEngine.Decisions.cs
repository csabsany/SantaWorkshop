using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

public sealed partial class SimulationEngine
{
    private readonly List<(ElfAction Action, double Score)> _options = new(16);

    private void MakeDecision(Elf elf)
    {
        if (elf.ActionTicks > 0)
        {
            elf.ActionTicks--;
        }

        if (ReactToWolves(elf))
        {
            return;
        }

        var urgent = (elf.Hunger > 0.8 && elf.FoodCarried == 0 && elf.Action != ElfAction.SeekFood)
                     || (elf.Energy < 0.12 && elf.Action != ElfAction.Rest);
        if (!urgent && elf.Action != ElfAction.Idle && elf.ActionTicks > 0)
        {
            return;
        }

        if (elf.IsToddler && DecideToddler(elf))
        {
            return;
        }

        var p = elf.Personality;
        if (!elf.IsChild && !urgent && p.Intelligence > 0.35 && Chance(0.012) && TryProposeBuilding(elf))
        {
            return;
        }

        _options.Clear();
        _options.Add((ElfAction.SeekFood, elf.Hunger > 0.35 && elf.FoodCarried == 0 ? elf.Hunger * elf.Hunger * 3.2 : 0));
        _options.Add((ElfAction.Rest, elf.Energy < 0.45 ? Math.Pow(1 - elf.Energy, 2) * 2.6 : 0));
        if (IsNight && elf.Energy < 0.9)
        {
            _options.Add((ElfAction.Rest, 0.45 + (1 - elf.Energy) * 1.2));
        }

        var lonely = Math.Clamp((World.Tick - elf.LastSocialTick) / 36.0, 0, 1.5);
        _options.Add((ElfAction.Socialize, p.Sociability * 0.7 * lonely * (1 - elf.Hunger)));

        var habit = elf.GatheringHabit.TryGetValue(World.Hour, out var h) ? h : 0;
        var socialNeed = Math.Clamp((World.Tick - elf.LastSocialTick) / 20.0, 0, 1) * Math.Max(0, 1 - elf.Hunger * 1.4) * (IsNight ? 0.3 : 1);
        _options.Add((ElfAction.Gathering, (habit * 1.6 + p.Sociability * 0.3 + CrowdAttraction(elf)) * socialNeed));
        _options.Add((ElfAction.Explore, 0.12 + p.Curiosity * 0.4));

        if (!elf.IsChild)
        {
            var site = NearestSite(elf);
            if (site is not null)
            {
                var work = 0.3 + 0.45 * Math.Max(elf.Skill(Activity.Building), elf.Skill(Activity.Chopping)) + (1 - p.Curiosity) * 0.2;
                var canDeliver = (site.NeedsWood && elf.Count(ResourceType.Wood) > 0) || (site.NeedsStone && elf.Count(ResourceType.Stone) > 0);
                if (canDeliver)
                {
                    _options.Add((ElfAction.Build, work + 0.35));
                }
                else
                {
                    if (site.NeedsWood)
                    {
                        _options.Add((ElfAction.GatherWood, work));
                    }

                    if (site.NeedsStone)
                    {
                        _options.Add((ElfAction.Mine, work - 0.05 + elf.Skill(Activity.Mining) * 0.45));
                    }
                }
            }

            if (NearestBuilding(elf, BuildingType.Bakery, b => b.Count(ResourceType.Magic) > 0 || PlantFood(b) >= 2) is not null)
            {
                _options.Add((ElfAction.Bake, 0.22 + elf.Skill(Activity.Baking) * 0.75));
            }

            var workshop = NearestBuilding(elf, BuildingType.Workshop, null);
            if (workshop is not null)
            {
                if (workshop.Count(ResourceType.Wood) >= 3
                    && (workshop.Count(ResourceType.Tool) < 4 || (elf.HasTool && elf.KnowsHunting && !elf.HasBow)))
                {
                    var wantsBow = elf.HasTool && elf.KnowsHunting && !elf.HasBow;
                    _options.Add((ElfAction.Craft, 0.2 + elf.Skill(Activity.Crafting) * 0.75 + (wantsBow ? 0.15 : 0)));
                }
                else if (site is null && workshop.Count(ResourceType.Wood) < 3)
                {
                    _options.Add((ElfAction.GatherWood, 0.1 + elf.Skill(Activity.Chopping) * 0.4));
                }
            }

            if (HasSomethingToDeposit(elf, site is not null))
            {
                _options.Add((ElfAction.Deposit, 0.55));
            }

            if (elf.FoodCarried < 3 && NearestBuilding(elf, BuildingType.Storage, null) is not null)
            {
                _options.Add((ElfAction.Collect, 0.12 + p.Generosity * 0.35));
            }
        }

        if (NearestVisiblePile(elf, pile => pile.Type is ResourceType.Gift or ResourceType.Tool or ResourceType.Magic) is not null)
        {
            _options.Add((ElfAction.Collect, 0.35 + p.Curiosity * 0.4));
        }

        if (elf.Count(ResourceType.Gift) > 0)
        {
            _options.Add((ElfAction.GiveGift, 0.35 + p.Generosity * 0.6));
        }

        _options.Add((ElfAction.Farm, FarmScore(elf)));
        _options.Add((ElfAction.TendAnimal, TendScore(elf)));
        _options.Add((ElfAction.Hunt, HuntScore(elf)));

        for (var i = 0; i < _options.Count; i++)
        {
            _options[i] = (_options[i].Action, _options[i].Score + _rng.NextDouble() * 0.12);
        }

        _options.Sort((a, b) => b.Score.CompareTo(a.Score));
        foreach (var (action, score) in _options)
        {
            if (score > 0 && Begin(elf, action))
            {
                return;
            }
        }

        BeginExplore(elf);
    }

    /// <summary>Elves are drawn toward a visible crowd at a Christmas tree, which lets gatherings snowball.</summary>
    private double CrowdAttraction(Elf elf)
    {
        var crowd = 0;
        foreach (var other in World.Elves)
        {
            if (other.Action == ElfAction.Gathering && other.ActionProgress > 0 && Distance(elf, other) <= 20)
            {
                crowd++;
            }
        }

        return 0.14 * Math.Min(crowd, 6) * (0.5 + elf.Personality.Sociability);
    }

    private bool DecideToddler(Elf elf)
    {
        var parent = LivingParent(elf);
        if (parent is null)
        {
            return false;
        }

        if (elf.Hunger > 0.6 && BeginSeekFood(elf, allowExplore: false))
        {
            return true;
        }

        if (elf.Energy < 0.3)
        {
            return Begin(elf, ElfAction.Rest);
        }

        SetAction(elf, ElfAction.FollowParent, parent.X, parent.Y, parent.Id, 12);
        return true;
    }

    private Elf? LivingParent(Elf elf)
    {
        var a = elf.ParentA is { } idA ? World.FindElf(idA) : null;
        if (a is not null)
        {
            return a;
        }

        return elf.ParentB is { } idB ? World.FindElf(idB) : null;
    }

    private bool HasSomethingToDeposit(Elf elf, bool siteNeedsWood) =>
        elf.FoodCarried >= 3
        || (elf.Count(ResourceType.Magic) > 0 && elf.Energy > 0.6)
        || (elf.Count(ResourceType.Wood) > 0 && !siteNeedsWood)
        || (elf.Count(ResourceType.Stone) > 0 && NearestSite(elf, s => s.NeedsStone) is null)
        || elf.Count(ResourceType.Tool) > 0;

    private void SetAction(Elf elf, ElfAction action, int x, int y, Guid? targetId, int timeout)
    {
        elf.Action = action;
        elf.TargetX = Math.Clamp(x, 0, World.Width - 1);
        elf.TargetY = Math.Clamp(y, 0, World.Height - 1);
        elf.TargetId = targetId;
        elf.ActionTicks = timeout;
        elf.ActionProgress = 0;
    }

    private void Idle(Elf elf)
    {
        elf.Action = ElfAction.Idle;
        elf.TargetId = null;
        elf.ActionTicks = 0;
        elf.ActionProgress = 0;
    }

    private bool Begin(Elf elf, ElfAction action) => action switch
    {
        ElfAction.SeekFood => BeginSeekFood(elf, allowExplore: true),
        ElfAction.Rest => BeginRest(elf),
        ElfAction.Socialize => BeginSocialize(elf),
        ElfAction.Gathering => BeginGathering(elf),
        ElfAction.Explore => BeginExplore(elf),
        ElfAction.GatherWood => BeginGatherWood(elf),
        ElfAction.Build => BeginBuild(elf),
        ElfAction.Bake => BeginAtBuilding(elf, ElfAction.Bake, BuildingType.Bakery),
        ElfAction.Craft => BeginAtBuilding(elf, ElfAction.Craft, BuildingType.Workshop),
        ElfAction.Deposit => BeginDeposit(elf),
        ElfAction.Collect => BeginCollect(elf),
        ElfAction.GiveGift => BeginGiveGift(elf),
        ElfAction.Farm => BeginFarm(elf),
        ElfAction.TendAnimal => BeginTend(elf),
        ElfAction.Hunt => BeginHunt(elf),
        ElfAction.Mine => BeginMine(elf),
        _ => false
    };

    private bool BeginSeekFood(Elf elf, bool allowExplore)
    {
        var pile = NearestVisiblePile(elf, p => IsFood(p.Type));
        var ripe = NearestRipeField(elf, SimConstants.VisionRadius);
        if (ripe is not null && (pile is null || Distance(elf.X, elf.Y, ripe.X, ripe.Y) < Distance(elf.X, elf.Y, pile.X, pile.Y)))
        {
            SetAction(elf, ElfAction.SeekFood, ripe.X, ripe.Y, ripe.Id, 40);
            return true;
        }

        if (pile is not null)
        {
            SetAction(elf, ElfAction.SeekFood, pile.X, pile.Y, pile.Id, 40);
            return true;
        }

        var store = NearestKnownBuilding(elf, b => b.Completed && b.FoodStored > 0);
        var place = elf.KnownPlaces.Where(p => p.Concept == Concept.Food)
            .MinBy(p => Distance(elf.X, elf.Y, p.X, p.Y));

        var storeDistance = store is null ? int.MaxValue : Distance(elf.X, elf.Y, store.X, store.Y);
        var placeDistance = place is null ? int.MaxValue : Distance(elf.X, elf.Y, place.X, place.Y);
        if (store is not null && storeDistance <= placeDistance + 4)
        {
            SetAction(elf, ElfAction.SeekFood, store.X, store.Y, store.Id, 60);
            return true;
        }

        if (place is not null)
        {
            SetAction(elf, ElfAction.SeekFood, place.X, place.Y, null, 60);
            return true;
        }

        if (!allowExplore)
        {
            return false;
        }

        // No idea where food is: wander toward a remembered forest, or anywhere.
        var forest = elf.KnownPlaces.Where(p => p.Concept == Concept.Forest)
            .OrderBy(_ => _rng.Next()).FirstOrDefault();
        if (forest is not null && Distance(elf.X, elf.Y, forest.X, forest.Y) > 2)
        {
            SetAction(elf, ElfAction.SeekFood, forest.X + _rng.Next(-3, 4), forest.Y + _rng.Next(-3, 4), null, 40);
            return true;
        }

        var (x, y) = RandomDestination(elf, 6, 16);
        SetAction(elf, ElfAction.SeekFood, x, y, null, 30);
        return true;
    }

    private bool BeginRest(Elf elf)
    {
        if (elf.Energy > 0.15)
        {
            // Families sleep in their own house; the admired leader in the castle.
            var home = World.Buildings.FirstOrDefault(b => b.Completed
                && ((b.Type == BuildingType.House && b.OwnerFamilyId is not null && b.OwnerFamilyId == elf.FamilyId)
                    || (b.Type == BuildingType.Castle && World.AdmiredElfId == elf.Id))
                && Distance(elf.X, elf.Y, b.X, b.Y) <= 25);
            var shelter = home ?? NearestKnownBuilding(elf, b => b.Completed && b.Type is not (BuildingType.ChristmasTree or BuildingType.Wall));
            if (shelter is not null && Distance(elf.X, elf.Y, shelter.X, shelter.Y) <= (home is null ? 14 : 25))
            {
                SetAction(elf, ElfAction.Rest, shelter.X + _rng.Next(-1, 2), shelter.Y + _rng.Next(-1, 2), shelter.Id, 60);
                return true;
            }
        }

        SetAction(elf, ElfAction.Rest, elf.X, elf.Y, null, 60);
        return true;
    }

    private bool BeginSocialize(Elf elf)
    {
        Elf? best = null;
        var bestScore = double.MinValue;
        foreach (var other in World.Elves)
        {
            if (other == elf || other.IsToddler)
            {
                continue;
            }

            var distance = Distance(elf, other);
            if (distance > 15)
            {
                continue;
            }

            var score = elf.Relationships.Get(other.Id)
                        + 30 * elf.Personality.Similarity(other.Personality)
                        + (other.Id == elf.PartnerId ? 25 : 0)
                        - distance
                        + _rng.NextDouble() * 25;
            if (score > bestScore)
            {
                bestScore = score;
                best = other;
            }
        }

        if (best is null || bestScore < -30)
        {
            return BeginGathering(elf);
        }

        SetAction(elf, ElfAction.Socialize, best.X, best.Y, best.Id, 30);
        return true;
    }

    private static bool IsGatheringPlace(Building b) => b.Completed && b.Type is BuildingType.ChristmasTree or BuildingType.Shrine;

    private bool BeginGathering(Elf elf)
    {
        var tree = NearestKnownBuilding(elf, IsGatheringPlace);
        if (tree is null || Distance(elf.X, elf.Y, tree.X, tree.Y) > 40)
        {
            return false;
        }

        SetAction(elf, ElfAction.Gathering, tree.X + _rng.Next(-2, 3), tree.Y + _rng.Next(-2, 3), tree.Id, 30);
        return true;
    }

    private bool BeginExplore(Elf elf)
    {
        var (x, y) = RandomDestination(elf, 6, 10 + (int)(elf.Personality.Curiosity * 14));
        SetAction(elf, ElfAction.Explore, x, y, null, 35);
        return true;
    }

    private (int X, int Y) RandomDestination(Elf elf, int minDistance, int maxDistance)
    {
        var cautious = elf.Personality.Courage < 0.5;
        return RandomReachable(elf.X, elf.Y, minDistance, maxDistance,
                   (x, y) => !cautious || !elf.KnownPlaces.Any(p => p.Concept == Concept.Danger && Distance(p.X, p.Y, x, y) <= 4))
               ?? RandomReachable(elf.X, elf.Y, 2, maxDistance)
               ?? (elf.X, elf.Y);
    }

    private bool BeginGatherWood(Elf elf)
    {
        if (!elf.HasTool)
        {
            var workshop = NearestBuilding(elf, BuildingType.Workshop, b => b.Count(ResourceType.Tool) > 0);
            if (workshop is not null && Distance(elf.X, elf.Y, workshop.X, workshop.Y) <= 15)
            {
                SetAction(elf, ElfAction.Collect, workshop.X, workshop.Y, workshop.Id, 40);
                return true;
            }
        }

        var forest = NearestTile(elf, TileType.Forest, 10);
        if (forest is null)
        {
            var known = elf.KnownPlaces.Where(p => p.Concept == Concept.Forest).MinBy(p => Distance(elf.X, elf.Y, p.X, p.Y));
            if (known is null)
            {
                return false;
            }

            forest = (known.X, known.Y);
        }

        SetAction(elf, ElfAction.GatherWood, forest.Value.X, forest.Value.Y, null, 60);
        return true;
    }

    private bool BeginBuild(Elf elf)
    {
        var site = NearestSite(elf, s => (s.NeedsWood && elf.Count(ResourceType.Wood) > 0)
                                         || (s.NeedsStone && elf.Count(ResourceType.Stone) > 0));
        if (site is null)
        {
            return false;
        }

        SetAction(elf, ElfAction.Build, site.X, site.Y, site.Id, 60);
        return true;
    }

    private (int X, int Y)? NearestRockFace(Elf elf, int radius)
    {
        for (var r = 1; r <= radius; r++)
        {
            for (var dy = -r; dy <= r; dy++)
            {
                for (var dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r)
                    {
                        continue;
                    }

                    var x = elf.X + dx;
                    var y = elf.Y + dy;
                    if (Reachable(elf.X, elf.Y, x, y) && CountNeighbours(x, y, TileType.Rock) > 0)
                    {
                        return (x, y);
                    }
                }
            }
        }

        return null;
    }

    private bool BeginMine(Elf elf)
    {
        var store = NearestKnownBuilding(elf, b => b.Completed && b.Count(ResourceType.Stone) > 0);
        if (store is not null && Distance(elf.X, elf.Y, store.X, store.Y) <= 20)
        {
            SetAction(elf, ElfAction.Collect, store.X, store.Y, store.Id, 40);
            return true;
        }

        var face = NearestRockFace(elf, 18);
        if (face is null)
        {
            return false;
        }

        SetAction(elf, ElfAction.Mine, face.Value.X, face.Value.Y, null, 60);
        return true;
    }

    private bool BeginAtBuilding(Elf elf, ElfAction action, BuildingType type)
    {
        var building = NearestBuilding(elf, type, null);
        if (building is null)
        {
            return false;
        }

        SetAction(elf, action, building.X, building.Y, building.Id, 50);
        return true;
    }

    private bool BeginDeposit(Elf elf)
    {
        Building? target = null;
        if (elf.Count(ResourceType.Magic) > 0)
        {
            target = NearestBuilding(elf, BuildingType.Bakery, null);
        }

        if (target is null && (elf.Count(ResourceType.Wood) > 0 || elf.Count(ResourceType.Tool) > 0))
        {
            target = NearestBuilding(elf, BuildingType.Workshop, null);
        }

        if (target is null && elf.FoodCarried >= 2)
        {
            target = NearestKnownBuilding(elf, b => b.Completed && b.Type is BuildingType.Storage or BuildingType.Bakery);
        }

        if (target is null && elf.Count(ResourceType.Stone) > 0)
        {
            target = NearestBuilding(elf, BuildingType.Storage, null);
        }

        if (target is null)
        {
            return false;
        }

        SetAction(elf, ElfAction.Deposit, target.X, target.Y, target.Id, 60);
        return true;
    }

    private bool BeginCollect(Elf elf)
    {
        var item = NearestVisiblePile(elf, p => p.Type is ResourceType.Gift or ResourceType.Tool or ResourceType.Magic)
                   ?? NearestVisiblePile(elf, p => IsFood(p.Type));
        if (item is null)
        {
            var place = elf.KnownPlaces.Where(p => p.Concept is Concept.Food or Concept.Gift or Concept.Tool or Concept.Energy)
                .MinBy(p => Distance(elf.X, elf.Y, p.X, p.Y));
            if (place is null)
            {
                return false;
            }

            SetAction(elf, ElfAction.Collect, place.X, place.Y, null, 40);
            return true;
        }

        SetAction(elf, ElfAction.Collect, item.X, item.Y, item.Id, 40);
        return true;
    }

    private bool BeginGiveGift(Elf elf)
    {
        Elf? receiver = null;
        var bestScore = 10.0;
        foreach (var other in World.Elves)
        {
            if (other == elf || Distance(elf, other) > 25)
            {
                continue;
            }

            var score = elf.Relationships.Get(other.Id)
                        + (other.ParentA == elf.Id || other.ParentB == elf.Id ? 40 : 0)
                        + (other.Id == elf.PartnerId ? 30 : 0)
                        + (1 - other.Happiness) * 20 * elf.Personality.Generosity;
            if (score > bestScore)
            {
                bestScore = score;
                receiver = other;
            }
        }

        if (receiver is null)
        {
            return false;
        }

        SetAction(elf, ElfAction.GiveGift, receiver.X, receiver.Y, receiver.Id, 50);
        return true;
    }

    // ---------------------------------------------------------------- Queries

    private bool KnowsBuilding(Elf elf, Building building) =>
        Distance(elf.X, elf.Y, building.X, building.Y) <= SimConstants.VisionRadius + 4
        || elf.KnownPlaces.Any(p => Distance(p.X, p.Y, building.X, building.Y) <= 1);

    private Building? NearestKnownBuilding(Elf elf, Func<Building, bool> predicate)
    {
        Building? best = null;
        var bestDistance = int.MaxValue;
        foreach (var building in World.Buildings)
        {
            if (!predicate(building))
            {
                continue;
            }

            var distance = Distance(elf.X, elf.Y, building.X, building.Y);
            if (distance < bestDistance && KnowsBuilding(elf, building))
            {
                bestDistance = distance;
                best = building;
            }
        }

        return best;
    }

    private Building? NearestBuilding(Elf elf, BuildingType type, Func<Building, bool>? predicate) =>
        NearestKnownBuilding(elf, b => b.Completed && b.Type == type
                                       && Distance(elf.X, elf.Y, b.X, b.Y) <= 35
                                       && (predicate is null || predicate(b)));

    /// <summary>Construction sites are noticed from afar: the hammering can be heard across the snow.</summary>
    private Building? NearestSite(Elf elf, Func<Building, bool>? predicate = null)
    {
        Building? best = null;
        var bestDistance = 36;
        foreach (var building in World.Buildings)
        {
            if (building.Completed || (predicate is not null && !predicate(building)))
            {
                continue;
            }

            var distance = Distance(elf.X, elf.Y, building.X, building.Y);
            if (distance < bestDistance && Reachable(elf.X, elf.Y, building.X, building.Y))
            {
                bestDistance = distance;
                best = building;
            }
        }

        return best;
    }

    private static int PlantFood(Building building) =>
        building.Count(ResourceType.Berry) + building.Count(ResourceType.Mushroom) + building.Count(ResourceType.Nut);

    private ResourcePile? NearestVisiblePile(Elf elf, Func<ResourcePile, bool> predicate)
    {
        ResourcePile? best = null;
        var bestDistance = SimConstants.VisionRadius + 1;
        foreach (var pile in PilesAround(elf.X, elf.Y, SimConstants.VisionRadius))
        {
            var distance = Distance(elf.X, elf.Y, pile.X, pile.Y);
            if (distance < bestDistance && predicate(pile))
            {
                bestDistance = distance;
                best = pile;
            }
        }

        return best;
    }

    private (int X, int Y)? NearestTile(Elf elf, TileType type, int maxRadius)
    {
        for (var radius = 0; radius <= maxRadius; radius++)
        {
            (int, int)? found = null;
            var count = 0;
            for (var dy = -radius; dy <= radius; dy++)
            {
                for (var dx = -radius; dx <= radius; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                    {
                        continue;
                    }

                    var x = elf.X + dx;
                    var y = elf.Y + dy;
                    if (World.InBounds(x, y) && World.TileAt(x, y) == type && Reachable(elf.X, elf.Y, x, y) && _rng.Next(++count) == 0)
                    {
                        found = (x, y);
                    }
                }
            }

            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }
}
