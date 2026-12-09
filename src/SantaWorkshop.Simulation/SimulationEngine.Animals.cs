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

    public void SpawnLokatepe(int x, int y) => SpawnGroup(AnimalKind.Lokatepe, x, y, 4, "player.lokatepe");

    public void SpawnVezero(int x, int y) => SpawnGroup(AnimalKind.Vezero, x, y, 3, "player.vezero");

    private void SpawnGroup(AnimalKind kind, int x, int y, int count, string key)
    {
        var first = AddAnimal(kind, x, y);
        for (var i = 1; i < count; i++)
        {
            AddAnimal(kind, first.X + _rng.Next(-2, 3), first.Y + _rng.Next(-2, 3));
        }

        Log(EventCategory.Player, EventImportance.Minor, key, first.X.ToString(), first.Y.ToString());
    }

    private Animal AddAnimal(AnimalKind kind, int x, int y)
    {
        x = Math.Clamp(x, 0, World.Width - 1);
        y = Math.Clamp(y, 0, World.Height - 1);
        if (!AnimalWalkable(x, y))
        {
            TryNearestWalkable(ref x, ref y);
        }

        var animal = new Animal
        {
            Id = NewId(),
            Kind = kind,
            X = x,
            Y = y,
            TargetX = x,
            TargetY = y,
            BornDay = World.Day,
            MaxAge = kind switch
            {
                AnimalKind.Reindeer => 300 + _rng.Next(150),
                AnimalKind.Lokatepe => 120 + _rng.Next(60),
                AnimalKind.Vezero => 500 + _rng.Next(200),
                _ => 400
            }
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

    private readonly List<Animal> _wolves = [];

    private Animal? NearestAnimal(int x, int y, AnimalKind kind, int range, Func<Animal, bool>? predicate = null)
    {
        // Wolves are rare and asked about constantly, so they come from a per-tick cache.
        var candidates = kind == AnimalKind.Wolf ? _wolves : World.Animals;
        Animal? best = null;
        var bestDistance = range + 1;
        foreach (var animal in candidates)
        {
            if (animal.Kind != kind)
            {
                continue;
            }

            var distance = Distance(x, y, animal.X, animal.Y);
            if (distance < bestDistance && (predicate is null || predicate(animal)))
            {
                bestDistance = distance;
                best = animal;
            }
        }

        return best;
    }

    private void RefreshWolves()
    {
        _wolves.Clear();
        foreach (var animal in World.Animals)
        {
            if (animal.Kind == AnimalKind.Wolf)
            {
                _wolves.Add(animal);
            }
        }
    }

    private void UpdateAnimals()
    {
        RefreshWolves();
        foreach (var animal in World.Animals.ToArray())
        {
            switch (animal.Kind)
            {
                case AnimalKind.Reindeer:
                    UpdateReindeer(animal);
                    break;
                case AnimalKind.Wolf:
                    UpdateWolf(animal);
                    break;
                case AnimalKind.Lokatepe:
                    UpdateLokatepe(animal);
                    break;
                default:
                    UpdateVezero(animal);
                    break;
            }
        }
    }

    private bool Moves(Animal animal, int every) => (World.Tick + (animal.Id.GetHashCode() & 0xFF)) % every == 0;

    private void Wander(Animal animal, int range, TileType preferred)
    {
        if ((animal.X != animal.TargetX || animal.Y != animal.TargetY) && !Chance(0.01))
        {
            return;
        }

        if (!Chance(0.15))
        {
            return;
        }

        for (var attempt = 0; attempt < 4; attempt++)
        {
            animal.TargetX = Math.Clamp(animal.X + _rng.Next(-range, range + 1), 0, World.Width - 1);
            animal.TargetY = Math.Clamp(animal.Y + _rng.Next(-range, range + 1), 0, World.Height - 1);
            if (World.TileAt(animal.TargetX, animal.TargetY) == preferred)
            {
                break;
            }
        }
    }

    /// <summary>The nearest elf that is actively hunting within range, if any.</summary>
    private Elf? NearestHunter(Animal animal, int range)
    {
        foreach (var elf in World.Elves)
        {
            if (elf.Action == ElfAction.Hunt && Distance(elf.X, elf.Y, animal.X, animal.Y) <= range)
            {
                return elf;
            }
        }

        return null;
    }

    /// <summary>Lokatepe: small, quick forest creatures that bolt from anything that comes close.</summary>
    private void UpdateLokatepe(Animal lokatepe)
    {
        var wolf = NearestAnimal(lokatepe.X, lokatepe.Y, AnimalKind.Wolf, 4);
        Elf? nearElf = null;
        foreach (var elf in World.Elves)
        {
            if (Distance(elf.X, elf.Y, lokatepe.X, lokatepe.Y) <= 2)
            {
                nearElf = elf;
                break;
            }
        }

        if (wolf is not null)
        {
            RunAwayFrom(lokatepe, wolf.X, wolf.Y, 6);
            StepAnimal(lokatepe);
            return;
        }

        if (nearElf is not null)
        {
            RunAwayFrom(lokatepe, nearElf.X, nearElf.Y, 5);
            // Bolting is tiring: a chased lokatepe sometimes freezes, which is when hunters catch it.
            if (!Chance(0.3))
            {
                StepAnimal(lokatepe);
            }

            return;
        }

        Wander(lokatepe, 5, TileType.Forest);
        if (Moves(lokatepe, 2))
        {
            StepAnimal(lokatepe);
        }
    }

    /// <summary>Vezeró: big shaggy herd beasts. They do not flee, they keep together and fight back.</summary>
    private void UpdateVezero(Animal vezero)
    {
        if (!Moves(vezero, 3))
        {
            return;
        }

        var herd = World.Animals.Where(a => a.Kind == AnimalKind.Vezero && a != vezero
                                            && Distance(a.X, a.Y, vezero.X, vezero.Y) <= 12).ToList();
        if (herd.Count > 0)
        {
            var hx = (int)herd.Average(a => a.X);
            var hy = (int)herd.Average(a => a.Y);
            if (Distance(vezero.X, vezero.Y, hx, hy) > 4)
            {
                vezero.TargetX = hx;
                vezero.TargetY = hy;
                StepAnimal(vezero);
                return;
            }
        }

        Wander(vezero, 6, TileType.Snow);
        StepAnimal(vezero);
    }

    private void UpdateReindeer(Animal reindeer)
    {
        var wolf = NearestAnimal(reindeer.X, reindeer.Y, AnimalKind.Wolf, 5);
        var owner = reindeer.TamedBy is { } id ? World.FindElf(id) : null;
        if (reindeer.TamedBy is not null && owner is null)
        {
            reindeer.TamedBy = null;
        }

        var hunter = owner is null ? NearestHunter(reindeer, 4) : null;
        if (wolf is not null)
        {
            RunAwayFrom(reindeer, wolf.X, wolf.Y, 8);
        }
        else if (hunter is not null)
        {
            RunAwayFrom(reindeer, hunter.X, hunter.Y, 6);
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
        else
        {
            Wander(reindeer, 6, TileType.Forest);
        }

        if (wolf is not null || hunter is not null || Moves(reindeer, 2))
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

        var prey = NearestAnimal(wolf.X, wolf.Y, AnimalKind.Reindeer, 12)
                   ?? NearestAnimal(wolf.X, wolf.Y, AnimalKind.Lokatepe, 10);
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
            if (prey.Kind == AnimalKind.Reindeer)
            {
                // The wolf leaves part of the carcass: scavenging elves may discover meat this way.
                AddPile(prey.X, prey.Y, ResourceType.Meat, 2, fromSky: false);
            }

            if (prey.TamedBy is { } ownerId && World.FindElf(ownerId) is { } owner)
            {
                Remember(owner, MemoryTypes.LostFriend, Guid.Empty, $"Lost reindeer {prey.Name}", -0.7);
                owner.Happiness = Math.Max(0, owner.Happiness - 0.2);
            }

            if (prey.Kind == AnimalKind.Reindeer)
            {
                Log(EventCategory.Danger, EventImportance.Minor, "wolf.kill");
            }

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

        var food = new[] { ResourceType.Berry, ResourceType.Nut, ResourceType.Mushroom }.FirstOrDefault(t => elf.Count(t) > 0, ResourceType.Cookie);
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

        if (reindeer.Count >= 2 && reindeer.Count < MaxReindeer * AreaScale)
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

        BreedWild(AnimalKind.Lokatepe, 0.05, (int)(70 * AreaScale));
        BreedWild(AnimalKind.Vezero, 0.012, (int)(25 * AreaScale));
        Migrate(AnimalKind.Lokatepe, 6, 4);
        Migrate(AnimalKind.Vezero, 3, 3);
        Migrate(AnimalKind.Reindeer, 2, 3);

        foreach (var elf in World.Elves)
        {
            if (World.Animals.Any(a => a.TamedBy == elf.Id))
            {
                elf.Happiness = Math.Min(1, elf.Happiness + 0.02);
            }
        }
    }

    private void BreedWild(AnimalKind kind, double chance, int cap)
    {
        var population = World.Animals.Where(a => a.Kind == kind).ToList();
        if (population.Count < 2)
        {
            return;
        }

        var count = population.Count;
        foreach (var parent in population)
        {
            if (count < cap && Chance(chance))
            {
                AddAnimal(kind, parent.X, parent.Y);
                count++;
            }
        }
    }

    /// <summary>Wild animals drift in from the edge of the world when the local population has been hunted out.</summary>
    private void Migrate(AnimalKind kind, int minimum, int groupSize)
    {
        if (World.Animals.Count(a => a.Kind == kind && a.TamedBy is null) >= minimum || !Chance(0.04))
        {
            return;
        }

        for (var attempt = 0; attempt < 20; attempt++)
        {
            var horizontal = Chance(0.5);
            var x = horizontal ? _rng.Next(World.Width) : (Chance(0.5) ? 0 : World.Width - 1);
            var y = horizontal ? (Chance(0.5) ? 0 : World.Height - 1) : _rng.Next(World.Height);
            if (!AnimalWalkable(x, y))
            {
                continue;
            }

            for (var i = 0; i < groupSize; i++)
            {
                var ax = Math.Clamp(x + _rng.Next(-2, 3), 0, World.Width - 1);
                var ay = Math.Clamp(y + _rng.Next(-2, 3), 0, World.Height - 1);
                if (AnimalWalkable(ax, ay))
                {
                    AddAnimal(kind, ax, ay);
                }
            }

            Log(EventCategory.World, EventImportance.Minor, "migration", $"§a.{kind}");
            return;
        }
    }
}
