using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

public sealed partial class SimulationEngine
{
    private const double HungerPerTick = 0.0085;
    private const double EnergyPerTick = 0.0095;

    private void UpdateNeeds(Elf elf)
    {
        elf.Hunger = Math.Min(1, elf.Hunger + HungerPerTick * (elf.IsChild ? 0.75 : 1));

        var resting = elf.Action == ElfAction.Rest && elf.ActionProgress > 0;
        if (!resting)
        {
            elf.Energy = Math.Max(0, elf.Energy - EnergyPerTick * (elf.IsToddler ? 0.6 : 1));
        }

        if (elf.Hunger >= 1)
        {
            elf.Health -= 0.012;
        }
        else if (elf.Energy <= 0)
        {
            elf.Health -= 0.006;
        }
        else
        {
            elf.Health = Math.Min(1, elf.Health + 0.004);
        }

        if (elf.Health <= 0)
        {
            Die(elf, elf.Hunger >= 1 ? "starvation" : "exhaustion");
            return;
        }

        if (elf.Hunger > 0.45 && elf.FoodCarried > 0)
        {
            Eat(elf);
        }

        if (elf.Energy < 0.4 && elf.TakeItem(ResourceType.Magic))
        {
            elf.Energy = Math.Min(1, elf.Energy + 0.55);
            elf.Happiness = Math.Min(1, elf.Happiness + 0.05);
        }

        if (elf.Hunger > 0.9 && elf.Memory.Entries.LastOrDefault()?.EventType != MemoryTypes.Starving && Chance(0.05))
        {
            Remember(elf, MemoryTypes.Starving, Guid.Empty, "Was starving", -0.6);
        }

        var lonely = World.Tick - elf.LastSocialTick > 72 ? 0.12 * elf.Personality.Sociability : 0;
        var target = 0.5
                     + 0.45 * elf.Memory.Mood()
                     - 0.6 * Math.Max(0, elf.Hunger - 0.55)
                     - 0.5 * Math.Max(0, 0.3 - elf.Energy)
                     - lonely;
        elf.Happiness += (Math.Clamp(target, 0, 1) - elf.Happiness) * 0.03;
        elf.Happiness = Math.Clamp(elf.Happiness, 0, 1);
    }

    private void Eat(Elf elf)
    {
        var preferCookie = elf.Hunger > 0.7;
        var first = preferCookie ? ResourceType.Cookie : ResourceType.Berry;
        var second = preferCookie ? ResourceType.Berry : ResourceType.Cookie;
        var type = elf.Count(first) > 0 ? first : second;
        if (!elf.TakeItem(type))
        {
            return;
        }

        elf.Hunger = Math.Max(0, elf.Hunger - (type == ResourceType.Cookie ? 0.6 : 0.35));
        if (type == ResourceType.Cookie)
        {
            elf.Happiness = Math.Min(1, elf.Happiness + 0.03);
        }
        else
        {
            MaybeSprout(elf.X, elf.Y, 0.02);
        }
    }

    private void ProcessMemories(Elf elf)
    {
        // Spread the daily bookkeeping across ticks so that not every elf reflects at once.
        if ((World.Tick + (elf.Id.GetHashCode() & 0xFFFF)) % SimConstants.TicksPerDay != 0)
        {
            return;
        }

        elf.Relationships.Decay(0.012);
        foreach (var id in elf.Relationships.Opinions.Keys.ToList())
        {
            if (World.FindElf(id) is null)
            {
                elf.Relationships.Forget(id);
            }
        }

        // Unused words slowly fade from memory.
        foreach (var word in elf.Vocabulary.Words)
        {
            word.Confidence *= 0.992;
        }

        elf.Vocabulary.Prune();

        elf.KnownPlaces.RemoveAll(p => World.Day - p.Day > (p.Heard ? 10 : 25));

        foreach (var hour in elf.GatheringHabit.Keys.ToList())
        {
            var value = elf.GatheringHabit[hour] * 0.95;
            if (value < 0.02)
            {
                elf.GatheringHabit.Remove(hour);
            }
            else
            {
                elf.GatheringHabit[hour] = value;
            }
        }

        foreach (var activity in elf.Skills.Keys.ToList())
        {
            elf.Skills[activity] *= 0.994;
        }

        // Painful memories of danger make elves a little more careful.
        var dangers = elf.Memory.Count(MemoryTypes.Danger) + elf.Memory.Count(MemoryTypes.WasAttacked);
        if (dangers > 2)
        {
            elf.Personality.Courage = Math.Max(0, elf.Personality.Courage - 0.005);
        }
    }

    private void AddSkill(Elf elf, Activity activity, double amount) =>
        elf.Skills[activity] = Math.Min(1, elf.Skill(activity) + amount);
}
