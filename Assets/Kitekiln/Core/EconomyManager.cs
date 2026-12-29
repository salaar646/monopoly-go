using System;

namespace Kitekiln
{
    // Local, untrusted prototype save. Only completed actions are checkpointed.
    [Serializable]
    public sealed class Profile
    {
        public int Version = 1;
        public int Node;
        public int Sunshards = 120;
        public int Prismstones;
        public int Breeze = EconomyManager.Cap;
        public long NextTick;
        public int Wards = 1;
        public int[] Levels = new int[5];
        public int[] Atlas = new int[8];

        public bool IsValid()
        {
            return Version == 1 && Node >= 0 && Node < BoardManager.Map.Count &&
                Sunshards >= 0 && Prismstones >= 0 && Wards >= 0 && Wards <= 3 &&
                Breeze >= 0 && Breeze <= EconomyManager.Cap &&
                (Breeze == EconomyManager.Cap ? NextTick == 0 : NextTick > 0) &&
                Levels != null && Levels.Length == 5 && Array.TrueForAll(Levels, x => x >= 0 && x <= 5) &&
                Atlas != null && Atlas.Length == 8 && Array.TrueForAll(Atlas, x => x >= 0);
        }

        public int Progress => Levels[0] + Levels[1] + Levels[2] + Levels[3] + Levels[4];
    }

    public sealed class EconomyManager
    {
        public const int Cap = 60, TickSeconds = 300;
        public static readonly string[] Works = { "Windmill", "Kite Workshop", "Sun Orchard", "Observatory", "Great Kiln" };
        public static readonly string[] Creatures =
            { "Pufffinch", "Dewtail", "Ribbonwing", "Copper Moth", "Lantern Hare", "Cloudray", "Dawnfox", "Solar Whale" };

        public Profile State { get; }
        public EconomyManager(Profile state)
        {
            if (state == null || !state.IsValid()) throw new ArgumentException("Invalid profile.");
            State = state;
        }

        public static bool IsPower(int power) => power == 1 || power == 2 || power == 5;

        // Use the next scheduled tick so another spend never discards a partial refill.
        public void Refresh(long now)
        {
            if (State.Breeze == Cap || now < State.NextTick) return;
            int ticks = (int)Math.Min(Cap - State.Breeze, 1 + (now - State.NextTick) / TickSeconds);
            State.Breeze += ticks;
            State.NextTick = State.Breeze == Cap ? 0 : State.NextTick + ticks * TickSeconds;
        }

        public bool Spend(int power, long now)
        {
            if (!IsPower(power)) return false;
            Refresh(now);
            if (State.Breeze < power) return false;
            if (State.Breeze == Cap) State.NextTick = now + TickSeconds;
            State.Breeze -= power;
            return true;
        }

        public int Price(int index)
        {
            int level = State.Levels[index];
            return level == 5 ? 0 : 100 + 50 * level;
        }

        public bool Upgrade(int index)
        {
            if (index < 0 || index >= State.Levels.Length) return false;
            int price = Price(index);
            if (price == 0 || State.Sunshards < price) return false;
            State.Sunshards -= price;
            State.Levels[index]++;
            if (State.Progress == 25) State.Prismstones += 10;
            return true;
        }

        // Only Sunshards scale with Sail Power. Overflow wards convert to a shard bonus.
        internal string Award(Tile tile, int power, Random random, EncounterResult encounter)
        {
            int shards;
            string label;
            switch (tile)
            {
                case Tile.Dock: label = "Launch Dock"; shards = 105; break;
                case Tile.Shards: label = "Sun harvest"; shards = 95; break;
                case Tile.Breeze:
                    int gain = Math.Min(3, Cap - State.Breeze);
                    State.Breeze += gain;
                    if (State.Breeze == Cap) State.NextTick = 0;
                    label = "+" + gain + " Breeze";
                    shards = 35;
                    break;
                case Tile.Ward:
                    bool full = State.Wards == 3;
                    if (!full) State.Wards++;
                    label = full ? "Ward converted" : "+1 Wind Ward";
                    shards = full ? 80 : 40;
                    break;
                case Tile.Discovery:
                    int slot = random.Next(Creatures.Length);
                    label = Creatures[slot];
                    if (++State.Atlas[slot] > 1) label += " (copy)";
                    else if (Array.TrueForAll(State.Atlas, count => count > 0))
                    {
                        State.Prismstones += 5;
                        label = "Atlas full! +5 prisms";
                    }
                    shards = 45;
                    break;
                case Tile.Salvage:
                case Tile.Gust:
                    if (encounter == null) throw new InvalidOperationException("Finish the encounter first.");
                    shards = encounter.Sunshards;
                    label = encounter.Message;
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(tile));
            }
            int payout = shards * power;
            State.Sunshards = checked(State.Sunshards + payout);
            return label + "   +" + payout + " shards";
        }
    }
}
