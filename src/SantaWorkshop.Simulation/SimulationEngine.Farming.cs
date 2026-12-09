using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

/// <summary>
/// Farming is never taught. Berries eaten or left to rot near a settlement occasionally sprout into wild bushes.
/// An elf harvesting such a bush may realise the connection and start planting on purpose; others copy what they see.
/// </summary>
public sealed partial class SimulationEngine
{
    private const int MaxWildFields = 15;
    private static readonly int[] FarmerMilestones = [3, 10, 25];

    private Field? FieldAt(int x, int y)
    {
        foreach (var field in World.Fields)
        {
            if (field.X == x && field.Y == y)
            {
                return field;
            }
        }

        return null;
    }

    private Field? FindField(Guid? id)
    {
        if (id is null)
        {
            return null;
        }

        foreach (var field in World.Fields)
        {
            if (field.Id == id)
            {
                return field;
            }
        }

        return null;
    }

    /// <summary>A seed may take root where berries were eaten or rotted on open snow near a settlement.</summary>
    private void MaybeSprout(int x, int y, double chance)
    {
        if (!World.InBounds(x, y) || World.TileAt(x, y) != TileType.Snow || FieldAt(x, y) is not null
            || BuildingAt(x, y) is not null || !IsNearBuilding(x, y, 8) || !Chance(chance)
            || World.Fields.Count(f => f.Wild) >= MaxWildFields)
        {
            return;
        }

        World.Fields.Add(new Field { Id = NewId(), X = x, Y = y, Wild = true, PlantedDay = World.Day, LastTendedDay = World.Day });
    }

    private void GrowFields()
    {
        foreach (var field in World.Fields.ToList())
        {
            if (World.Day - field.LastTendedDay > 30)
            {
                World.Fields.Remove(field);
                continue;
            }

            var farmerSkill = field.FarmerId is { } id ? World.FindElf(id)?.Skill(Activity.Farming) ?? 0 : 0;
            var days = field.Wild ? 8 : Math.Max(1.5, World.Settings.FarmGrowthDays - 2 * farmerSkill);
            field.Growth = Math.Min(1, field.Growth + 1 / days);
        }
    }

    private Field? NearestRipeField(Elf elf, int range)
    {
        Field? best = null;
        var bestDistance = range + 1;
        foreach (var field in World.Fields)
        {
            var distance = Distance(elf.X, elf.Y, field.X, field.Y);
            if (field.Ripe && distance < bestDistance)
            {
                bestDistance = distance;
                best = field;
            }
        }

        return best;
    }

    private void Harvest(Elf elf, Field field)
    {
        var yield = field.Wild ? 2 : Math.Max(1, (int)Math.Round((4 + elf.Skill(Activity.Farming) * 4) * World.Settings.FarmYield));
        elf.AddItem(ResourceType.Berry, yield);
        field.Growth = 0;
        field.LastTendedDay = World.Day;

        if (elf.KnowsFarming)
        {
            AddSkill(elf, Activity.Farming, 0.02);
        }
        else if (field.Wild && !elf.IsChild && Chance(0.04 + 0.2 * elf.Personality.Intelligence))
        {
            DiscoverFarming(elf);
        }

        if (!field.Wild && Milestone("first-planted-harvest"))
        {
            Log(EventCategory.Discovery, EventImportance.Major, "farm.firstHarvest", elf.Name);
        }
    }

    private void DiscoverFarming(Elf elf)
    {
        elf.KnowsFarming = true;
        AddSkill(elf, Activity.Farming, 0.1);
        Remember(elf, "Discovery", Guid.Empty, "Realised that berries grow into bushes", 0.6);
        var first = Milestone("farming");
        Log(EventCategory.Discovery, first ? EventImportance.Major : EventImportance.Minor,
            first ? "farm.discovered" : "farm.rediscovered", elf.Name);
        CheckFarmerMilestones();
    }

    private void LearnFarming(Elf learner, Elf teacher)
    {
        learner.KnowsFarming = true;
        AddSkill(learner, Activity.Farming, 0.05);
        learner.Relationships.Adjust(teacher.Id, 5);
        Log(EventCategory.Discovery, EventImportance.Minor, "farm.learned", learner.Name, teacher.Name);
        CheckFarmerMilestones();
    }

    private void CheckFarmerMilestones()
    {
        var farmers = World.Elves.Count(e => e.KnowsFarming);
        foreach (var milestone in FarmerMilestones)
        {
            if (farmers >= milestone && Milestone($"farmers-{milestone}"))
            {
                Log(EventCategory.Discovery, EventImportance.Major, "farm.spread", milestone.ToString());
            }
        }
    }

    private int FieldsNear(Elf elf, int range) =>
        World.Fields.Count(f => !f.Wild && Distance(elf.X, elf.Y, f.X, f.Y) <= range);

    private double FarmScore(Elf elf)
    {
        if (!elf.KnowsFarming || elf.IsChild)
        {
            return 0;
        }

        var skill = elf.Skill(Activity.Farming);
        if (NearestRipeField(elf, 25) is not null)
        {
            return 0.45 + skill * 0.4;
        }

        if (elf.Count(ResourceType.Berry) > 0 && FieldsNear(elf, 20) < 4 + skill * 10)
        {
            return 0.2 + skill * 0.6 + Math.Min(0.3, elf.Memory.Count(MemoryTypes.Starving) * 0.1);
        }

        return 0;
    }

    private bool BeginFarm(Elf elf)
    {
        var ripe = NearestRipeField(elf, 25);
        if (ripe is not null)
        {
            SetAction(elf, ElfAction.Farm, ripe.X, ripe.Y, ripe.Id, 45);
            return true;
        }

        if (elf.Count(ResourceType.Berry) == 0 || ChoosePlot(elf) is not { } plot)
        {
            return false;
        }

        SetAction(elf, ElfAction.Farm, plot.X, plot.Y, null, 45);
        return true;
    }

    /// <summary>Plots cluster next to buildings and existing fields, so farmland grows around villages.</summary>
    private (int X, int Y)? ChoosePlot(Elf elf)
    {
        var anchor = NearestKnownBuilding(elf, b => b.Completed && b.Type != BuildingType.ChristmasTree)
                     ?? NearestKnownBuilding(elf, b => b.Completed);
        if (anchor is null || Distance(elf.X, elf.Y, anchor.X, anchor.Y) > 30)
        {
            return null;
        }

        (int X, int Y)? best = null;
        var bestScore = -1;
        for (var attempt = 0; attempt < 25; attempt++)
        {
            var x = anchor.X + _rng.Next(-6, 7);
            var y = anchor.Y + _rng.Next(-6, 7);
            if (!World.InBounds(x, y) || World.TileAt(x, y) != TileType.Snow || FieldAt(x, y) is not null
                || PileAt(x, y) is not null || World.Buildings.Any(b => Distance(b.X, b.Y, x, y) < 2))
            {
                continue;
            }

            var score = World.Fields.Count(f => !f.Wild && Distance(f.X, f.Y, x, y) == 1);
            if (score > bestScore)
            {
                bestScore = score;
                best = (x, y);
            }
        }

        return best;
    }

    private void ArriveFarm(Elf elf)
    {
        var field = FindField(elf.TargetId);
        if (field is not null)
        {
            if (field.Ripe)
            {
                Harvest(elf, field);
            }

            Idle(elf);
            return;
        }

        KeepBusy(elf);
        elf.ActionProgress++;
        if (elf.ActionProgress < 3)
        {
            return;
        }

        if (FieldAt(elf.X, elf.Y) is not null || !elf.TakeItem(ResourceType.Berry))
        {
            Idle(elf);
            return;
        }

        World.Fields.Add(new Field
        {
            Id = NewId(), X = elf.X, Y = elf.Y, FarmerId = elf.Id, PlantedDay = World.Day, LastTendedDay = World.Day
        });
        AddSkill(elf, Activity.Farming, 0.03);

        // Watching someone plant is how the knowledge spreads.
        foreach (var other in World.Elves)
        {
            if (other == elf || other.KnowsFarming || other.IsToddler || Distance(elf, other) > SimConstants.VisionRadius)
            {
                continue;
            }

            var ownChild = other.ParentA == elf.Id || other.ParentB == elf.Id;
            if (Chance(0.04 + 0.12 * other.Personality.Intelligence + (ownChild ? 0.3 : 0)))
            {
                LearnFarming(other, elf);
            }
        }

        Idle(elf);
    }

    private void InheritFarming(Elf elf)
    {
        if (elf.KnowsFarming)
        {
            return;
        }

        var parents = new[] { elf.ParentA, elf.ParentB }.Select(id => id is { } p ? World.FindElf(p) : null);
        if (parents.Any(p => p?.KnowsFarming == true) && Chance(0.6))
        {
            elf.KnowsFarming = true;
            AddSkill(elf, Activity.Farming, 0.05);
            Log(EventCategory.Discovery, EventImportance.Minor, "farm.inherited", elf.Name);
            CheckFarmerMilestones();
        }
    }
}
