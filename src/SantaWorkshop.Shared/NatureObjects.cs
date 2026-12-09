namespace SantaWorkshop.Shared;

/// <summary>A berry bush growing on a plot, either sprouted by accident or planted by a farmer.</summary>
public class Field
{
    public Guid Id { get; set; }

    public int X { get; set; }

    public int Y { get; set; }

    /// <summary>0 = just sprouted, 1 = ripe.</summary>
    public double Growth { get; set; }

    public bool Wild { get; set; }

    public Guid? FarmerId { get; set; }

    public int PlantedDay { get; set; }

    public int LastTendedDay { get; set; }

    public bool Ripe => Growth >= 1;
}

public class Animal
{
    public Guid Id { get; set; }

    public AnimalKind Kind { get; set; }

    public string? Name { get; set; }

    public int X { get; set; }

    public int Y { get; set; }

    public int TargetX { get; set; }

    public int TargetY { get; set; }

    public double Hunger { get; set; }

    public int BornDay { get; set; }

    public int MaxAge { get; set; }

    /// <summary>Ticks during which a scared wolf keeps running instead of hunting.</summary>
    public int ScaredTicks { get; set; }

    public Guid? TamedBy { get; set; }

    /// <summary>How much this animal trusts each elf that has fed it.</summary>
    public Dictionary<Guid, double> Trust { get; set; } = [];
}
