using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

public static class WorldGenerator
{
    public static WorldState Generate(int seed, SimulationSettings? settings = null)
    {
        settings = settings?.Clone() ?? new SimulationSettings();
        settings.Normalize();
        SimConstants.AdultAgeDays = settings.AdultAgeDays;
        var elfCount = settings.InitialElves;
        var rng = new Random(seed);
        var world = new WorldState
        {
            Seed = seed,
            Width = settings.MapSize,
            Height = settings.MapSize,
            Tiles = new TileType[settings.MapSize * settings.MapSize],
            Settings = settings
        };

        var forestNoise = new ValueNoise(rng.Next());
        var iceNoise = new ValueNoise(rng.Next());
        var rockNoise = new ValueNoise(rng.Next());
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                var forest = forestNoise.Fractal(x / 18.0, y / 18.0);
                var ice = iceNoise.Fractal(x / 14.0, y / 14.0);
                var rock = rockNoise.Fractal(x / 11.0, y / 11.0);
                var tile = TileType.Snow;
                if (ice > 0.76)
                {
                    tile = TileType.Water;
                }
                else if (ice > 0.68)
                {
                    tile = TileType.Ice;
                }
                else if (rock > 0.74)
                {
                    tile = TileType.Rock;
                }
                else if (forest > 0.57)
                {
                    tile = TileType.Forest;
                }

                world.SetTile(x, y, tile);
            }
        }

        for (var river = 0; river < 3; river++)
        {
            CarveRiver(world, rng);
        }

        // An ancient Christmas tree in a clearing near the centre is where the first elves awaken.
        var cx = world.Width / 2 + rng.Next(-8, 9);
        var cy = world.Height / 2 + rng.Next(-8, 9);
        for (var y = cy - 4; y <= cy + 4; y++)
        {
            for (var x = cx - 4; x <= cx + 4; x++)
            {
                if (world.InBounds(x, y))
                {
                    world.SetTile(x, y, TileType.Snow);
                }
            }
        }

        world.SetTile(cx, cy, TileType.ChristmasTree);
        world.Buildings.Add(new Building
        {
            Id = Guid.NewGuid(),
            Type = BuildingType.ChristmasTree,
            Name = "The First Tree",
            X = cx,
            Y = cy,
            Completed = true
        });

        EnsureForestNear(world, rng, cx, cy);
        ConnectRegions(world, cx, cy + 1);

        var names = new HashSet<string>();
        for (var i = 0; i < elfCount; i++)
        {
            var name = NameGenerator.Generate(rng, names);
            names.Add(name);
            world.Elves.Add(new Elf
            {
                Id = Guid.NewGuid(),
                Name = name,
                Age = SimConstants.AdultAgeDays + rng.Next(0, 60),
                MaxAge = settings.MinLifespan + rng.Next(0, settings.LifespanRange + 1),
                Hunger = rng.NextDouble() * 0.3,
                Energy = 0.7 + rng.NextDouble() * 0.3,
                Happiness = 0.5,
                Personality = Personality.Random(rng),
                Hue = rng.NextDouble() * 360,
                X = Math.Clamp(cx + rng.Next(-3, 4), 0, world.Width - 1),
                Y = Math.Clamp(cy + rng.Next(-3, 4), 0, world.Height - 1),
                BornDay = -SimConstants.AdultAgeDays
            });
        }

        // A few berries to survive the first days.
        for (var i = 0; i < 25; i++)
        {
            var (x, y) = RandomTileOfType(world, rng, TileType.Forest, cx, cy, 25);
            world.Piles.Add(new ResourcePile { Id = Guid.NewGuid(), X = x, Y = y, Type = ResourceType.Berry, Amount = 2 });
        }

        PopulateAnimals(world, rng, cx, cy);
        return world;
    }

    public static bool Walkable(WorldState world, int x, int y) =>
        world.InBounds(x, y) && world.TileAt(x, y) is not (TileType.Water or TileType.Rock);

    /// <summary>A meandering two-tile-wide river from one edge to the opposite one, with frozen fords.</summary>
    private static void CarveRiver(WorldState world, Random rng)
    {
        var horizontal = rng.NextDouble() < 0.5;
        double x = horizontal ? 0 : rng.Next(15, world.Width - 15);
        double y = horizontal ? rng.Next(15, world.Height - 15) : 0;
        var angle = horizontal ? 0 : Math.PI / 2;
        var baseAngle = angle;
        var step = 0;
        var nextFord = rng.Next(8, 16);
        while (world.InBounds((int)x, (int)y))
        {
            var ford = step >= nextFord && step < nextFord + 2;
            if (step >= nextFord + 2)
            {
                nextFord = step + rng.Next(10, 18);
            }

            for (var w = 0; w < 2; w++)
            {
                var px = (int)x + (horizontal ? 0 : w);
                var py = (int)y + (horizontal ? w : 0);
                if (world.InBounds(px, py))
                {
                    world.SetTile(px, py, ford ? TileType.Ice : TileType.Water);
                }
            }

            angle += (rng.NextDouble() - 0.5) * 0.5;
            angle = baseAngle + Math.Clamp(angle - baseAngle, -0.9, 0.9);
            x += Math.Cos(angle);
            y += Math.Sin(angle);
            step++;
        }
    }

    /// <summary>Turns the narrowest stretch of water into ice until every sizeable land area can be reached.</summary>
    private static void ConnectRegions(WorldState world, int startX, int startY)
    {
        for (var iteration = 0; iteration < 20; iteration++)
        {
            var reached = new bool[world.Width * world.Height];
            var queue = new Queue<int>();
            queue.Enqueue(startY * world.Width + startX);
            reached[startY * world.Width + startX] = true;
            while (queue.Count > 0)
            {
                var index = queue.Dequeue();
                foreach (var next in Neighbours(world, index))
                {
                    if (!reached[next] && Walkable(world, next % world.Width, next / world.Width))
                    {
                        reached[next] = true;
                        queue.Enqueue(next);
                    }
                }
            }

            // Breadth-first search across water from the reached area to the nearest unreached land.
            var cameFrom = new int[world.Width * world.Height];
            Array.Fill(cameFrom, -1);
            var frontier = new Queue<int>();
            for (var i = 0; i < reached.Length; i++)
            {
                if (reached[i])
                {
                    frontier.Enqueue(i);
                    cameFrom[i] = i;
                }
            }

            var target = -1;
            while (frontier.Count > 0 && target < 0)
            {
                var index = frontier.Dequeue();
                foreach (var next in Neighbours(world, index))
                {
                    if (cameFrom[next] >= 0 || world.Tiles[next] == TileType.Rock)
                    {
                        continue;
                    }

                    cameFrom[next] = index;
                    if (world.Tiles[next] != TileType.Water && !reached[next] && RegionSize(world, next, reached) >= 25)
                    {
                        target = next;
                        break;
                    }

                    frontier.Enqueue(next);
                }
            }

            if (target < 0)
            {
                return;
            }

            for (var index = cameFrom[target]; !reached[index]; index = cameFrom[index])
            {
                if (world.Tiles[index] == TileType.Water)
                {
                    world.Tiles[index] = TileType.Ice;
                }
            }
        }
    }

    private static int RegionSize(WorldState world, int start, bool[] excluded)
    {
        var seen = new HashSet<int> { start };
        var queue = new Queue<int>();
        queue.Enqueue(start);
        while (queue.Count > 0 && seen.Count < 25)
        {
            foreach (var next in Neighbours(world, queue.Dequeue()))
            {
                if (!excluded[next] && seen.Add(next) && Walkable(world, next % world.Width, next / world.Width))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return seen.Count;
    }

    private static IEnumerable<int> Neighbours(WorldState world, int index)
    {
        var x = index % world.Width;
        var y = index / world.Width;
        if (x > 0) yield return index - 1;
        if (x < world.Width - 1) yield return index + 1;
        if (y > 0) yield return index - world.Width;
        if (y < world.Height - 1) yield return index + world.Width;
    }

    private static void PopulateAnimals(WorldState world, Random rng, int cx, int cy)
    {
        void Add(AnimalKind kind, int x, int y, int maxAge)
        {
            if (!Walkable(world, x, y))
            {
                return;
            }

            world.Animals.Add(new Animal
            {
                Id = Guid.NewGuid(), Kind = kind, X = x, Y = y, TargetX = x, TargetY = y,
                BornDay = -rng.Next(0, maxAge / 2), MaxAge = maxAge
            });
        }

        var area = world.Width * world.Height / 10000.0;
        var reach = (int)(35 * Math.Sqrt(area));
        for (var i = 0; i < (int)(18 * area); i++)
        {
            var (x, y) = RandomTileOfType(world, rng, TileType.Forest, cx, cy, reach);
            Add(AnimalKind.Lokatepe, x, y, 150);
        }

        for (var herd = 0; herd < (int)Math.Round(2 * area); herd++)
        {
            var angle = rng.NextDouble() * Math.PI * 2;
            var hx = Math.Clamp(cx + (int)(Math.Cos(angle) * (18 + rng.Next(reach / 2))), 3, world.Width - 4);
            var hy = Math.Clamp(cy + (int)(Math.Sin(angle) * (18 + rng.Next(reach / 2))), 3, world.Height - 4);
            for (var i = 0; i < 4; i++)
            {
                Add(AnimalKind.Vezero, hx + rng.Next(-2, 3), hy + rng.Next(-2, 3), 600);
            }
        }

        for (var i = 0; i < (int)(5 * area); i++)
        {
            var (x, y) = RandomTileOfType(world, rng, TileType.Snow, cx, cy, reach);
            Add(AnimalKind.Reindeer, x, y, 400);
        }
    }

    private static void EnsureForestNear(WorldState world, Random rng, int cx, int cy)
    {
        var forestNearby = 0;
        for (var y = cy - 15; y <= cy + 15; y++)
        {
            for (var x = cx - 15; x <= cx + 15; x++)
            {
                if (world.InBounds(x, y) && world.TileAt(x, y) == TileType.Forest)
                {
                    forestNearby++;
                }
            }
        }

        if (forestNearby >= 60)
        {
            return;
        }

        for (var grove = 0; grove < 3; grove++)
        {
            var gx = Math.Clamp(cx + rng.Next(-12, 13), 2, world.Width - 3);
            var gy = Math.Clamp(cy + rng.Next(-12, 13), 2, world.Height - 3);
            if (Math.Abs(gx - cx) < 5 && Math.Abs(gy - cy) < 5)
            {
                gx += 7;
            }

            for (var y = gy - 3; y <= gy + 3; y++)
            {
                for (var x = gx - 3; x <= gx + 3; x++)
                {
                    if (world.InBounds(x, y) && world.TileAt(x, y) == TileType.Snow && rng.NextDouble() < 0.75)
                    {
                        world.SetTile(x, y, TileType.Forest);
                    }
                }
            }
        }
    }

    public static (int X, int Y) RandomTileOfType(WorldState world, Random rng, TileType type, int cx, int cy, int radius)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var x = Math.Clamp(cx + rng.Next(-radius, radius + 1), 0, world.Width - 1);
            var y = Math.Clamp(cy + rng.Next(-radius, radius + 1), 0, world.Height - 1);
            if (world.TileAt(x, y) == type)
            {
                return (x, y);
            }
        }

        return (Math.Clamp(cx + rng.Next(-radius, radius + 1), 0, world.Width - 1),
                Math.Clamp(cy + rng.Next(-radius, radius + 1), 0, world.Height - 1));
    }

    private sealed class ValueNoise
    {
        private readonly double[] _values = new double[256];
        private readonly int[] _perm = new int[512];

        public ValueNoise(int seed)
        {
            var rng = new Random(seed);
            for (var i = 0; i < 256; i++)
            {
                _values[i] = rng.NextDouble();
                _perm[i] = i;
            }

            for (var i = 255; i > 0; i--)
            {
                var j = rng.Next(i + 1);
                (_perm[i], _perm[j]) = (_perm[j], _perm[i]);
            }

            for (var i = 0; i < 256; i++)
            {
                _perm[256 + i] = _perm[i];
            }
        }

        private double Lattice(int x, int y) => _values[_perm[(_perm[x & 255] + y) & 255]];

        private static double Smooth(double t) => t * t * (3 - 2 * t);

        public double Sample(double x, double y)
        {
            var x0 = (int)Math.Floor(x);
            var y0 = (int)Math.Floor(y);
            var tx = Smooth(x - x0);
            var ty = Smooth(y - y0);
            var a = Lattice(x0, y0);
            var b = Lattice(x0 + 1, y0);
            var c = Lattice(x0, y0 + 1);
            var d = Lattice(x0 + 1, y0 + 1);
            var top = a + (b - a) * tx;
            var bottom = c + (d - c) * tx;
            return top + (bottom - top) * ty;
        }

        public double Fractal(double x, double y) =>
            (Sample(x, y) * 0.6 + Sample(x * 2.1, y * 2.1) * 0.3 + Sample(x * 4.3, y * 4.3) * 0.1);
    }
}
