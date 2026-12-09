using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

/// <summary>
/// Player-introduced animals. Reindeer can be tamed by elves who keep feeding them; wolves hunt and can be
/// driven away only when brave elves stand together. None of these outcomes are scripted for a particular elf.
/// </summary>
public sealed partial class SimulationEngine
{
    private const int MaxReindeer = 30;

    public void SpawnReindeer(int x, int y)
    {
        var first = AddAnimal(AnimalKind.Reindeer, x, y);
        for (var i = 0; i < 2; i++)
        {
            AddAnimal(AnimalKind.Reindeer, x + _rng.Next(-2, 3), y + _rng.Next(-2, 3));
        }

        Log(EventCategory.Player, EventImportance.Minor, "player.reindeer", first.X.ToString(), first.Y.ToString());
    }

    public void SpawnWolf(int x, int y)
    {
        var wolf = AddAnimal(AnimalKind.Wolf, x, y);
        wolf.Hunger = 0.3;
        Log(EventCategory.Player, EventImportance.Minor, "player.wolf", wolf.X.ToString(), wolf.Y.ToString());
    }

    private Animal AddAnimal(AnimalKind kind, int x, int y)
    {
        x = Math.Clamp(x, 0, World.Width - 1);
        y = Math.Clamp(y, 0, World.Height - 1);
        var animal = new Animal
        {
            Id = NewId(),
            Kind = kind,
            X = x,
            Y = y,
            TargetX = x,
            TargetY = y,
            BornDay = World.Day,
            MaxAge = kind == AnimalKind.Reindeer ? 300 + _rng.Next(150) : 400
        };
        World.Animals.Add(animal);
        return animal;
    }

    private Animal? FindAnimal(Guid? id)
    {
        if (id is null)
        {
            return null;
        }

        foreach (var animal in World.Animals)
        {
            if (animal.Id == id)
            {
                return animal;
            }
        }

        return null;
    }

    private Animal? NearestAnimal(int x, int y, AnimalKind kind, int range, Func<Animal, bool>? predicate = null)
    {
        Animal? best = null;
        var bestDistance = range + 1;
        foreach (var animal in World.Animals)
        {
            var distance = Distance(x, y, animal.X, animal.Y);
            if (animal.Kind == kind && distance < bestDistance && (predicate is null || predicate(animal)))
            {
                bestDistance = distance;
                best = animal;
            }
        }

        return best;
    }

    private void UpdateAnimals()
    {
        foreach (var animal in World.Animals.ToArray())
        {
            if (animal.Kind == AnimalKind.Reindeer)
            {
                UpdateReindeer(animal);
            }
            else
            {
                UpdateWolf(animal);
            }
        }
    }

    private void StepAnimal(Animal animal)
    {
        animal.TargetX = Math.Clamp(animal.TargetX, 0, World.Width - 1);
        animal.TargetY = Math.Clamp(animal.TargetY, 0, World.Height - 1);
        animal.X += Math.Sign(animal.TargetX - animal.X);
        animal.Y += Math.Sign(animal.TargetY - animal.Y);
    }

    private void RunAwayFrom(Animal animal, int fromX, int fromY, int distance)
    {
        var dx = animal.X - fromX;
        var dy = animal.Y - fromY;
        var length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        animal.TargetX = animal.X + (int)Math.Round(dx / length * distance) + _rng.Next(-2, 3);
        animal.TargetY = animal.Y + (int)Math.Round(dy / length * distance) + _rng.Next(-2, 3);
    }

    private void UpdateReindeer(Animal reindeer)
    {
        var wolf = NearestAnimal(reindeer.X, reindeer.Y, AnimalKind.Wolf, 5);
        var owner = reindeer.TamedBy is { } id ? World.FindElf(id) : null;
        if (reindeer.TamedBy is not null && owner is null)
        {
            reindeer.TamedBy = null;
        }

        if (wolf is not null)
        {
            RunAwayFrom(reindeer, wolf.X, wolf.Y, 8);
        }
        else if (owner is not null)
        {
            if (Distance(reindeer.X, reindeer.Y, owner.X, owner.Y) > 2)
            {
                reindeer.TargetX = owner.X;
                reindeer.TargetY = owner.Y;
                StepAnimal(reindeer);
                return;
            }

            reindeer.TargetX = reindeer.X;
            reindeer.TargetY = reindeer.Y;
        }
        else if ((reindeer.X == reindeer.TargetX && reindeer.Y == reindeer.TargetY && Chance(0.1)) || Chance(0.01))
        {
            // Wander, preferring forest where there is something to graze.
            for (var attempt = 0; attempt < 4; attempt++)
            {
                reindeer.TargetX = Math.Clamp(reindeer.X + _rng.Next(-6, 7), 0, World.Width - 1);
                reindeer.TargetY = Math.Clamp(reindeer.Y + _rng.Next(-6, 7), 0, World.Height - 1);
                if (World.TileAt(reindeer.TargetX, reindeer.TargetY) == TileType.Forest)
                {
                    break;
                }
            }
        }

        if (wolf is not null || (World.Tick + reindeer.Id.GetHashCode()) % 2 == 0)
        {
            StepAnimal(reindeer);
        }
    }

    private void UpdateWolf(Animal wolf)
    {
        wolf.Hunger += 0.004;
        if (wolf.Hunger >= 1)
        {
            World.Animals.Remove(wolf);
            Log(EventCategory.Danger, EventImportance.Minor, "wolf.starved");
            return;
        }

        if (wolf.ScaredTicks > 0)
        {
            wolf.ScaredTicks--;
            StepAnimal(wolf);
            return;
        }

        if (TryRepelWolf(wolf))
        {
            return;
        }

        if (wolf.Hunger < 0.35)
        {
            if (wolf.X == wolf.TargetX && wolf.Y == wolf.TargetY || Chance(0.02))
            {
                wolf.TargetX = wolf.X + _rng.Next(-8, 9);
                wolf.TargetY = wolf.Y + _rng.Next(-8, 9);
            }

            if ((World.Tick + wolf.Id.GetHashCode()) % 2 == 0)
            {
                StepAnimal(wolf);
            }

            return;
        }

        var prey = NearestAnimal(wolf.X, wolf.Y, AnimalKind.Reindeer, 12);
        Elf? elfPrey = null;
        if (prey is null)
        {
            var bestDistance = 11;
            foreach (var elf in World.Elves)
            {
                var distance = Distance(wolf.X, wolf.Y, elf.X, elf.Y);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    elfPrey = elf;
                }
            }
        }

        if (prey is null && elfPrey is null)
        {
            if (wolf.X == wolf.TargetX && wolf.Y == wolf.TargetY)
            {
                wolf.TargetX = wolf.X + _rng.Next(-12, 13);
                wolf.TargetY = wolf.Y + _rng.Next(-12, 13);
            }

            StepAnimal(wolf);
            return;
        }

        var (px, py) = prey is not null ? (prey.X, prey.Y) : (elfPrey!.X, elfPrey.Y);
        wolf.TargetX = px;
        wolf.TargetY = py;
        StepAnimal(wolf);
        if (Distance(wolf.X, wolf.Y, px, py) > 1)
        {
            return;
        }

        if (prey is not null)
        {
            World.Animals.Remove(prey);
            wolf.Hunger = 0;
            if (prey.TamedBy is { } ownerId && World.FindElf(ownerId) is { } owner)
            {
                Remember(owner, MemoryTypes.LostFriend, Guid.Empty, $"Lost reindeer {prey.Name}", -0.7);
                owner.Happiness = Math.Max(0, owner.Happiness - 0.2);
            }

            Log(EventCategory.Danger, EventImportance.Minor, "wolf.kill");
            return;
        }

        AttackElf(wolf, elfPrey!);
    }

    private void AttackElf(Animal wolf, Elf elf)
    {
        elf.Health -= 0.35;
        elf.Energy = Math.Max(0, elf.Energy - 0.2);
        elf.Happiness = Math.Max(0, elf.Happiness - 0.25);
        Remember(elf, MemoryTypes.WasAttacked, Guid.Empty, "Attacked by a wolf", -0.8);
        LearnPlace(elf, Concept.Danger, wolf.X, wolf.Y, heard: false);
        elf.Utterance = "!!";
        elf.UtteranceTick = World.Tick;
        wolf.Hunger = Math.Max(0, wolf.Hunger - 0.4);
        wolf.ScaredTicks = 12;
        RunAwayFrom(wolf, elf.X, elf.Y, 10);
        Log(EventCategory.Danger, Milestone("first-wolf-attack") ? EventImportance.Major : EventImportance.Normal, "wolf.attack", elf.Name);
        if (elf.Health <= 0)
        {
            Die(elf, "wolf");
        }
    }

    /// <summary>A wolf retreats when several adult elves stand close and at least one of them is brave.</summary>
    private bool TryRepelWolf(Animal wolf)
    {
        var defenders = World.Elves.Where(e => !e.IsChild && Distance(e.X, e.Y, wolf.X, wolf.Y) <= 3).ToList();
        if (defenders.Count < 3 || !defenders.Any(e => e.Action == ElfAction.Defend || e.Personality.Courage > 0.65))
        {
            return false;
        }

        var cx = (int)defenders.Average(e => e.X);
        var cy = (int)defenders.Average(e => e.Y);
        RunAwayFrom(wolf, cx, cy, 15);
        wolf.ScaredTicks = 24;
        foreach (var defender in defenders)
        {
            Remember(defender, "Defended", Guid.Empty, "Drove away a wolf together", 0.5);
            defender.Happiness = Math.Min(1, defender.Happiness + 0.1);
            foreach (var other in defenders.Where(o => o != defender))
            {
                defender.Relationships.Adjust(other.Id, 6);
            }

            if (defender.Action == ElfAction.Defend)
            {
                Idle(defender);
            }
        }

        var first = Milestone("first-wolf-repelled");
        Log(EventCategory.Society, first ? EventImportance.Major : EventImportance.Minor,
            first ? "wolf.repelled.first" : "wolf.repelled", defenders.Count.ToString());
        return true;
    }

    /// <summary>Elves notice wolves and either flee or, if brave and not alone, stand up to them.</summary>
    private bool ReactToWolves(Elf elf)
    {
        if (elf.Action is ElfAction.Flee or ElfAction.Defend)
        {
            return false;
        }

        var wolf = NearestAnimal(elf.X, elf.Y, AnimalKind.Wolf, 5, w => w.ScaredTicks == 0);
        if (wolf is null)
        {
            return false;
        }

        LearnPlace(elf, Concept.Danger, wolf.X, wolf.Y, heard: false);
        if (Chance(0.2))
        {
            Remember(elf, MemoryTypes.Danger, Guid.Empty, "Saw a wolf", -0.4);
        }

        var allies = World.Elves.Count(o => o != elf && !o.IsChild && Distance(elf, o) <= 4);
        if (!elf.IsChild && elf.Personality.Courage > 0.55 && allies >= 2)
        {
            SetAction(elf, ElfAction.Defend, wolf.X, wolf.Y, wolf.Id, 8);
            return true;
        }

        var dx = elf.X - wolf.X;
        var dy = elf.Y - wolf.Y;
        var length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        SetAction(elf, ElfAction.Flee, elf.X + (int)Math.Round(dx / length * 8), elf.Y + (int)Math.Round(dy / length * 8), null, 10);
        return true;
    }

    private double TendScore(Elf elf)
    {
        if (elf.IsToddler || elf.FoodCarried == 0 || elf.Hunger > 0.5 || World.Animals.Any(a => a.TamedBy == elf.Id))
        {
            return 0;
        }

        var reindeer = NearestAnimal(elf.X, elf.Y, AnimalKind.Reindeer, SimConstants.VisionRadius, a => a.TamedBy is null);
        if (reindeer is null)
        {
            return 0;
        }

        var trust = reindeer.Trust.TryGetValue(elf.Id, out var t) ? t : 0;
        return 0.12 + elf.Personality.Generosity * 0.3 + elf.Personality.Curiosity * 0.2 + trust * 0.4;
    }

    private bool BeginTend(Elf elf)
    {
        var reindeer = NearestAnimal(elf.X, elf.Y, AnimalKind.Reindeer, SimConstants.VisionRadius, a => a.TamedBy is null);
        if (reindeer is null)
        {
            return false;
        }

        SetAction(elf, ElfAction.TendAnimal, reindeer.X, reindeer.Y, reindeer.Id, 30);
        return true;
    }

    private void ArriveTend(Elf elf)
    {
        var reindeer = FindAnimal(elf.TargetId);
        if (reindeer is null || reindeer.TamedBy is not null)
        {
            Idle(elf);
            return;
        }

        var food = elf.Count(ResourceType.Berry) > 0 ? ResourceType.Berry : ResourceType.Cookie;
        if (!elf.TakeItem(food))
        {
            Idle(elf);
            return;
        }

        var trust = (reindeer.Trust.TryGetValue(elf.Id, out var t) ? t : 0) + 0.2 + 0.15 * elf.Personality.Sociability;
        reindeer.Trust[elf.Id] = trust;
        elf.Happiness = Math.Min(1, elf.Happiness + 0.05);
        Remember(elf, "Fed animal", Guid.Empty, "Fed a reindeer", 0.3);

        if (trust >= 1)
        {
            reindeer.TamedBy = elf.Id;
            reindeer.Name = NameGenerator.Capitalize(elf.Vocabulary.BestWordFor(Concept.Friend)?.Word ?? NameGenerator.Generate(_rng));
            Remember(elf, "Tamed", Guid.Empty, $"Tamed a reindeer named {reindeer.Name}", 0.8);
            var first = Milestone("first-tame");
            Log(EventCategory.Society, first ? EventImportance.Major : EventImportance.Normal,
                first ? "tame.first" : "tame", elf.Name, reindeer.Name);
        }

        Idle(elf);
    }

    private bool HasReindeerNearby(Elf elf) =>
        World.Animals.Any(a => a.TamedBy == elf.Id && Distance(elf.X, elf.Y, a.X, a.Y) <= 3);

    private void DailyAnimals()
    {
        var reindeer = World.Animals.Where(a => a.Kind == AnimalKind.Reindeer).ToList();
        foreach (var animal in World.Animals.ToList())
        {
            if (World.Day - animal.BornDay > animal.MaxAge)
            {
                World.Animals.Remove(animal);
            }
        }

        if (reindeer.Count >= 2 && reindeer.Count < MaxReindeer)
        {
            foreach (var parent in reindeer)
            {
                if (!Chance(0.015))
                {
                    continue;
                }

                var calf = AddAnimal(AnimalKind.Reindeer, parent.X, parent.Y);
                if (parent.TamedBy is { } owner)
                {
                    calf.Trust[owner] = 0.5;
                }

                Log(EventCategory.World, EventImportance.Minor, "reindeer.born");
            }
        }

        foreach (var elf in World.Elves)
        {
            if (World.Animals.Any(a => a.TamedBy == elf.Id))
            {
                elf.Happiness = Math.Min(1, elf.Happiness + 0.02);
            }
        }
    }
}
