using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

public static class WorldGenerator
{
    public static WorldState Generate(int seed, int elfCount = SimConstants.InitialElves)
    {
        var rng = new Random(seed);
        var world = new WorldState
        {
            Seed = seed,
            Tiles = new TileType[SimConstants.MapWidth * SimConstants.MapHeight]
        };

        var forestNoise = new ValueNoise(rng.Next());
        var iceNoise = new ValueNoise(rng.Next());
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                var forest = forestNoise.Fractal(x / 18.0, y / 18.0);
                var ice = iceNoise.Fractal(x / 14.0, y / 14.0);
                var tile = TileType.Snow;
                if (ice > 0.68)
                {
                    tile = TileType.Ice;
                }
                else if (forest > 0.57)
                {
                    tile = TileType.Forest;
                }

                world.SetTile(x, y, tile);
            }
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
                MaxAge = 320 + rng.Next(0, 260),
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

        return world;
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
