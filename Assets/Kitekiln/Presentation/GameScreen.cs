using System;

namespace Kitekiln
{
    /// <summary>Shared portrait layout in a 390 x 780 safe area. Text and icons are centered.</summary>
    public interface ICanvas
    {
        void Box(float x, float y, float width, float height, float radius, string color);
        void Text(float x, float y, int size, string color, string text);
        void Icon(float x, float y, float size, string asset);
    }

    public sealed class GameScreen
    {
        private enum Panel { Main, Build, Atlas, Guide }
        private Panel panel;
        private const string Ink = "#153659", Pale = "#FFF9E8", White = "#FFFFFF", Sun = "#FFCD45";
        private const string Blue = "#216A9A", Mint = "#68E5D5", Shadow = "#102F5866";
        private static readonly string[] Icons = { "dock", "shards", "breeze", "ward", "atlas", "gust", "cargo" };
        private static readonly string[] Colors = { "#239CAC", "#FFE894", "#12B7CD", "#69CCFF", "#A875E8", "#FF6951", "#FF9F50" };
        private static readonly string[] Guide =
        {
            "Launch Dock   +105 shards", "Sun harvest   +95 shards", "+3 Breeze (up to 60) and 35 shards",
            "+1 ward and 40 shards, or 80 if full", "One field note and 45 shards",
            "Mischief Gust   50 or 115 shards", "Cloud Salvage   45 or 135 shards"
        };

        public readonly GameSession Game;
        public Current Lane { get; private set; }
        public int Power { get; private set; } = 1;
        private Profile State => Game.State;
        public GameScreen(GameSession game) => Game = game;

        public void Tap(float x, float y, long now)
        {
            if (x < 0 || y < 0 || x >= 390 || y >= 780) return;
            if (Game.Phase == Phase.Gust)
            {
                if (y >= 408 && y <= 467 && x >= 78 && x <= 312) Game.Resolve(0);
                return;
            }
            if (Game.Phase == Phase.ChooseCargo)
            {
                if (y >= 393 && y <= 467 && x >= 45 && x < 345) Game.Resolve((int)(x - 45) / 100);
                return;
            }
            if (Game.Phase != Phase.Idle) return;
            if (panel != Panel.Main)
            {
                if (y >= 590 && y < 647 && x > 95 && x < 295) panel = Panel.Main;
                else if (panel == Panel.Build && y >= 241 && y < 551 && x >= 228 && x <= 339)
                    Game.Upgrade((int)(y - 241) / 62);
                return;
            }
            if (x >= 335 && y >= 55 && y < 110) panel = Panel.Guide;
            if (y >= 579 && y < 631 && x >= 24 && x <= 366)
                Lane = x < 195 ? Current.Gold : Current.Azure;
            if (y >= 632 && y < 707)
            {
                if (x >= 106 && x <= 284) Game.Launch(Lane, Power, now);
                else if (x < 100) panel = Panel.Build;
                else if (x > 290) panel = Panel.Atlas;
            }
            if (y >= 711 && y < 767 && x > 229 && x < 366)
                Power = Power == 1 ? 2 : Power == 2 ? 5 : 1;
        }

        public void Draw(ICanvas c, long now)
        {
            Balance(c, 69, "shards", State.Sunshards.ToString());
            Balance(c, 195, "prism", State.Prismstones.ToString());
            Balance(c, 321, "ward", State.Wards + " / 3");
            c.Text(195, 87, 29, "#114975", "Sunbell Haven");
            c.Text(195, 84, 29, White, "Sunbell Haven");
            Disk(c, 357, 83, 16, Ink);
            c.Text(357, 83, 19, White, "?");
            c.Box(90, 110, 210, 25, 13, Ink);
            c.Box(97, 117, 128, 11, 6, Blue);
            if (State.Progress > 0) c.Box(97, 117, 128 * State.Progress / 25f, 11, 6, Sun);
            c.Text(262, 123, 13, Pale, State.Progress + " / 25");
            DrawTrack(c);
            DrawControls(c, now);
            if (Game.Target != null) DrawChallenge(c);
            else if (panel != Panel.Main) DrawPanel(c);
        }

        private static void Disk(ICanvas c, float x, float y, float r, string color) =>
            c.Box(x - r, y - r, r * 2, r * 2, r, color);

        private static void Balance(ICanvas c, int x, string asset, string value)
        {
            c.Box(x - 52, 20, 104, 32, 16, "#104169");
            c.Icon(x - 39, 35, 38, asset);
            c.Text(x + 11, 36, value.Length > 6 ? 12 : 16, White, value);
        }

        private void DrawTrack(ICanvas c)
        {
            for (int i = 0; i < BoardManager.Map.Count; i++)
            {
                var node = BoardManager.Map[i];
                if (node.Gold != node.Azure)
                {
                    Track(c, i, node.Azure, Current.Azure);
                    Track(c, i, node.Gold, Current.Gold);
                }
                else if (i == 11 || i == 12) Track(c, i, node.Gold, Current.Azure);
                else if (i == 1 || i == 7) Track(c, i, node.Gold, Current.Gold);
                else Track(c, i, node.Gold, null);
            }
            foreach (var node in BoardManager.Map)
            {
                float x = node.Position.X, y = node.Position.Y;
                int t = (int)node.Tile;
                Disk(c, x, y + 3, 21, Shadow);
                Disk(c, x, y, 20, White);
                Disk(c, x, y, 17, Colors[t]);
                c.Icon(x, y, 27, Icons[t]);
            }
            Point p = Game.Flight == null ? BoardManager.Map[State.Node].Position : Game.Flight.Sample(Game.Distance);
            Disk(c, p.X, p.Y, 23, "#FFCB38");
            Disk(c, p.X, p.Y, 19, Pale);
            c.Icon(p.X, p.Y - 9, 63, "kite");
        }

        private void Track(ICanvas c, int from, int to, Current? lane)
        {
            bool active = lane == null || Lane == lane;
            string color = lane == null ? White : lane == Current.Gold ? Sun : "#46EEFF";
            for (int dot = 2; dot <= 8; dot++)
            {
                var p = BoardManager.Curve(from, to, dot / 10f);
                Disk(c, p.X, p.Y + 1, active ? 3.6f : 2.3f, Shadow);
                Disk(c, p.X, p.Y, active ? 3 : 1.8f, active ? color : "#FFFFFFAC");
            }
        }

        private void DrawControls(ICanvas c, long now)
        {
            c.Text(195, 558, 14, Ink, Game.Message);
            c.Box(12, 577, 366, 190, 30, "#BB745B");
            c.Box(12, 573, 366, 190, 30, Ink);
            c.Box(25, 584, 340, 43, 21, "#0B2947");
            bool gold = Lane == Current.Gold;
            c.Box(gold ? 28 : 196, 587, 166, 37, 18, gold ? Sun : Mint);
            c.Text(111, 605, 15, gold ? Ink : Pale, "Gold current");
            c.Text(279, 605, 15, gold ? Pale : Ink, "Azure current");

            c.Icon(64, 659, 42, "tools");
            c.Text(64, 691, 14, White, "Build");
            c.Icon(326, 659, 42, "atlas");
            c.Text(326, 691, 14, White, "Atlas");
            bool ready = State.Breeze >= Power && Game.Phase == Phase.Idle;
            c.Box(106, 641, 178, 64, 25, ready ? "#B33B32" : Blue);
            c.Box(106, 636, 178, 64, 25, ready ? "#FF6342" : "#377FAF");
            c.Box(122, 639, 146, 3, 2, "#FFFFFF66");
            c.Text(195, 659, 22, White, Game.Phase == Phase.Idle ? (ready ? "LAUNCH" : "REFILLING") : "IN FLIGHT");
            c.Text(195, 683, 13, Pale, "Cost  " + Power + " Breeze");

            c.Icon(49, 735, 26, "breeze");
            c.Text(101, 735, 16, White, State.Breeze + " / 60");
            long wait = Math.Max(0, State.NextTick - now);
            c.Text(181, 735, 13, Mint, State.Breeze == 60 ? "Full" : "+" + wait / 60 + "m " + wait % 60 + "s");
            c.Box(230, 716, 130, 38, 19, Blue);
            c.Text(295, 735, 14, White, "Sail Power  x" + Power);
        }

        private void DrawChallenge(ICanvas c)
        {
            var rival = Game.Target;
            bool gust = rival.Kind == EncounterKind.Gust;
            bool preview = Game.Phase == Phase.Memorize;
            c.Box(0, 0, 390, 780, 0, "#072742AA");
            c.Box(25, 270, 340, 226, 28, Pale);
            c.Text(195, 309, 25, Ink, gust ? "Mischief Gust" : "Cloud Salvage");
            c.Text(195, 342, 14, Blue, "Practice rival   ·   " + rival.Name);
            if (gust)
            {
                c.Text(195, 375, 16, Ink, "Wind Wards   " + rival.Wards + " / 3");
                c.Box(78, 408, 234, 59, 23, Sun);
                c.Text(195, 437, 20, Ink, "Send gust");
                return;
            }
            c.Text(195, 371, 15, Ink, preview ? "Remember the glowing cargo" : "Where was the glowing cargo?");
            for (int i = 0; i < 3; i++)
            {
                int x = 95 + 100 * i;
                c.Box(x - 40, 393, 80, 74, 16, preview && rival.CargoSlot == i ? Sun : Blue);
                c.Icon(x, 430, 55, "cargo");
            }
        }

        private void DrawPanel(ICanvas c)
        {
            c.Box(0, 0, 390, 780, 0, "#082853AA");
            c.Box(24, 132, 342, 530, 29, Pale);
            c.Text(195, 176, 25, Ink, panel == Panel.Build ? "Skyworks" : panel == Panel.Guide ? "Flight guide" : "Sky Atlas");
            if (panel == Panel.Build)
            {
                c.Text(195, 213, 16, Blue, State.Progress == 25 ? "Island awakened!   +10 prisms" : State.Sunshards + " Sunshards");
                for (int i = 0; i < 5; i++)
                {
                    int y = 272 + 62 * i;
                    c.Text(133, y - 9, 16, Ink, EconomyManager.Works[i]);
                    c.Text(133, y + 12, 13, Blue, "Level " + State.Levels[i] + " / 5");
                    int cost = Game.Economy.Price(i);
                    c.Box(228, y - 24, 111, 48, 18, cost == 0 ? Mint : cost <= State.Sunshards ? Sun : "#D8E2EA");
                    if (cost != 0) c.Icon(251, y, 27, "shards");
                    c.Text(cost == 0 ? 283 : 298, y, 16, Ink, cost == 0 ? "Done" : cost.ToString());
                }
                c.Text(195, 563, 13, Blue, "Tap a gold price to upgrade.");
            }
            else if (panel == Panel.Atlas)
            {
                c.Text(195, 211, 15, Blue, "Creatures of Dawn   ·   Collect all 8");
                for (int i = 0; i < 8; i++)
                {
                    int y = 251 + 39 * i;
                    bool found = State.Atlas[i] > 0;
                    c.Box(56, y - 17, 278, 34, 12, found ? Mint : "#E5E9E7");
                    c.Text(168, y, 15, Ink, EconomyManager.Creatures[i]);
                    c.Text(294, y, 15, Blue, found ? "x" + State.Atlas[i] : "-");
                }
                c.Text(195, 562, 14, Blue, "Full set reward   ·   5 prisms");
            }
            else
            {
                c.Text(195, 212, 14, Blue, "Fly 1 to 6 stops. Only the last stop pays.");
                c.Text(195, 237, 14, Blue, "Pick a current for the forks at dock and wind.");
                for (int i = 0; i < Guide.Length; i++)
                {
                    int y = 279 + i * 37;
                    Disk(c, 61, y, 15, Colors[i]);
                    c.Icon(61, y, 23, Icons[i]);
                    c.Text(211, y, 13, Ink, Guide[i]);
                }
                c.Text(195, 536, 14, Blue, "Sail Power multiplies cost and shards only.");
                c.Text(195, 560, 14, Blue, "Breeze refills every 5 minutes.");
            }
            c.Box(95, 590, 200, 57, 24, Ink);
            c.Text(195, 618, 17, White, "Back to flight");
        }
    }
}
