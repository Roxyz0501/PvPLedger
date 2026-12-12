using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using PvPLedger;
using static UiChecks;

// Opt-in offline measurements. Use a fresh output directory for each run.
internal static class Performance
{
    private static void Measure(string name, int count, Action step)
    {
        for (int i = 0; i < Math.Min(count, 1000); ++i) step();
        double[] times = new double[7], allocations = new double[7];
        for (int n = 0; n < times.Length; ++n)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < count; ++i) step();
            times[n] = Stopwatch.GetElapsedTime(start).TotalNanoseconds / count;
            allocations[n] = (GC.GetAllocatedBytesForCurrentThread() - before) / (double)count;
        }
        Array.Sort(times); Array.Sort(allocations);
        Console.WriteLine($"{name} (n={count}): {times[3]:F1} ns/op, {allocations[3]:F1} managed B/op");
    }

    internal static unsafe void Run(string root, bool cpuOnly)
    {
        if (Directory.EnumerateFileSystemEntries(root).Any()) throw new IOException("Use a fresh directory");
        UiStub.Directory = Path.Combine(root, "ui");
        var now = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero).AddHours(12);
        var owner = HistoryStore.OwnerKey(123);
        var session = new MatchSession(now.AddMinutes(-4), Mode.Frontline, "Arena", "Self", owner, 123, 1, false);
        session.Add(now.AddSeconds(-4), EventKind.Kill, "First Opponent");
        session.Add(now.AddSeconds(-3), EventKind.Death, "Second Opponent");
        session.Add(now.AddSeconds(-2), EventKind.Kill, "Third Opponent");
        session.Estimate.Observe(36, 2, false);
        var record = session.Snapshot(now);
        ImGui.CreateContext();
        var io = ImGui.GetIO(); io.DisplaySize = new(1440, 900); io.DeltaTime = 1f / 60;
        using (var plugin = new Plugin(Stub<IDalamudPluginInterface>(), Stub<ICommandManager>(), Stub<IClientState>(), Stub<IPlayerState>(),
            Stub<IDutyState>(), Stub<IDataManager>(), Stub<IFramework>(), Stub<IChatGui>(), Stub<IGameInteropProvider>(), Stub<IPluginLog>()))
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var update = typeof(Plugin).GetMethod("Update", instance)!.CreateDelegate<Action<IFramework>>(plugin);
            var draw = typeof(Plugin).GetMethod("Draw", instance)!.CreateDelegate<Action>(plugin);
            Measure("idle Update + closed Draw", 500000, () => { update(null!); draw(); });
            io.Fonts.Build();
            Measure("live three-row overlay incl. ImGui frame", 3000, () =>
            {
                ImGui.NewFrame();
                Overlay.Draw(UiStub.Config, session, null, false, now);
                ImGui.Render();
            });
            Program.Check(ImGui.GetDrawData().TotalVtxCount > 0, "Live overlay rendered");
            Console.WriteLine($"Live vertices: {ImGui.GetDrawData().TotalVtxCount}");
            var textures = new Dictionary<ulong, (nint,int,int)>();
            for (int i = 0; i < io.Fonts.Textures.Size; ++i)
            {
                byte* pixels; int w = 0, h = 0, bpp = 0;
                io.Fonts.GetTexDataAsRGBA32(i, &pixels, &w, &h, &bpp);
                var id = (ulong)i + 1;
                io.Fonts.SetTexID(i, new ImTextureID(id)); textures[id] = ((nint)pixels, w, h);
            }
            void Capture(string label, DateTimeOffset time)
            {
                for (int frame = 0; frame < 3; ++frame)
                {
                    ImGui.NewFrame();
                    Overlay.Draw(UiStub.Config, session, null, false, time);
                    ImGui.Render();
                }
                Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(root, label + ".bmp"));
            }
            Capture("live", now);
            UiStub.Config.FeedRows = 5;
            session.Add(now, EventKind.Death, "");
            session.Add(now, EventKind.Kill, "A very long opponent name");
            Capture("expanded", now);
            UiStub.Config.Language = "en";
            Capture("translated", now);
            session.Estimate.Observe(100, 3, false);
            Capture("expired", now.AddSeconds(15));
        }
        ImGui.DestroyContext(); foreach (var pin in UiStub.Pins) pin.Free();

        var gauge = new BattleHighEstimate();
        Measure("Battle High 4 to 96, 0 to 12 kills", 1000, () =>
        {
            for (int i = 1; i <= 24; ++i) gauge.Observe(4 * i, i / 2, false);
            gauge = new BattleHighEstimate();
        });
        if (cpuOnly) return;
        var path = Path.Combine(root, "history");
        for (var i = 1; i <= 250; ++i)
        {
            var started = now.AddDays(-(i - 1) / 25 - 1).AddSeconds(i);
            var dir = Path.Combine(path, owner, started.ToString("yyyy-MM-dd"));
            Directory.CreateDirectory(dir);
            var summary = record.Summary with { Id = Guid.NewGuid(), Started = started, Ended = started.AddMinutes(4) };
            var stem = Path.Combine(dir, $"{started:yyyyMMddTHHmmssfff}-{summary.Id:N}");
            File.WriteAllBytes(stem + ".match.json", JsonSerializer.SerializeToUtf8Bytes(record with { Summary = summary }));
            File.WriteAllBytes(stem + ".summary.json", JsonSerializer.SerializeToUtf8Bytes(summary));
        }
        var store = new HistoryStore(path);
        Measure("recovery 250 complete matches", 3, store.RecoverInterruptedSaves);
        Console.WriteLine($"Recovery: reads {store.Reads}, writes {store.Writes}");
        var first = store.Page(owner, 0);
        Program.Check(first.Count == 250, "History fixture");
        Console.WriteLine($"First page: {store.Reads} reads, {store.ReadBytes} B");
        Measure("cached page", 5000, () => store.Page(owner, 0));
        int seq = 0;
        Measure("durable save + updated page", 1, () =>
        {
            var summary = record.Summary with { Id = Guid.NewGuid(), Started = now.AddSeconds(++seq) };
            store.Save(owner, record with { Summary = summary });
            var updated = store.Page(owner, 0);
            Program.Check(updated.Rows[0].Id == summary.Id && updated.Count == 250 + seq, "Latest match visible");
        });
        Console.WriteLine($"After {seq} saves: {store.Reads} total reads, {store.ReadBytes} B, {store.Writes} writes, {store.WrittenBytes} B");
    }
}
