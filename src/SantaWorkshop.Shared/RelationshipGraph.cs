namespace SantaWorkshop.Shared;

/// <summary>Opinions of other elves, ranging from -100 (hatred) to +100 (deep friendship).</summary>
public class RelationshipGraph
{
    public const double FriendThreshold = 40;
    public const double DislikeThreshold = -20;

    public Dictionary<Guid, double> Opinions { get; set; } = [];

    public double Get(Guid other) => Opinions.TryGetValue(other, out var value) ? value : 0;

    public double Adjust(Guid other, double delta)
    {
        var value = Math.Clamp(Get(other) + delta, -100, 100);
        Opinions[other] = value;
        return value;
    }

    /// <summary>Opinions slowly fade toward neutral when not refreshed.</summary>
    public void Decay(double rate)
    {
        foreach (var key in Opinions.Keys.ToList())
        {
            var value = Opinions[key] * (1 - rate);
            if (Math.Abs(value) < 0.5)
            {
                Opinions.Remove(key);
            }
            else
            {
                Opinions[key] = value;
            }
        }
    }

    public void Forget(Guid other) => Opinions.Remove(other);

    public Guid? BestFriend()
    {
        Guid? best = null;
        var bestValue = FriendThreshold;
        foreach (var (id, value) in Opinions)
        {
            if (value > bestValue)
            {
                bestValue = value;
                best = id;
            }
        }

        return best;
    }

    public static string Describe(double value) => value switch
    {
        >= 75 => "beloved",
        >= FriendThreshold => "friend",
        >= 10 => "acquaintance",
        > DislikeThreshold => "neutral",
        > -60 => "dislikes",
        _ => "enemy"
    };
}
