using System.Text.Json;
using PvPLedger;
using static Program;

internal static class OptimizationChecks
{
    // Independent oracle: enumerate reachable KO sums and exact assist counts.
    public static void Estimates()
    {
        int[] kills = [4, 6, 8, 12, 16, 20], assists = [2, 3, 4, 6, 8, 10];
        HashSet<int> koSums = [0];
        for (int k = 0; k <= 26; ++k)
        {
            var possible = new List<int>[100];
            for (int n = 0; n < possible.Length; ++n) possible[n] = [];
            var totals = koSums;
            for (int a = 0; totals.Count != 0; ++a)
            {
                foreach (int sum in totals) possible[sum].Add(a);
                totals = (from p in totals from add in assists where p + add < 100 select p + add).ToHashSet();
            }
            var estimate = new BattleHighEstimate();
            for (int g = 0; g < 100; ++g)
            {
                estimate.Observe(g, k, false);
                int? min = possible[g].Count == 0 ? null : possible[g][0];
                int? max = possible[g].Count == 0 ? null : possible[g][^1];
                Check(!estimate.Unbounded && estimate.Minimum == min && estimate.Maximum == max, $"Range at {g} with {k} kills");
            }
            estimate.Observe(100, k, false);
            Check(estimate.Unbounded && estimate.Minimum == 0 && estimate.Maximum == null, "Capped");
            estimate.Observe(10, k, false);
            Check(estimate.Unbounded && estimate.Maximum == null, "Falling gauge has incomplete history");
            koSums = (from p in koSums from add in kills where p + add < 100 select p + add).ToHashSet();
        }
    }

    public static void History(string root, MatchRecord record, string owner)
    {
        var store = new HistoryStore(root);
        var start = record.Summary.Started;
        MatchRecord At(int minutes) => record with { Summary = record.Summary with
            { Id = Guid.NewGuid(), Started = start.AddMinutes(minutes), Ended = start.AddMinutes(minutes + 5) } };
        var first = At(0); var second = At(2); var late = At(1);
        store.Save(owner, first);
        var original = store.Page(owner, 0);
        int reads = store.Reads;
        store.Save(owner, second);
        var current = store.Page(owner, 0);
        Check(original.Rows.Length == 1 && original.Rows[0] == first.Summary, "Previously returned page is immutable");
        Check(current.Rows.SequenceEqual([second.Summary, first.Summary]) && store.Reads == reads, "Prepend reuses prior page");
        store.Save(owner, late);
        Check(store.Page(owner, 0).Rows.SequenceEqual([second.Summary, late.Summary, first.Summary]), "Late insert sorted");
        var firstPath = Directory.EnumerateFiles(root, $"*{first.Summary.Id:N}.summary.json", SearchOption.AllDirectories).Single();
        var changed = first.Summary with { Arena = "Externally updated arena" };
        File.WriteAllBytes(firstPath, JsonSerializer.SerializeToUtf8Bytes(changed));
        store.Save(owner, At(3));
        Check(store.Page(owner, 0).Rows[^1] == changed, "Metadata change reloads external update");
        File.WriteAllText(firstPath, "{bad");
        store.Save(owner, At(4));
        Check(store.Page(owner, 0).Rows.Length == 4, "Corrupt row omitted");
        File.WriteAllBytes(firstPath, JsonSerializer.SerializeToUtf8Bytes(first.Summary));
        store.Save(owner, At(5));
        Check(store.Page(owner, 0).Rows[^1] == first.Summary, "Repaired summary is visible");
        var marker = 0;
        Parallel.For(0, 12, i =>
        {
            if (store.ClaimDelivery(owner, first.Summary)) Interlocked.Increment(ref marker);
            store.Save(owner, first);
        });
        Check(marker == 1 && store.Writes == 13 && store.Page(owner, 0).Count == 6, "Concurrent duplicate results claim exactly once");
        store.DeliveryResult(owner, first.Summary, "SendUnknown");
        Check(!new HistoryStore(root).ClaimDelivery(owner, first.Summary), "Uncertain notification is never reclaimed");
        File.Delete(firstPath);
        store.Save(owner, At(6));
        Check(store.Page(owner, 0).Rows.All(s => s.Id != first.Summary.Id), "Deleted row removed from cache");
        var oldest = Directory.EnumerateFiles(root, $"*{late.Summary.Id:N}.match.json", SearchOption.AllDirectories).Single();
        // Only synthetic metadata is needed to exercise the byte threshold.
        using (var file = File.OpenWrite(oldest)) file.SetLength(HistoryStore.MaxBytes);
        store.Save(owner, At(7));
        Check(!File.Exists(oldest) && store.Page(owner, 0).Count == 6, "Retention includes body lengths from enumeration");
        Check(!new HistoryStore(root).ClaimDelivery(owner, first.Summary), "Unrelated retention leaves delivery marker intact");
    }
}
