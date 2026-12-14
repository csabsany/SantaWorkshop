using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

/// <summary>
/// Hunting is discovered, not taught: a hungry, brave elf that gets close to a cornered animal may grab it.
/// Knowledge spreads by watching; big Vezeró can only be brought down when several hunters attack together.
/// Hunters who already own a tool can craft a bow at a workshop and then shoot prey from several tiles away.
/// </summary>
public sealed partial class SimulationEngine
{
    private static readonly int[] HunterMilestones = [3, 10, 25];

    private static bool IsPrey(Animal animal) =>
        animal.Kind is AnimalKind.Lokatepe or AnimalKind.Vezero || (animal.Kind == AnimalKind.Reindeer && animal.TamedBy is null);

    private static int MeatOf(AnimalKind kind) => kind switch
    {
        AnimalKind.Lokatepe => 2,
        AnimalKind.Reindeer => 4,
        _ => 9
    };

    /// <summary>Accidental first catches: hunger and courage make an elf grab an animal that froze right next to it.</summary>
    private void TryAccidentalCatch(Elf elf)
    {
        if (elf.KnowsHunting || elf.IsChild || elf.Hunger < 0.6 || elf.Personality.Courage < 0.45
            || (World.Tick + elf.Id.GetHashCode()) % 3 != 0)
        {
            return;
        }

        var prey = World.Animals.FirstOrDefault(a => a.Kind is AnimalKind.Lokatepe or AnimalKind.Reindeer && a.TamedBy is null
                                                     && Distance(elf.X, elf.Y, a.X, a.Y) <= 1);
        if (prey is null || !Chance(0.06 + 0.1 * elf.Personality.Courage))
        {
            return;
        }

        KillAnimal(prey, [elf]);
        elf.KnowsHunting = true;
        AddSkill(elf, Activity.Hunting, 0.1);
        Remember(elf, "Discovery", Guid.Empty, "Caught an animal and ate its meat", 0.5);
        var first = Milestone("hunting");
        Log(EventCategory.Discovery, first ? EventImportance.Major : EventImportance.Minor,
            first ? "hunt.discovered" : "hunt.rediscovered", elf.Name, $"§a.{prey.Kind}");
        CheckHunterMilestones();
    }

    private void CheckHunterMilestones()
    {
        var hunters = World.Elves.Count(e => e.KnowsHunting);
        foreach (var milestone in HunterMilestones)
        {
            if (hunters >= milestone && Milestone($"hunters-{milestone}"))
            {
                Log(EventCategory.Discovery, EventImportance.Major, "hunt.spread", milestone.ToString());
            }
        }
    }

    private int HuntersOn(Animal animal, int range) =>
        World.Elves.Count(e => e.Action == ElfAction.Hunt && e.TargetId == animal.Id
                               && Distance(e.X, e.Y, animal.X, animal.Y) <= range);

    /// <summary>Picks prey; animals already chased by others are preferred, which is how group hunts form.</summary>
    private Animal? ChoosePrey(Elf elf, int range)
    {
        Animal? best = null;
        var bestScore = double.MaxValue;
        var huntersNearby = World.Elves.Count(e => e != elf && e.Action == ElfAction.Hunt && Distance(elf, e) <= 8);
        foreach (var animal in World.Animals)
        {
            if (!IsPrey(animal))
            {
                continue;
            }

            var distance = Distance(elf.X, elf.Y, animal.X, animal.Y);
            if (distance > range || !Reachable(elf.X, elf.Y, animal.X, animal.Y))
            {
                continue;
            }

            if (animal.Kind == AnimalKind.Vezero && huntersNearby < 2 && elf.Personality.Courage < 0.85)
            {
                continue;
            }

            var score = distance - 6 * HuntersOn(animal, 10) - (animal.Kind == AnimalKind.Vezero ? 3 : 0);
            if (score < bestScore)
            {
                bestScore = score;
                best = animal;
            }
        }

        return best;
    }

    private double HuntScore(Elf elf)
    {
        if (!elf.KnowsHunting || elf.IsChild || elf.FoodCarried >= 3)
        {
            return 0;
        }

        var prey = ChoosePrey(elf, 12);
        if (prey is null && !elf.KnownPlaces.Any(p => p.Concept == Concept.Animal))
        {
            return 0;
        }

        return 0.12 + elf.Skill(Activity.Hunting) * 0.5 + elf.Hunger * 0.5 + elf.Personality.Courage * 0.15
               + (prey is not null && HuntersOn(prey, 10) > 0 ? 0.25 : 0);
    }

    private bool BeginHunt(Elf elf)
    {
        var prey = ChoosePrey(elf, 12);
        if (prey is not null)
        {
            SetAction(elf, ElfAction.Hunt, prey.X, prey.Y, prey.Id, 40);
            return true;
        }

        var ground = elf.KnownPlaces.Where(p => p.Concept == Concept.Animal).MinBy(p => Distance(elf.X, elf.Y, p.X, p.Y));
        if (ground is null)
        {
            return false;
        }

        SetAction(elf, ElfAction.Hunt, ground.X, ground.Y, null, 40);
        return true;
    }

    private void ArriveHunt(Elf elf)
    {
        var prey = FindAnimal(elf.TargetId);
        if (prey is null)
        {
            var found = ChoosePrey(elf, SimConstants.VisionRadius);
            if (found is not null && elf.ActionTicks > 0)
            {
                SetAction(elf, ElfAction.Hunt, found.X, found.Y, found.Id, Math.Max(elf.ActionTicks, 15));
                return;
            }

            ForgetPlace(elf, Concept.Animal, elf.X, elf.Y);
            Idle(elf);
            return;
        }

        KeepBusy(elf);
        // Marks the elf as actively engaging prey so the renderer can animate the attack.
        elf.ActionProgress = 1;
        var distance = Distance(elf.X, elf.Y, prey.X, prey.Y);
        var skill = elf.Skill(Activity.Hunting) + (elf.HasTool ? 0.15 : 0) + (elf.HasBow ? 0.25 : 0);
        switch (prey.Kind)
        {
            case AnimalKind.Lokatepe when Chance(0.25 + skill * 0.4):
            case AnimalKind.Reindeer when Chance(0.2 + skill * 0.35):
                KillAnimal(prey, [elf]);
                Idle(elf);
                break;
            case AnimalKind.Vezero:
                var hunters = World.Elves.Where(e => e.Action == ElfAction.Hunt && e.TargetId == prey.Id
                                                     && Distance(e.X, e.Y, prey.X, prey.Y) <= (e.HasBow ? SimConstants.BowRange : 1)).ToList();
                if (hunters.Count >= 3 && Chance(0.35 + skill * 0.2))
                {
                    var first = Milestone("first-group-hunt");
                    KillAnimal(prey, hunters);
                    Log(EventCategory.Society, first ? EventImportance.Major : EventImportance.Minor,
                        first ? "hunt.group.first" : "hunt.group", hunters.Count.ToString());
                    foreach (var hunter in hunters)
                    {
                        Remember(hunter, "Group hunt", Guid.Empty, "Brought down a vezero together", 0.6);
                        foreach (var other in hunters.Where(o => o != hunter))
                        {
                            hunter.Relationships.Adjust(other.Id, 8);
                        }

                        Idle(hunter);
                    }
                }
                else if (hunters.Count < 3 && distance <= 1 && Chance(0.12))
                {
                    // The beast fights back against hunters who come too few.
                    elf.Health -= 0.25;
                    elf.Happiness = Math.Max(0, elf.Happiness - 0.15);
                    Remember(elf, MemoryTypes.WasAttacked, Guid.Empty, "Was gored by a vezero", -0.7);
                    LearnPlace(elf, Concept.Danger, prey.X, prey.Y, heard: false);
                    Log(EventCategory.Danger, EventImportance.Normal, "vezero.attack", elf.Name);
                    Idle(elf);
                    if (elf.Health <= 0)
                    {
                        Die(elf, "vezero");
                    }
                }

                break;
        }
    }

    private void KillAnimal(Animal prey, List<Elf> hunters)
    {
        World.Animals.Remove(prey);
        var meat = MeatOf(prey.Kind);
        foreach (var hunter in hunters)
        {
            var share = Math.Min(meat, Math.Max(1, (int)Math.Ceiling(MeatOf(prey.Kind) / (double)hunters.Count)));
            share = Math.Min(share, Math.Max(0, 5 - hunter.FoodCarried));
            hunter.AddItem(ResourceType.Meat, share);
            meat -= share;
            AddSkill(hunter, Activity.Hunting, 0.04);
            hunter.KnowsHunting = true;
        }

        if (meat > 0)
        {
            AddPile(prey.X, prey.Y, ResourceType.Meat, meat, fromSky: false);
        }

        // Watching a successful hunt is how others learn.
        var leader = hunters[0];
        foreach (var other in World.Elves)
        {
            if (other.KnowsHunting || other.IsToddler || Distance(other, leader) > SimConstants.VisionRadius)
            {
                continue;
            }

            var ownChild = other.ParentA == leader.Id || other.ParentB == leader.Id;
            if (Chance(0.05 + 0.15 * other.Personality.Courage + (ownChild ? 0.3 : 0)))
            {
                other.KnowsHunting = true;
                AddSkill(other, Activity.Hunting, 0.05);
                Log(EventCategory.Discovery, EventImportance.Minor, "hunt.learned", other.Name, leader.Name);
                CheckHunterMilestones();
            }
        }
    }

    private void InheritHunting(Elf elf)
    {
        if (elf.KnowsHunting)
        {
            return;
        }

        var parents = new[] { elf.ParentA, elf.ParentB }.Select(id => id is { } p ? World.FindElf(p) : null);
        if (parents.Any(p => p?.KnowsHunting == true) && Chance(0.5))
        {
            elf.KnowsHunting = true;
            AddSkill(elf, Activity.Hunting, 0.05);
            Log(EventCategory.Discovery, EventImportance.Minor, "hunt.inherited", elf.Name);
            CheckHunterMilestones();
        }
    }
}
