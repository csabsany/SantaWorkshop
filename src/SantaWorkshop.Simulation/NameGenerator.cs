namespace SantaWorkshop.Simulation;

public static class NameGenerator
{
    private static readonly string[] Starts = ["Mi", "Ki", "Zu", "Bo", "La", "Ra", "Ti", "Pe", "Fi", "No", "Ju", "Wi", "Sa", "Po", "Ny", "Ele", "Hol", "Bri", "Tin", "Glo"];
    private static readonly string[] Middles = ["", "", "", "n", "l", "r", "bb", "pp", "zz", "ck", "nk", "m"];
    private static readonly string[] Ends = ["ki", "o", "a", "y", "el", "ix", "et", "le", "bo", "mi", "ra", "zu", "wyn", "ly", "pi", "sy"];

    public static string Generate(Random rng, ICollection<string>? taken = null)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var name = Starts[rng.Next(Starts.Length)] + Middles[rng.Next(Middles.Length)] + Ends[rng.Next(Ends.Length)];
            if (taken is null || !taken.Contains(name))
            {
                return name;
            }
        }

        return Starts[rng.Next(Starts.Length)] + Ends[rng.Next(Ends.Length)] + Ends[rng.Next(Ends.Length)];
    }

    /// <summary>Generates a child's name, sometimes echoing a syllable of a parent's name.</summary>
    public static string ForChild(Random rng, string parentA, string parentB, ICollection<string> taken)
    {
        if (rng.NextDouble() < 0.4)
        {
            var parent = rng.NextDouble() < 0.5 ? parentA : parentB;
            var prefix = parent[..Math.Min(parent.Length, 2 + rng.Next(2))];
            var name = prefix + Ends[rng.Next(Ends.Length)];
            if (!taken.Contains(name))
            {
                return name;
            }
        }

        return Generate(rng, taken);
    }

    public static string Capitalize(string word) =>
        string.IsNullOrEmpty(word) ? word : char.ToUpperInvariant(word[0]) + word[1..];
}
