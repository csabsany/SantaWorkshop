namespace SantaWorkshop.Shared;

/// <summary>
/// Player-adjustable rules of the world. Saved with the world; map size and starting elves apply to new worlds only.
/// </summary>
public class SimulationSettings
{
    public PopulationLevel Preset { get; set; } = PopulationLevel.Normal;

    /// <summary>Days a parent waits before having another child.</summary>
    public int ReproductionCooldownDays { get; set; } = 20;

    /// <summary>How much two elves must like each other (0-100) before they have children.</summary>
    public int PairingThreshold { get; set; } = 35;

    public double TwinChance { get; set; } = 0.08;

    /// <summary>Multiplier on the chance that a ready couple has a child.</summary>
    public double Fertility { get; set; } = 1.0;

    /// <summary>Multiplier on how much wild food (berries, mushrooms, nuts) grows.</summary>
    public double WildFood { get; set; } = 1.0;

    /// <summary>Multiplier on the harvest of planted fields.</summary>
    public double FarmYield { get; set; } = 1.0;

    /// <summary>Days a planted bush needs to ripen (before the farmer's skill speeds it up).</summary>
    public int FarmGrowthDays { get; set; } = 5;

    public int AdultAgeDays { get; set; } = 28;

    public int MinLifespan { get; set; } = 420;

    public int LifespanRange { get; set; } = 280;

    public int MaxPopulation { get; set; } = 300;

    public int MapSize { get; set; } = 150;

    public int InitialElves { get; set; } = 20;

    public SimulationSettings Clone() => (SimulationSettings)MemberwiseClone();

    /// <summary>Applies one of the ready-made levels; map size and starting elves are kept.</summary>
    public void ApplyPreset(PopulationLevel level)
    {
        Preset = level;
        (ReproductionCooldownDays, PairingThreshold, TwinChance, Fertility, WildFood, FarmYield, FarmGrowthDays,
            AdultAgeDays, MinLifespan, LifespanRange, MaxPopulation) = level switch
        {
            PopulationLevel.Low => (30, 45, 0.02, 0.6, 0.7, 0.8, 6, 36, 320, 260, 150),
            PopulationLevel.High => (14, 25, 0.15, 1.7, 1.5, 1.5, 4, 24, 500, 300, 450),
            _ => (20, 35, 0.08, 1.0, 1.0, 1.0, 5, 28, 420, 280, 300)
        };
    }

    public void Normalize()
    {
        ReproductionCooldownDays = Math.Clamp(ReproductionCooldownDays, 5, 90);
        PairingThreshold = Math.Clamp(PairingThreshold, 0, 95);
        TwinChance = Math.Clamp(TwinChance, 0, 0.5);
        Fertility = Math.Clamp(Fertility, 0.1, 5);
        WildFood = Math.Clamp(WildFood, 0.1, 5);
        FarmYield = Math.Clamp(FarmYield, 0.1, 5);
        FarmGrowthDays = Math.Clamp(FarmGrowthDays, 2, 15);
        AdultAgeDays = Math.Clamp(AdultAgeDays, 10, 80);
        MinLifespan = Math.Clamp(MinLifespan, 100, 2000);
        LifespanRange = Math.Clamp(LifespanRange, 0, 1000);
        MaxPopulation = Math.Clamp(MaxPopulation, 20, 800);
        MapSize = Math.Clamp(MapSize, 60, 220);
        InitialElves = Math.Clamp(InitialElves, 2, 80);
    }
}
