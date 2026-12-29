using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kitekiln
{
    public enum Phase { Idle, Flying, FindingRival, Gust, Memorize, ChooseCargo }

    /// <summary>Runs one local turn at a time. Both hosts drive it with elapsed seconds and UTC.</summary>
    public sealed class GameSession
    {
        private readonly Random random;
        private readonly BoardManager board;
        private readonly PvPManager pvp;
        private Task<EncounterTarget> request;
        private float preview;
        public readonly EconomyManager Economy;
        public Profile State => Economy.State;
        public Phase Phase { get; private set; }
        public Flight Flight { get; private set; }
        public EncounterTarget Target { get; private set; }
        public float Distance { get; private set; }
        public string Message { get; private set; } = "Catch the wind. Build the sky.";
        public event Action<Profile> Checkpoint;

        public GameSession(Profile state, Random random, PvPManager pvp)
        {
            this.random = random;
            this.pvp = pvp ?? throw new ArgumentNullException(nameof(pvp));
            board = new BoardManager(random);
            Economy = new EconomyManager(state);
        }

        public bool Launch(Current lane, int power, long now)
        {
            if (Phase != Phase.Idle || (lane != Current.Azure && lane != Current.Gold)) return false;
            if (!Economy.Spend(power, now)) return false;
            Flight = board.Launch(State.Node, lane, power);
            Distance = 0;
            Phase = Phase.Flying;
            Message = "Wind burst   ·   " + Flight.Steps + (Flight.Steps == 1 ? " stop" : " stops");
            return true;
        }

        public bool Upgrade(int index)
        {
            if (Phase != Phase.Idle || !Economy.Upgrade(index)) return false;
            Message = State.Progress == 25 ? "Island awakened!   +10 prisms" :
                EconomyManager.Works[index] + "   ·   Level " + State.Levels[index];
            Checkpoint?.Invoke(State);
            return true;
        }

        public void Tick(float deltaSeconds, long now)
        {
            Economy.Refresh(now);
            if (Phase == Phase.Memorize)
            {
                preview -= deltaSeconds;
                if (preview <= 0) Phase = Phase.ChooseCargo;
                return;
            }
            if (Phase == Phase.Flying)
            {
                Distance = Math.Min(Flight.Steps, Distance + deltaSeconds * 4);
                if (Distance < Flight.Steps) return;

                // Passing a tile never triggers it. Only the endpoint can open an encounter.
                if (Flight.Landing != Tile.Salvage && Flight.Landing != Tile.Gust)
                {
                    Settle(null);
                    return;
                }
                Phase = Phase.FindingRival;
                var kind = Flight.Landing == Tile.Gust ? EncounterKind.Gust : EncounterKind.Salvage;
                request = pvp.FetchTargetAsync(kind, CancellationToken.None);
            }
            if (Phase != Phase.FindingRival || !request.IsCompleted) return;
            if (request.IsFaulted || request.IsCanceled)
            {
                // Offline fallback when a target provider is unavailable.
                _ = request.Exception;
                Settle(new EncounterResult("No rival found.", 45));
                return;
            }
            Target = request.GetAwaiter().GetResult();
            preview = 1.5f;
            Phase = Target.Kind == EncounterKind.Gust ? Phase.Gust : Phase.Memorize;
        }

        public bool Resolve(int slot)
        {
            if (Phase != Phase.Gust && Phase != Phase.ChooseCargo) return false;
            if (slot < 0 || slot > 2 || (Phase == Phase.Gust && slot != 0)) return false;
            Settle(pvp.Resolve(Target, slot));
            return true;
        }

        private void Settle(EncounterResult result)
        {
            Message = Economy.Award(Flight.Landing, Flight.Power, random, result);
            State.Node = Flight.Destination;
            Flight = null;
            Target = null;
            request = null;
            Phase = Phase.Idle;
            Checkpoint?.Invoke(State);
        }
    }
}
