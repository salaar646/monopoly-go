using System;

namespace Kitekiln
{
    public enum Current { Gold, Azure }
    public enum Tile { Dock, Shards, Breeze, Ward, Discovery, Gust, Salvage }

    // Portrait design coordinates. The same quadratic curves draw the track and move the kite.
    public readonly struct Point
    {
        public readonly float X, Y;
        public Point(float x, float y) { X = x; Y = y; }
    }

    public sealed class Node
    {
        public readonly Point Position;
        public readonly Tile Tile;
        public readonly int Gold, Azure;

        public Node(float x, float y, Tile tile, int next, int? fork = null)
        {
            Position = new Point(x, y);
            Tile = tile;
            Gold = next;
            Azure = fork ?? next;
        }

        public int Next(Current lane) => lane == Current.Gold ? Gold : Azure;
    }

    public sealed class Flight
    {
        private readonly int[] path;
        public int Power { get; }
        public int Steps => path.Length - 1;
        public int Destination => path[Steps];
        public Tile Landing => BoardManager.Map[Destination].Tile;
        public int NodeAt(int step) => path[step];

        internal Flight(int[] path, int power) { this.path = path; Power = power; }

        public Point Sample(float steps)
        {
            steps = Math.Max(0, Math.Min(steps, Steps));
            int i = Math.Min((int)steps, Steps - 1);
            return BoardManager.Curve(path[i], path[i + 1], steps - i);
        }
    }

    public sealed class BoardManager
    {
        public static readonly System.Collections.ObjectModel.ReadOnlyCollection<Node> Map =
            Array.AsReadOnly(new[]
            {
                new Node(195, 515, Tile.Dock, 1, 11),
                new Node( 86, 476, Tile.Shards, 2),
                new Node( 43, 391, Tile.Ward, 3),
                new Node( 39, 297, Tile.Gust, 4),
                new Node( 83, 222, Tile.Shards, 5),
                new Node(151, 185, Tile.Discovery, 6),
                new Node(232, 183, Tile.Breeze, 7, 12),
                new Node(318, 217, Tile.Shards, 8),
                new Node(350, 296, Tile.Salvage, 9),
                new Node(345, 389, Tile.Shards, 10),
                new Node(291, 468, Tile.Discovery, 0),
                new Node(137, 439, Tile.Breeze, 2),
                new Node(267, 257, Tile.Discovery, 8)
            });

        private readonly Random random;
        public BoardManager(Random random) => this.random = random ?? throw new ArgumentNullException(nameof(random));

        // One percentile draw per launch, independent of the payout multiplier.
        public static int Distance(int percentile)
        {
            if (percentile < 0 || percentile >= 100) throw new ArgumentOutOfRangeException(nameof(percentile));
            if (percentile < 10) return 1;
            if (percentile < 25) return 2;
            if (percentile < 50) return 3;
            if (percentile < 75) return 4;
            return percentile < 90 ? 5 : 6;
        }

        public Flight Launch(int start, Current current, int power)
        {
            if (start < 0 || start >= Map.Count) throw new ArgumentOutOfRangeException(nameof(start));
            if (current != Current.Gold && current != Current.Azure) throw new ArgumentOutOfRangeException(nameof(current));
            if (!EconomyManager.IsPower(power)) throw new ArgumentOutOfRangeException(nameof(power));

            int[] path = new int[1 + Distance(random.Next(100))];
            path[0] = start;
            for (int i = 1; i < path.Length; i++)
                path[i] = Map[path[i - 1]].Next(current);
            return new Flight(path, power);
        }

        public static Point Curve(int from, int to, float t)
        {
            var a = Map[from].Position;
            var b = Map[to].Position;
            float bend = 0.26f * t * (1 - t);
            return new Point(a.X + (b.X - a.X) * t + (b.Y - a.Y) * bend,
                             a.Y + (b.Y - a.Y) * t - (b.X - a.X) * bend);
        }
    }
}
