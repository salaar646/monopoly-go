using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kitekiln
{
    public enum EncounterKind { Gust, Salvage }

    /// <summary>Return a rival for the current flight. Reuse rivals to retain simulated damage.</summary>
    public interface IPvPTargetSource
    {
        Task<PvPOpponent> FetchTargetAsync(EncounterKind kind, CancellationToken token);
    }

    public sealed class PvPOpponent
    {
        public string Name { get; }
        public int Wards { get; internal set; }

        public PvPOpponent(string name, int wards)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Missing rival name.", nameof(name));
            if (wards < 0 || wards > 3) throw new ArgumentOutOfRangeException(nameof(wards));
            Name = name;
            Wards = wards;
        }
    }

    public sealed class SimulatedTargetSource : IPvPTargetSource
    {
        private readonly Random random = new Random();
        private readonly PvPOpponent[] rivals =
        {
            new PvPOpponent("Tavi", 1),
            new PvPOpponent("Rue", 0),
            new PvPOpponent("Nol", 2),
            new PvPOpponent("Fenn", 0)
        };

        public Task<PvPOpponent> FetchTargetAsync(EncounterKind kind, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(rivals[random.Next(rivals.Length)]);
        }
    }

    /// <summary>Snapshot for the encounter UI. Hide the highlighted cargo after the preview.</summary>
    public sealed class EncounterTarget
    {
        public EncounterKind Kind { get; }
        public string Name => Rival.Name;
        public int Wards { get; }
        public int CargoSlot { get; } // Zero-based. This slot stays fixed until the player's choice.
        internal PvPOpponent Rival { get; }

        internal EncounterTarget(EncounterKind kind, PvPOpponent rival, int cargoSlot)
        {
            Kind = kind;
            Rival = rival;
            Wards = rival.Wards;
            CargoSlot = cargoSlot;
        }
    }

    public sealed class EncounterResult
    {
        public string Message { get; }
        public int Sunshards { get; } // Base payout. Apply Sail Power once in the flight controller.

        internal EncounterResult(string message, int sunshards)
        {
            Message = message;
            Sunshards = sunshards;
        }
    }

    /// <summary>
    /// One offline encounter per manager at a time. For live play, the server must also
    /// resolve the encounter and commit both players' changes before granting rewards.
    /// </summary>
    public sealed class PvPManager
    {
        private readonly IPvPTargetSource source;
        private readonly Random random = new Random();
        private readonly object gate = new object();
        private bool fetching;
        private EncounterTarget pending;

        public PvPManager() : this(new SimulatedTargetSource()) { }

        public PvPManager(IPvPTargetSource source)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
        }

        public async Task<EncounterTarget> FetchTargetAsync(EncounterKind kind, CancellationToken token)
        {
            if (kind != EncounterKind.Gust && kind != EncounterKind.Salvage)
                throw new ArgumentOutOfRangeException(nameof(kind));
            token.ThrowIfCancellationRequested();
            lock (gate)
            {
                if (fetching || pending != null) throw new InvalidOperationException("Encounter already active.");
                fetching = true;
            }

            try
            {
                var rival = await source.FetchTargetAsync(kind, token);
                token.ThrowIfCancellationRequested();
                if (rival == null) throw new InvalidOperationException("No rival available.");
                lock (gate)
                {
                    pending = new EncounterTarget(kind, rival, random.Next(3));
                    return pending;
                }
            }
            finally
            {
                lock (gate) fetching = false;
            }
        }

        public EncounterResult Resolve(EncounterTarget target, int slot)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (slot < 0 || slot > 2) throw new ArgumentOutOfRangeException(nameof(slot));
            lock (gate)
            {
                // Only the exact snapshot handed out by this manager can settle the flight.
                if (target != pending) throw new InvalidOperationException("Encounter is no longer active.");
                pending = null;
                if (target.Kind == EncounterKind.Salvage)
                    return slot == target.CargoSlot
                        ? new EncounterResult("Radiant cargo recovered!", 135)
                        : new EncounterResult("Ordinary cargo recovered.", 45);

                if (target.Rival.Wards == 0) return new EncounterResult("Windmill spun backwards!", 115);
                target.Rival.Wards--;
                return new EncounterResult("A Wind Ward caught the gust.", 50);
            }
        }
    }
}
