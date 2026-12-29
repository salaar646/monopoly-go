using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kitekiln;

internal static class Program
{
    public static void Main()
    {
        Action[] tests = { Routes, Regeneration, Landings, Atlas, Construction, SaveRoundTrip,
                           PvPTests.Run, Encounters, TargetFailure, TouchControls };
        foreach (var test in tests)
        {
            test();
            Console.WriteLine($"PASS {test.Method.DeclaringType.Name}.{test.Method.Name}");
        }
        Console.WriteLine($"{tests.Length} test groups passed.");
        SimulatePacing();
    }

    private static void Check(bool ok, string scenario)
    {
        if (!ok) throw new InvalidOperationException("Failed: " + scenario);
    }

    private static void OutOfRange(Action action)
    {
        try { action(); }
        catch (ArgumentOutOfRangeException) { return; }
        throw new Exception("Expected ArgumentOutOfRangeException");
    }

    // Fail on additional draws. One distance draw per flight, plus an optional Atlas draw.
    private sealed class ScriptedRandom : Random
    {
        private readonly int[] values;
        private int index;
        public ScriptedRandom(params int[] values) { this.values = values; }
        public override int Next(int maxValue)
        {
            int draw = values[index++];
            Check(draw >= 0 && draw < maxValue, "RNG bounds");
            return draw;
        }
    }

    private static void Routes()
    {
        int[] counts = { 10, 15, 25, 25, 15, 10 };
        int percentile = 0;
        for (int i = 0; i < counts.Length; i++)
            for (int n = 0; n < counts[i]; n++)
                Check(BoardManager.Distance(percentile++) == i + 1, "Percentile weighting");
        OutOfRange(() => BoardManager.Distance(-1));
        OutOfRange(() => BoardManager.Distance(100));
        var board = new BoardManager(new ScriptedRandom());
        OutOfRange(() => board.Launch(-1, Current.Gold, 1));
        OutOfRange(() => board.Launch(13, Current.Gold, 1));
        OutOfRange(() => board.Launch(0, (Current)2, 1));
        OutOfRange(() => board.Launch(0, Current.Gold, 3));

        foreach (var lane in new[] { Current.Gold, Current.Azure })
        {
            int[] next = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 0, 2, 8 };
            if (lane == Current.Azure) { next[0] = 11; next[6] = 12; }
            for (int start = 0; start < next.Length; ++start)
            {
                var f = new BoardManager(new ScriptedRandom(99)).Launch(start, lane, 5);
                Check(f.Power == 5 && f.Steps == 6, "Power independent of distance");
                int node = start;
                Check(f.Sample(-1).Equals(BoardManager.Map[node].Position), "Start clamp");
                for (int i = 0; i < f.Steps; ++i)
                {
                    var a = BoardManager.Map[node].Position;
                    var b = BoardManager.Map[next[node]].Position;
                    Check(f.NodeAt(i) == node && f.Sample(i).Equals(a), "Route and spline endpoints");
                    var mid = f.Sample(i + 0.5f);
                    Check(mid.Equals(BoardManager.Curve(node, next[node], 0.5f)) &&
                          (mid.X != (a.X + b.X) / 2 || mid.Y != (a.Y + b.Y) / 2), "Curved segment");
                    node = next[node];
                }
                Check(f.Destination == node && f.Sample(7).Equals(BoardManager.Map[node].Position), "End clamp");
            }
        }
    }

    private static void Regeneration()
    {
        var state = new Profile();
        var e = new EconomyManager(state);
        Check(!e.Spend(-1, 0) && !e.Spend(3, 0) && state.Breeze == 60, "Only valid power");
        Check(e.Spend(5, 100) && e.Spend(2, 399) && state.NextTick == 400, "Partial refill retained");
        e.Refresh(399);
        Check(state.Breeze == 53, "Before tick");
        e.Refresh(400);
        e.Refresh(400);
        e.Refresh(100);
        Check(state.Breeze == 54 && state.NextTick == 700, "Exact tick and clock rollback");
        e.Refresh(1001);
        Check(state.Breeze == 56 && state.NextTick == 1300, "Multiple ticks and remainder");
        e.Refresh(1000000);
        Check(state.Breeze == 60 && state.NextTick == 0, "No stored ticks when capped");
        for (int i = 0; i < 12; i++) Check(e.Spend(5, 1000001), "Spend through cap");
        Check(!e.Spend(1, 1000300) && state.Breeze == 0, "Insufficient Breeze");
        Check(e.Spend(1, 1000301) && state.NextTick == 1000601, "Spend at refill time");
    }

    private static void Landings()
    {
        // Four stops pass through Shards, Ward and Gust. Only the last Shards tile pays.
        var g = new GameSession(new Profile(), new ScriptedRandom(50), new PvPManager());
        int saves = 0;
        g.Checkpoint += p =>
        {
            Check(g.Phase == Phase.Idle && p.IsValid() && p.Node == 4, "Checkpoint after settlement");
            ++saves;
        };
        Check(!g.Launch((Current)9, 1, 0) && !g.Launch(Current.Gold, 3, 0), "Invalid launch");
        Check(g.Launch(Current.Gold, 5, 0), "Launch");
        g.Tick(0.75f, 0);
        Check(!g.Launch(Current.Azure, 1, 0) && !g.Upgrade(0) && !g.Resolve(0), "Flight locks inputs");
        Check(g.Distance == 3 && saves == 0 && g.State.Node == 0 && g.State.Wards == 1 &&
              g.State.Sunshards == 120 && g.State.Breeze == 55, "Passing tiles grants nothing");
        g.Tick(0.25f, 0);
        g.Tick(100, 0);
        Check(saves == 1 && g.State.Sunshards == 595 && g.Flight == null, "Exactly one multiplied award");

        var dock = FlyOne(10, 2);
        Check(dock.Node == 0 && dock.Sunshards == 330, "Dock");
        var ward = FlyOne(1, 5);
        Check(ward.Wards == 2 && ward.Sunshards == 320, "Only shards multiplied");
        ward = FlyOne(1, 2, 3);
        Check(ward.Wards == 3 && ward.Sunshards == 280, "Full ward conversion");
        var breeze = FlyOne(5, 5);
        Check(breeze.Breeze == 58 && breeze.NextTick == 300 && breeze.Sunshards == 295, "Breeze reward");
        breeze = FlyOne(5, 2);
        Check(breeze.Breeze == 60 && breeze.NextTick == 0, "Breeze reward caps and clears timer");
    }

    private static Profile FlyOne(int start, int power, int wards = 1)
    {
        var state = new Profile { Node = start, Wards = wards };
        var game = new GameSession(state, new ScriptedRandom(0), new PvPManager());
        Check(game.Launch(Current.Gold, power, 0), "One stop");
        game.Tick(1, 0);
        Check(state.IsValid() && game.Phase == Phase.Idle, "Ordinary landing");
        return state;
    }

    private static void Atlas()
    {
        var state = new Profile();
        for (int i = 0; i < 9; ++i)
        {
            state.Node = 4;
            var g = new GameSession(state, new ScriptedRandom(0, i % 8), new PvPManager());
            Check(g.Launch(Current.Gold, 5, 0), "Discovery flight");
            g.Tick(1, 0);
            Check(state.Atlas[i % 8] == 1 + i / 8 && state.Sunshards == 120 + (i + 1) * 225, "Discovery payout");
            Check(state.Prismstones == (i < 7 ? 0 : 5), "One Atlas bonus including after duplicates");
        }
    }

    private static void Construction()
    {
        var state = new Profile { Sunshards = 99 };
        var game = new GameSession(state, new Random(0), new PvPManager());
        int saves = 0;
        game.Checkpoint += p => ++saves;
        Check(!game.Upgrade(-1) && !game.Upgrade(5), "Invalid work index");
        Check(!game.Upgrade(0) && state.Sunshards == 99 && saves == 0, "Insufficient shards");
        state.Sunshards = 5000;
        for (int work = 0; work < 5; ++work)
        {
            for (int level = 0; level < 5; ++level)
            {
                int price = 100 + 50 * level;
                int before = state.Sunshards;
                Check(game.Economy.Price(work) == price && game.Upgrade(work), "Upgrade price");
                Check(state.Sunshards == before - price && state.Levels[work] == level + 1, "Upgrade spend");
                Check(state.Prismstones == (state.Progress == 25 ? 10 : 0), "Awakening threshold");
            }
            Check(game.Economy.Price(work) == 0 && !game.Upgrade(work), "Maximum level");
        }
        Check(state.Progress == 25 && saves == 25 && state.Sunshards == 0, "Entire island cost");
        state.Sunshards = 5000;
        Check(!game.Upgrade(4) && state.Prismstones == 10 && saves == 25, "No repeat completion");
    }

    private static void SaveRoundTrip()
    {
        var state = new Profile { Node = 12, Sunshards = 891, Prismstones = 5, Wards = 2 };
        state.Atlas[7] = 3;
        state.Levels[4] = 5;
        new EconomyManager(state).Spend(5, 5000000000L);
        var settings = new JsonSerializerOptions { IncludeFields = true };
        string json = JsonSerializer.Serialize(state, settings);
        var loaded = JsonSerializer.Deserialize<Profile>(json, settings);
        Check(loaded.IsValid() && loaded.Node == 12 && loaded.Sunshards == 891 && loaded.Prismstones == 5 &&
              loaded.Wards == 2 && loaded.Progress == 5 && loaded.Atlas[7] == 3 &&
              loaded.Breeze == 55 && loaded.NextTick == 5000000300L, "Profile fields restored");
        new EconomyManager(loaded).Refresh(5000000300L);
        Check(loaded.Breeze == 56, "Resume partial refill");
        foreach (var invalid in new[] {
            new Profile { Node = 13 }, new Profile { Version = 2 }, new Profile { Wards = 4 },
            new Profile { Atlas = null }, new Profile { Levels = new int[4] }, new Profile { Breeze = 0 },
            new Profile { NextTick = 1 }, new Profile { Prismstones = -1 }, new Profile { Sunshards = -1 }
        }) Check(!invalid.IsValid(), "Corrupt save");
    }

    private sealed class Rivals : IPvPTargetSource
    {
        private readonly PvPOpponent[] rivals =
        {
            new PvPOpponent("Tavi", 1), new PvPOpponent("Rue", 0),
            new PvPOpponent("Nol", 2), new PvPOpponent("Fenn", 0)
        };
        private readonly Random picker;
        public Task<PvPOpponent> Response;
        public Rivals(int seed) { picker = new Random(seed); }

        public Task<PvPOpponent> FetchTargetAsync(EncounterKind kind, CancellationToken token)
            => Response ?? Task.FromResult(rivals[picker.Next(rivals.Length)]);
    }

    private static void Encounters()
    {
        var source = new Rivals(0) { Response = Task.FromResult(new PvPOpponent("Kip", 1)) };
        var g = new GameSession(new Profile { Node = 2 }, new ScriptedRandom(0, 75, 75), new PvPManager(source));
        int saves = 0;
        g.Checkpoint += p => ++saves;
        Check(g.Launch(Current.Gold, 2, 0), "Gust flight");
        g.Tick(2, 0);
        Check(g.Phase == Phase.Gust && !g.Resolve(1) && saves == 0, "Gust waits for input");
        Check(g.Resolve(0) && !g.Resolve(0) && g.State.Sunshards == 220 && saves == 1, "Ward blocks gust once");
        for (int i = 0; i < 2; i++)
        {
            g.State.Node = 3;
            Check(g.Launch(Current.Gold, 5, 0), "Salvage flight");
            g.Tick(2, 0);
            int correct = g.Target.CargoSlot;
            g.Tick(1.25f, 0);
            Check(g.Phase == Phase.Memorize && !g.Resolve(correct), "Preview prevents early selection");
            g.Tick(0.25f, 0);
            Check(g.Phase == Phase.ChooseCargo && !g.Resolve(-1) && !g.Resolve(3), "Only valid slots");
            Check(g.Resolve((correct + i) % 3) && !g.Resolve(correct), "Single cargo choice");
            Check(saves == i + 2 && g.State.Sunshards == 895 + i * 225, "Hit and miss payouts");
        }
    }

    private static void TargetFailure()
    {
        var completion = new TaskCompletionSource<PvPOpponent>();
        var pvp = new PvPManager(new Rivals(0) { Response = completion.Task });
        var g = new GameSession(new Profile { Node = 7 }, new ScriptedRandom(0), pvp);
        int saves = 0;
        g.Checkpoint += p => ++saves;
        Check(g.Launch(Current.Gold, 2, 0), "Deferred encounter");
        g.Tick(1, 0);
        Check(g.Phase == Phase.FindingRival && saves == 0 && !g.Resolve(0), "Wait for provider");
        completion.SetException(new Exception("Offline"));
        g.Tick(1, 0);
        g.Tick(1, 0);
        Check(g.Phase == Phase.Idle && saves == 1 && g.State.Node == 8 && g.State.Sunshards == 210,
              "Failure pays scaled fallback once");
    }

    private static void TouchControls()
    {
        var session = new GameSession(new Profile(), new ScriptedRandom(0), new PvPManager());
        var screen = new GameScreen(session);
        screen.Tap(64, 661, 100);
        screen.Tap(270, 270, 100);
        Check(session.State.Levels[0] == 1 && session.State.Sunshards == 20, "Touch upgrade");
        screen.Tap(195, 660, 100);
        Check(session.Phase == Phase.Idle, "Modal blocks launches");
        screen.Tap(195, 620, 100);
        screen.Tap(270, 603, 100);
        screen.Tap(260, 735, 100);
        Check(screen.Lane == Current.Azure && screen.Power == 2, "Touch controls select current and power");
        screen.Tap(195, 660, 100);
        screen.Tap(195, 660, 100);
        Check(session.Phase == Phase.Flying && session.State.Breeze == 58, "Single charge on double tap");
        session.Tick(1, 101);
        Check(session.State.Node == 11 && session.State.Breeze == 60 && session.State.Sunshards == 90,
              "Azure route hits Breeze with scaled shards");
    }

    private static void SimulatePacing()
    {
        const int runs = 1000;
        Console.WriteLine("Earn 4,880 shards beyond the initial 120. Mean over seeds 0..999.");
        Console.WriteLine("Start full, fixed route and power, perfect recall, four persistent rivals per run.");
        Console.WriteLine("Only wait for regeneration when unable to launch. Gross Breeze excludes refunds.");
        foreach (var lane in new[] { Current.Gold, Current.Azure })
        foreach (int power in new[] { 1, 2, 5 })
        {
            int launches = 0, waits = 0, uninterrupted = 0;
            for (int seed = 0; seed < runs; ++seed)
            {
                var game = new GameSession(new Profile(), new Random(seed), new PvPManager(new Rivals(seed + runs)));
                int ticks = 0;
                for (int turn = 0; game.State.Sunshards < 5000; ++turn)
                {
                    Check(turn < 150 && game.Phase == Phase.Idle, "Pacing simulation makes progress");
                    int missing = Math.Max(0, power - game.State.Breeze);
                    ticks += missing;
                    long now = ticks * EconomyManager.TickSeconds;
                    Check(game.Launch(lane, power, now), "Pacing launch");
                    ++launches;
                    game.Tick(2, now);
                    if (game.Phase == Phase.Gust) Check(game.Resolve(0), "Simulated gust");
                    if (game.Phase == Phase.Memorize)
                    {
                        int slot = game.Target.CargoSlot;
                        game.Tick(2, now);
                        Check(game.Resolve(slot), "Simulated salvage");
                    }
                    Check(game.State.IsValid(), "Valid profile throughout simulation");
                }
                waits += ticks;
                if (ticks == 0) ++uninterrupted;
            }
            double mean = (double)launches / runs;
            Console.WriteLine(FormattableString.Invariant(
                $"{lane,-5} x{power}: {mean:F1} launches, {mean * power:F1} gross Breeze, {waits * 5.0 / runs:F1} wait minutes, {100.0 * uninterrupted / runs:F1}% no wait"));
        }
    }
}
