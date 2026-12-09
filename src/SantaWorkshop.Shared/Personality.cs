namespace SantaWorkshop.Shared;

/// <summary>Personality traits, each in the range 0.0 - 1.0.</summary>
public class Personality
{
    public double Curiosity { get; set; }

    public double Generosity { get; set; }

    public double Courage { get; set; }

    public double Sociability { get; set; }

    public double Intelligence { get; set; }

    public static Personality Random(Random rng) => new()
    {
        Curiosity = rng.NextDouble(),
        Generosity = rng.NextDouble(),
        Courage = rng.NextDouble(),
        Sociability = rng.NextDouble(),
        Intelligence = rng.NextDouble()
    };

    /// <summary>Blends two parents' traits and applies a small random mutation to each trait.</summary>
    public static Personality Inherit(Personality a, Personality b, Random rng, double mutation = 0.08)
    {
        double Mix(double x, double y)
        {
            var weight = rng.NextDouble();
            var value = x * weight + y * (1 - weight) + (rng.NextDouble() * 2 - 1) * mutation;
            return Math.Clamp(value, 0.0, 1.0);
        }

        return new Personality
        {
            Curiosity = Mix(a.Curiosity, b.Curiosity),
            Generosity = Mix(a.Generosity, b.Generosity),
            Courage = Mix(a.Courage, b.Courage),
            Sociability = Mix(a.Sociability, b.Sociability),
            Intelligence = Mix(a.Intelligence, b.Intelligence)
        };
    }

    public double Similarity(Personality other) =>
        1.0 - (Math.Abs(Curiosity - other.Curiosity)
               + Math.Abs(Generosity - other.Generosity)
               + Math.Abs(Courage - other.Courage)
               + Math.Abs(Sociability - other.Sociability)
               + Math.Abs(Intelligence - other.Intelligence)) / 5.0;
}
