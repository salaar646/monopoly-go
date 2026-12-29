using System;
using System.Threading;
using System.Threading.Tasks;
using Kitekiln;

public static class PvPTests
{
    private sealed class RivalSource : IPvPTargetSource
    {
        public readonly PvPOpponent Rival = new PvPOpponent("Lulu", 1);
        public Task<PvPOpponent> Deferred;

        public Task<PvPOpponent> FetchTargetAsync(EncounterKind kind, CancellationToken token)
        {
            return Deferred ?? Task.FromResult(Rival);
        }
    }

    public static void Run()
    {
        var source = new RivalSource();
        var pvp = new PvPManager(source);
        var gust = Fetch(pvp, EncounterKind.Gust);
        Check(gust.Name == "Lulu" && gust.Wards == 1, "Initial rival state");
        Expect<InvalidOperationException>(() => Fetch(pvp, EncounterKind.Gust));
        Expect<InvalidOperationException>(() => new PvPManager().Resolve(gust, 0));
        Check(pvp.Resolve(gust, 0).Sunshards == 50 && source.Rival.Wards == 0, "Consume one ward");
        Expect<InvalidOperationException>(() => pvp.Resolve(gust, 0));
        var next = Fetch(pvp, EncounterKind.Gust);
        Expect<InvalidOperationException>(() => pvp.Resolve(gust, 0));
        Check(next.Wards == 0 && pvp.Resolve(next, 0).Sunshards == 115, "Exposed rival");
        Check(source.Rival.Wards == 0, "Ward count never goes negative");

        source = new RivalSource();
        pvp = new PvPManager(source);
        var cargo = Fetch(pvp, EncounterKind.Salvage);
        Expect<ArgumentOutOfRangeException>(() => pvp.Resolve(cargo, 3));
        Check(pvp.Resolve(cargo, cargo.CargoSlot).Sunshards == 135, "Remembered cargo");
        cargo = Fetch(pvp, EncounterKind.Salvage);
        Check(pvp.Resolve(cargo, (cargo.CargoSlot + 1) % 3).Sunshards == 45, "Missed cargo");
        Check(source.Rival.Wards == 1, "Salvage preserves wards");

        // Even if a slow source ignores cancellation, its response must not open an encounter.
        using (var cancellation = new CancellationTokenSource())
        {
            var completion = new TaskCompletionSource<PvPOpponent>();
            source.Deferred = completion.Task;
            var request = pvp.FetchTargetAsync(EncounterKind.Gust, cancellation.Token);
            Expect<InvalidOperationException>(() => Fetch(pvp, EncounterKind.Gust));
            cancellation.Cancel();
            completion.SetResult(source.Rival);
            Expect<OperationCanceledException>(() => request.GetAwaiter().GetResult());
            Check(Fetch(pvp, EncounterKind.Gust).Wards == 1, "Ready to retry after cancellation");
        }

        var simulated = new PvPManager();
        var target = Fetch(simulated, EncounterKind.Salvage);
        Check(target.CargoSlot >= 0 && target.CargoSlot < 3, "Default simulation has three slots");
        Check(simulated.Resolve(target, target.CargoSlot).Sunshards == 135, "Default settlement");
    }

    private static EncounterTarget Fetch(PvPManager pvp, EncounterKind kind)
    {
        return pvp.FetchTargetAsync(kind, CancellationToken.None).GetAwaiter().GetResult();
    }

    private static void Check(bool condition, string scenario)
    {
        if (!condition) throw new Exception("PvP failed: " + scenario);
    }

    private static void Expect<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception("Expected " + typeof(T).Name);
    }
}
