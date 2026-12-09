using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

/// <summary>
/// Movement around water and rock. Elves walk straight when they can and fall back to A* otherwise;
/// animals only sidestep, so rivers and walls really separate them.
/// </summary>
public sealed partial class SimulationEngine
{
    private const int PathNodeLimit = 5000;
    private static readonly (int Dx, int Dy)[] Directions =
        [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];

    private int[] _component = [];
    private int[] _gScore = [];
    private int[] _cameFrom = [];
    private int[] _stamp = [];
    private int _stampValue;
    private readonly PriorityQueue<int, int> _open = new();

    internal bool Walkable(int x, int y) =>
        World.InBounds(x, y) && World.TileAt(x, y) is not (TileType.Water or TileType.Rock);

    internal bool AnimalWalkable(int x, int y) => Walkable(x, y) && World.TileAt(x, y) != TileType.Wall;

    /// <summary>Labels connected walkable areas so unreachable targets can be rejected instantly.</summary>
    private void RebuildComponents()
    {
        var size = World.Width * World.Height;
        _component = new int[size];
        _gScore = new int[size];
        _cameFrom = new int[size];
        _stamp = new int[size];
        var label = 0;
        var queue = new Queue<int>();
        for (var start = 0; start < size; start++)
        {
            if (_component[start] != 0 || !Walkable(start % World.Width, start / World.Width))
            {
                continue;
            }

            label++;
            _component[start] = label;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var index = queue.Dequeue();
                var x = index % World.Width;
                var y = index / World.Width;
                for (var d = 0; d < 4; d++)
                {
                    var nx = x + Directions[d].Dx;
                    var ny = y + Directions[d].Dy;
                    if (!Walkable(nx, ny))
                    {
                        continue;
                    }

                    var next = ny * World.Width + nx;
                    if (_component[next] == 0)
                    {
                        _component[next] = label;
                        queue.Enqueue(next);
                    }
                }
            }
        }
    }

    private bool Reachable(int fromX, int fromY, int toX, int toY) =>
        Walkable(toX, toY) && _component[fromY * World.Width + fromX] == _component[toY * World.Width + toX];

    private bool CanStep(int x, int y, int dx, int dy, Func<int, int, bool> walkable)
    {
        if (!walkable(x + dx, y + dy))
        {
            return false;
        }

        // No cutting diagonally between two blocked tiles.
        return dx == 0 || dy == 0 || walkable(x + dx, y) || walkable(x, y + dy);
    }

    /// <summary>True when walking straight toward the target never hits an obstacle.</summary>
    private bool StraightPathClear(int x, int y, int tx, int ty)
    {
        for (var i = 0; i < 80 && (x != tx || y != ty); i++)
        {
            var dx = Math.Sign(tx - x);
            var dy = Math.Sign(ty - y);
            if (!CanStep(x, y, dx, dy, Walkable))
            {
                return false;
            }

            x += dx;
            y += dy;
        }

        return true;
    }

    private List<int>? FindPath(int sx, int sy, int tx, int ty)
    {
        var width = World.Width;
        var start = sy * width + sx;
        var goal = ty * width + tx;
        if (!Reachable(sx, sy, tx, ty))
        {
            return null;
        }

        _stampValue++;
        _open.Clear();
        _stamp[start] = _stampValue;
        _gScore[start] = 0;
        _cameFrom[start] = -1;
        _open.Enqueue(start, 0);
        var expanded = 0;
        while (_open.Count > 0 && expanded++ < PathNodeLimit)
        {
            var current = _open.Dequeue();
            if (current == goal)
            {
                var path = new List<int>();
                for (var node = goal; node != start; node = _cameFrom[node])
                {
                    path.Add(node);
                }

                path.Reverse();
                return path;
            }

            var cx = current % width;
            var cy = current / width;
            foreach (var (dx, dy) in Directions)
            {
                if (!CanStep(cx, cy, dx, dy, Walkable))
                {
                    continue;
                }

                var next = (cy + dy) * width + cx + dx;
                var cost = _gScore[current] + (dx != 0 && dy != 0 ? 14 : 10);
                if (_stamp[next] == _stampValue && _gScore[next] <= cost)
                {
                    continue;
                }

                _stamp[next] = _stampValue;
                _gScore[next] = cost;
                _cameFrom[next] = current;
                var heuristic = 10 * Math.Max(Math.Abs(tx - cx - dx), Math.Abs(ty - cy - dy));
                _open.Enqueue(next, cost + heuristic);
            }
        }

        return null;
    }

    /// <summary>Moves the elf one tile toward its target. Returns false if the target cannot be reached.</summary>
    private bool StepTowardTarget(Elf elf)
    {
        var tx = elf.TargetX;
        var ty = elf.TargetY;
        if (!Walkable(tx, ty) && !TryNearestWalkable(ref tx, ref ty))
        {
            return false;
        }

        elf.TargetX = tx;
        elf.TargetY = ty;
        if (StraightPathClear(elf.X, elf.Y, tx, ty))
        {
            elf.Path = null;
            GreedyStep(elf, tx, ty);
            return true;
        }

        var key = ty * World.Width + tx;
        var stale = elf.Path is null || elf.Path.Count == 0
                    || Distance(elf.PathTarget % World.Width, elf.PathTarget / World.Width, tx, ty) > 2;
        if (stale)
        {
            elf.Path = FindPath(elf.X, elf.Y, tx, ty);
            elf.PathTarget = key;
            if (elf.Path is null)
            {
                return false;
            }
        }

        var next = elf.Path![0];
        var nx = next % World.Width;
        var ny = next / World.Width;
        if (Distance(elf.X, elf.Y, nx, ny) > 1 || !Walkable(nx, ny))
        {
            elf.Path = null;
            return true;
        }

        elf.Path.RemoveAt(0);
        elf.X = nx;
        elf.Y = ny;
        return true;
    }

    private bool TryNearestWalkable(ref int x, ref int y)
    {
        for (var radius = 1; radius <= 3; radius++)
        {
            for (var dy = -radius; dy <= radius; dy++)
            {
                for (var dx = -radius; dx <= radius; dx++)
                {
                    if (Walkable(x + dx, y + dy))
                    {
                        x += dx;
                        y += dy;
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private void GreedyStep(Elf elf, int tx, int ty)
    {
        var dx = Math.Sign(tx - elf.X);
        var dy = Math.Sign(ty - elf.Y);

        var cautious = elf.Personality.Courage < 0.6 && elf.KnownPlaces.Any(p => p.Concept == Concept.Danger);
        if (cautious && World.TileAt(elf.X + dx, elf.Y + dy) == TileType.Ice)
        {
            if (dx != 0 && dy != 0 && World.TileAt(elf.X + dx, elf.Y) is not (TileType.Ice or TileType.Water or TileType.Rock))
            {
                dy = 0;
            }
            else if (dx != 0 && dy != 0 && World.TileAt(elf.X, elf.Y + dy) is not (TileType.Ice or TileType.Water or TileType.Rock))
            {
                dx = 0;
            }
        }

        if (CanStep(elf.X, elf.Y, dx, dy, Walkable))
        {
            elf.X += dx;
            elf.Y += dy;
        }
    }

    /// <summary>Animals step greedily and sidestep obstacles; if fully blocked they give up on the target.</summary>
    private void StepAnimal(Animal animal)
    {
        animal.TargetX = Math.Clamp(animal.TargetX, 0, World.Width - 1);
        animal.TargetY = Math.Clamp(animal.TargetY, 0, World.Height - 1);
        var dx = Math.Sign(animal.TargetX - animal.X);
        var dy = Math.Sign(animal.TargetY - animal.Y);
        if (dx == 0 && dy == 0)
        {
            return;
        }

        foreach (var (sx, sy) in new[] { (dx, dy), (dx, 0), (0, dy), (dy, dx), (-dy, -dx) })
        {
            if ((sx != 0 || sy != 0) && CanStep(animal.X, animal.Y, sx, sy, AnimalWalkable))
            {
                animal.X += sx;
                animal.Y += sy;
                return;
            }
        }

        animal.TargetX = animal.X;
        animal.TargetY = animal.Y;
    }

    private void RunAwayFrom(Animal animal, int fromX, int fromY, int distance)
    {
        var dx = animal.X - fromX;
        var dy = animal.Y - fromY;
        var length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        animal.TargetX = animal.X + (int)Math.Round(dx / length * distance) + _rng.Next(-2, 3);
        animal.TargetY = animal.Y + (int)Math.Round(dy / length * distance) + _rng.Next(-2, 3);
    }

    private (int X, int Y)? RandomReachable(int x, int y, int minDistance, int maxDistance, Func<int, int, bool>? accept = null)
    {
        for (var attempt = 0; attempt < 12; attempt++)
        {
            var angle = _rng.NextDouble() * Math.PI * 2;
            var distance = minDistance + _rng.NextDouble() * (maxDistance - minDistance);
            var tx = Math.Clamp(x + (int)Math.Round(Math.Cos(angle) * distance), 0, World.Width - 1);
            var ty = Math.Clamp(y + (int)Math.Round(Math.Sin(angle) * distance), 0, World.Height - 1);
            if (Reachable(x, y, tx, ty) && (accept is null || accept(tx, ty)))
            {
                return (tx, ty);
            }
        }

        return null;
    }
}
