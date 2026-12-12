using System.IO.Enumeration;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;

namespace PvPLedger;

// All public I/O methods are called by background workers; never by Draw.
public sealed class HistoryStore(string root)
{
    public const int PageSize = 25, MaxMatches = 1000, MaxRecordBytes = 1_048_576;
    public const long MaxBytes = 128 * 1024 * 1024;
    private readonly object gate = new();
    private readonly Dictionary<(string Owner, int Page), MatchSummary[]> pages = [];
    private readonly Queue<(string Owner, int Page)> pageOrder = [];
    private string? inventoryOwner;
    private readonly record struct SummaryFile(string Path, long Length, long Modified);
    private SummaryFile[] inventory = [];
    private DateTimeOffset cachedAt;
    public int Revision { get; private set; }
    public int Reads { get; private set; }
    public int Writes { get; private set; }
    public long ReadBytes { get; private set; }
    public long WrittenBytes { get; private set; }
    public static string OwnerKey(ulong contentId) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("PvPLedger/v1/" + contentId)))[..24];
    private string OwnerPath(string owner)
    {
        if (owner.Length != 24 || owner.Any(c => !Uri.IsHexDigit(c))) throw new ArgumentException("Invalid owner key");
        return Path.Combine(root, owner);
    }
    private static string Stem(MatchSummary s) => $"{s.Started.UtcDateTime:yyyyMMddTHHmmssfff}-{s.Id:N}";
    private string MatchStem(string owner, MatchSummary summary)
    {
        var dir = OwnerPath(owner);
        var legacy = Path.Combine(dir, Stem(summary));
        if (File.Exists(legacy + ".summary.json") || File.Exists(legacy + ".match.json") || File.Exists(legacy + ".delivery")) return legacy;
        return Path.Combine(dir, summary.Started.UtcDateTime.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), Stem(summary));
    }
    // Windows directory enumeration already returns sizes and timestamps. Avoid
    // reopening every match and summary for metadata on each retention pass.
    private static IEnumerable<SummaryFile> Scan(string dir, Dictionary<string, long>? bodies = null,
        List<string>? pending = null)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint };
        var files = new FileSystemEnumerable<SummaryFile>(dir,
            (ref FileSystemEntry entry) => new(entry.ToFullPath(), entry.Length, entry.LastWriteTimeUtc.UtcTicks), options)
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) =>
            {
                if (entry.IsDirectory) return false;
                if (entry.FileName.EndsWith(".summary.json", StringComparison.OrdinalIgnoreCase)) return true;
                if (bodies != null && entry.FileName.EndsWith(".match.json", StringComparison.OrdinalIgnoreCase))
                    bodies[Path.Join(entry.Directory, entry.FileName[..^11])] = entry.Length;
                else if (pending != null && entry.FileName.EndsWith(".pending.json", StringComparison.Ordinal))
                    pending.Add(entry.ToFullPath());
                return false;
            }
        };
        return files;
    }
    private static IEnumerable<SummaryFile> Summaries(string dir, Dictionary<string, long>? bodies = null) =>
        Scan(dir, bodies).OrderByDescending(f => Path.GetFileName(f.Path), StringComparer.Ordinal);

    private void Atomic(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None)) { file.Write(bytes); file.Flush(true); }
        File.Move(temp, path, true); Writes++; WrittenBytes += bytes.Length;
    }
    private T Read<T>(string path, int limit)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length > limit) throw new InvalidDataException("History file exceeds limit");
        Reads++; ReadBytes += file.Length;
        return JsonSerializer.Deserialize<T>(file) ?? throw new InvalidDataException("Invalid history");
    }
    // Exceptional exit journal: one bounded match per file, no whole-history snapshot.
    public void PreservePending(string owner, MatchRecord record)
    {
        lock (gate)
        {
            var stem = MatchStem(owner, record.Summary);
            if (File.Exists(stem + ".summary.json") || File.Exists(stem + ".pending.json")) return;
            var bytes = JsonSerializer.SerializeToUtf8Bytes(record);
            if (bytes.Length > MaxRecordBytes) throw new InvalidDataException();
            Atomic(stem + ".pending.json", bytes);
        }
    }
    public void RecoverInterruptedSaves()
    {
        lock (gate)
        {
            if (!Directory.Exists(root)) return;
            foreach (var ownerDir in Directory.EnumerateDirectories(root))
            {
                var owner = Path.GetFileName(ownerDir);
                if (owner.Length != 24 || owner.Any(c => !Uri.IsHexDigit(c))) continue;
                // Pair the files in memory, regardless of enumeration order. Only
                // incomplete pairs and explicit journals need further disk access.
                var bodies = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                var pending = new List<string>();
                var summaries = Scan(ownerDir, bodies, pending).ToArray();
                var stems = bodies.GetAlternateLookup<ReadOnlySpan<char>>();
                foreach (var summary in summaries) stems.Remove(summary.Path.AsSpan()[..^13]);
                foreach (var stem in bodies.Keys)
                {
                    if (!File.Exists(stem + ".summary.json") && Recoverable(stem + ".match.json", stem) is { } record)
                        Atomic(stem + ".summary.json", JsonSerializer.SerializeToUtf8Bytes(record.Summary));
                }
                foreach (var file in pending)
                {
                    if (Recoverable(file, file[..^13]) is not { } record) continue;
                    Save(owner, record);
                    File.Delete(file);
                }
            }
            inventoryOwner = null; pages.Clear(); pageOrder.Clear(); Revision++;
        }
    }
    private MatchRecord? Recoverable(string file, string stem)
    {
        try
        {
            var record = Read<MatchRecord>(file, MaxRecordBytes);
            return record is { Schema: 1, Summary: not null, Events.Length: <= MatchSession.MaxEvents } &&
                Path.GetFileName(stem) == Stem(record.Summary) ? record : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException) { return null; }
    }

    public void Save(string owner, MatchRecord record)
    {
        lock (gate)
        {
            var dir = OwnerPath(owner); var stem = MatchStem(owner, record.Summary);
            if (File.Exists(stem + ".summary.json")) return; // idempotent same snapshot retry.
            var bytes = JsonSerializer.SerializeToUtf8Bytes(record);
            if (bytes.Length > MaxRecordBytes) throw new InvalidDataException("Match exceeds history limit");
            Atomic(stem + ".match.json", bytes);
            Atomic(stem + ".summary.json", JsonSerializer.SerializeToUtf8Bytes(record.Summary));
            Revision++;
            try
            {
                var retained = Prune(dir);
                UpdateInventory(owner, retained, stem + ".summary.json", record.Summary);
            }
            catch
            {
                // The summary has committed even if metadata enumeration fails.
                inventoryOwner = null; pages.Clear(); pageOrder.Clear();
                throw;
            }
        }
    }

    private SummaryFile[] Prune(string dir)
    {
        var bodies = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var files = Summaries(dir, bodies).ToArray();
        long bytes = 0;
        var cutoff = DateTimeOffset.UtcNow.AddDays(-365).ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
        int kept = 0;
        var lengths = bodies.GetAlternateLookup<ReadOnlySpan<char>>();
        foreach (var file in files)
        {
            var name = Path.GetFileName(file.Path.AsSpan());
            if (name.Length < 8 + 13) continue;
            lengths.TryGetValue(file.Path.AsSpan()[..^13], out long bodyBytes);
            bytes += file.Length + bodyBytes;
            if (kept < MaxMatches && bytes <= MaxBytes && name[..8].SequenceCompareTo(cutoff) >= 0)
            {
                files[kept++] = file;
                continue;
            }
            var stem = file.Path[..^13];
            File.Delete(file.Path); File.Delete(stem + ".match.json"); File.Delete(stem + ".delivery");
        }
        return kept == files.Length ? files : files[..kept];
    }

    private void UpdateInventory(string owner, SummaryFile[] retained, string path, MatchSummary saved)
    {
        var now = DateTimeOffset.UtcNow;
        var key = (owner, 0);
        int carry = Math.Min(PageSize, retained.Length) - 1;
        MatchSummary[]? updated = null;
        // Carry over a complete, unexpired first page only for a normal prepend.
        // Late inserts, missing/corrupt rows and external changes use the disk path.
        if (inventoryOwner == owner && now >= cachedAt && now - cachedAt < TimeSpan.FromMinutes(5) &&
            carry >= 0 && retained[0].Path == path && pages.TryGetValue(key, out var first) &&
            first.Length == Math.Min(PageSize, inventory.Length) && first.Length >= carry &&
            retained.AsSpan(1, carry).SequenceEqual(inventory.AsSpan(0, carry)))
        {
            updated = new MatchSummary[carry + 1];
            updated[0] = saved;
            Array.Copy(first, 0, updated, 1, carry);
        }

        inventory = retained; inventoryOwner = owner;
        pages.Clear(); pageOrder.Clear();
        if (updated == null) cachedAt = now;
        else { pages.Add(key, updated); pageOrder.Enqueue(key); } // Keep the original expiry.
    }
    public (MatchSummary[] Rows, int Count, int Revision) Page(string owner, int page)
    {
        lock (gate)
        {
            var now = DateTimeOffset.UtcNow;
            if (inventoryOwner != owner || now < cachedAt || now - cachedAt >= TimeSpan.FromMinutes(5))
            {
                var dir = OwnerPath(owner);
                inventory = Directory.Exists(dir) ? Summaries(dir).Take(MaxMatches).ToArray() : [];
                inventoryOwner = owner; cachedAt = now; pages.Clear(); pageOrder.Clear();
            }
            page = Math.Max(0, page); var key = (owner, page);
            if (!pages.TryGetValue(key, out var rows))
            {
                var items = new List<MatchSummary>();
                foreach (var file in inventory.Skip(page * PageSize).Take(PageSize))
                {
                    // A corrupt entry cannot prevent access to other matches.
                    try { items.Add(Read<MatchSummary>(file.Path, 4096)); }
                    catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException) { }
                }
                rows = items.ToArray();
                if (pages.Count == 4) pages.Remove(pageOrder.Dequeue());
                pages.Add(key, rows); pageOrder.Enqueue(key);
            }
            return (rows, inventory.Length, Revision);
        }
    }
    public MatchRecord Detail(string owner, MatchSummary summary)
    {
        lock (gate)
        {
            var record = Read<MatchRecord>(MatchStem(owner, summary) + ".match.json", MaxRecordBytes);
            if (record.Schema != 1 || record.Summary.Id != summary.Id || record.Events.Length > MatchSession.MaxEvents) throw new InvalidDataException("Unsupported history");
            return record;
        }
    }
    public string Export(string owner, MatchSummary[] summaries, MatchRecord? detail)
    {
        lock (gate)
        {
            var dir = Path.Combine(OwnerPath(owner), "exports"); Directory.CreateDirectory(dir);
            // No silent overwrite and no automatic deletion of explicit exports.
            var path = Path.Combine(dir, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.csv");
            var csv = detail == null ? CsvExport.SummaryHeader + string.Concat(summaries.Take(PageSize).Select(CsvExport.SummaryRow)) : CsvExport.Events(detail);
            using var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write), new UTF8Encoding(true)); writer.Write(csv);
            return path;
        }
    }
    // Claim is durably persisted BEFORE POST. Never retry unknown outcomes automatically.
    public bool ClaimDelivery(string owner, MatchSummary summary)
    {
        lock (gate)
        {
            var path = MatchStem(owner, summary) + ".delivery";
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            try
            {
                using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                file.Write("Attempted"u8); file.Flush(true); Writes++; WrittenBytes += 9; return true;
            }
            catch (IOException) when (File.Exists(path)) { return false; }
        }
    }
    public void DeliveryResult(string owner, MatchSummary summary, string result)
    { lock (gate) Atomic(MatchStem(owner, summary) + ".delivery", Encoding.UTF8.GetBytes(result)); }
}
