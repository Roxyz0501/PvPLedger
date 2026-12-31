# Validation — 1.0.0.0 public preview

2026-10-18, Windows x64, .NET SDK 10.0.401, Dalamud.NET.Sdk 15.0.0.

## Measured offline checks

- Release build: zero warnings, zero errors.
- 5,829 passing core, history, CSV, privacy, Discord mock, localization, glyph and isolated production-ImGui checks.
- Randomized 2,000-case Battle High inference replay: approximately 15 ms total on the development host, including allocations and test setup. This is not a game FPS or in-game latency measurement.
- History first page: 25 summary file reads, about 8.7 KB. 500 unchanged accesses: zero additional file reads, writes or bytes transferred. Concurrent requests for a second page: 25 total reads (not per caller). Detail selection: one bounded file read. Navigation: zero writes.
- 60 synthetic match saves: 120 atomic document writes, two per match. One summary and one detail are appended per match; existing matches are not rewritten. Retention only removes expired/excess records after successful saves.
- Tests verify three result layouts, local-player filtering, short/invalid result rejection, duplicate end/result suppression, official-score correction, event cap, assist ambiguity/saturation, character separation, retention expiry, durable notification claims across restart, formula-safe UTF-8 CSV and DPAPI roundtrip.
- Discord tests use a fake HTTP handler: success, HTTP 429 and uncertain failure; one request per invocation, no retries, no opponent names, no mentions. No real webhook was called during development.
- All seven dictionaries have matching nonempty keys; language priority and normalization checked. Every static UI glyph and range symbol is present in all four host Noto CJK faces.
- Actual plugin Draw / settings / language code rendered using native ImGui in an isolated test process, for all seven languages. Japanese history/overlay and German settings inspected visually. Rendering and tab navigation caused no history I/O or configuration saves.
- Installed game build read as `2026.10.06.0000.0000`. All three result hook signatures matched exactly once in the installed executable. This only verifies signature uniqueness, not native callback semantics or packet offsets in a match.
- Canonical `StandardPluginTabs.cs` SHA-256 matches the workspace template byte-for-byte: `062372ECBF0030427BCDFE471592C6691CE3A3D3F8835A7438EA95C7763B25E9`.
- NuGet vulnerable-package query returned no vulnerable dependencies. No additional runtime NuGet package is bundled.

## Design bounds (not in-game performance measurements)

| Operation | Target/bound |
| --- | --- |
| Outside PvP, windows closed | No game-table scans, network or history I/O |
| Active Frontline | At most 4 one-byte Battle High reads/second; infer only on changes |
| Live event | One local state update; at most 16 deduplication comparisons |
| Overlay frame | At most 5 feed rows; no I/O |
| History page | At most 25 summaries, each <=4 KiB; four-page cache |
| Detail | One file <=1 MiB, <=4,096 events; draw 50/page |
| Match end | Two atomic files; optional one Discord POST, no retry |
| Local retention | 1,000 matches, 365 days, 128 MiB per character |
| Config editing | Changed values only, 60-second schedule plus logout/unload flush |

Directory metadata is enumerated for a character's first history request and after invalidation/expiry; match bodies are not loaded for listing. Retention enumeration runs only after match saves. Explicit exports are outside automatic retention. CSV page exports intentionally limit output to 25 matches rather than silently reading all history.

## Still requires live acceptance

- One actual match each in Crystalline Conflict, Frontline and Rival Wings; compare final K/D/A and outcome to the game scoreboard.
- Validate log-message source/target attribution and compare observed KO/death feed, including anonymous opponent display, pets, environmental deaths and chat filters.
- Validate Frontline's Battle High offset against the visible gauge at 0, intermediate values and 100. Test multiple simultaneous KOs/assists, delayed KO logs and late joins. Estimates must remain marked `~` and never replace official assists.
- Verify duty start, end, immediate exit, disconnect, reconnect, reload mid-match and custom rematch events. Spectator recording is unsupported.
- Verify drag/click-through, DPI, font atlas, toggling seven languages, persistence across reload and character switching inside the game.
- With a user-configured webhook, confirm a single real result post and delivery status. Do not share its URL in issues.

These open items are disclosed in the README, manifest and release notes. This is a public preview, not a claim of completed live game validation.


## 2026-10-22 persistence revision (1.0.0.1)

Synthetic directories only; no production data migration or installed-DLL replacement. Full suite: 6,247 checks. Release: zero warnings/errors.

| Measured operation | Result |
| --- | --- |
| 10 unchanged config periods | 0 writes |
| 100 edits in one period | 1 commit |
| Change then revert | 0 writes |
| 12 concurrent config flushes | 1 commit |
| Injected pre-commit failure | 3 attempts then stopped; primary/backups unchanged |
| Config suite including failure injection | 11 successful commits; 3,232 logical bytes written to temporary files |
| Two synthetic matches spanning UTC dates | 4 writes, 1,624 logical bytes |
| Duplicate after restart | 0 writes |
| Missing-summary recovery | 1 summary write; second recovery 0 |
| Metadata inventory including CSV and legacy | 7 files, 2,793 logical bytes, 2 locations |
| Actual mocked-plugin logout | 1 config commit + 2 match-file writes |
| Duplicate logout | 0 writes |
| Actual mocked-plugin Dispose | 1 config commit + 2 match-file writes |
| After Dispose returned (150 ms observation) | 0 additional writes; owned tasks joined |
| Lifecycle match payloads | 1,468 logical bytes |

Tests also cover three valid backups, recovery of a corrupt primary without promoting corruption, retaining changes made during a commit, pending-journal replay, mixed legacy/date access without migration, all seven UI languages/glyphs, canonical HistoryFiles rendering and zero history I/O over 200 unchanged frames. Directory metadata is not counted as payload reads. Counts/bytes are logical application I/O, not SSD physical writes or endurance estimates.

Canonical StandardHistoryFilesTab.cs SHA-256: `5BD56A3F0CD79F58CD673282C353E44782F4B4522AD93D46910CEE81A4DCDC8E`; copied unchanged. Shared specifications and templates were not edited. Settings are intentionally excluded from history-file totals, as required by the shared specification.

Boundaries: one active match, 16 queued matches, at most one overflow snapshot before capture pauses; three failed writes pause capture and the remaining queue waits for manual retry. No ongoing retry timer. Logout waits for the serial queue (an in-flight HTTP request has its existing 10-second timeout); Dispose cancels HTTP then waits for disk work. A hung storage device can delay shutdown; tasks are not abandoned behind a timeout. Persisting a recovery journal also fails if storage is unavailable. Forced process termination cannot guarantee flushing an in-memory match or unsaved settings. Actual game callbacks, rendering, gauge reads and live Discord delivery remain unverified.

Additional focused run after hardening malformed-version validation: 25 persistence checks passed, including invalid Version type plus corrupt newest backup, with fallback to the next valid generation.

## 2026-11-23 common information integration

External plugin dependencies: zero (no IPC subscribers or runtime plugin requirements). Both canonical sources copied byte-for-byte. Empty dependency array passes null drawInfo; no InstalledPlugins read or installer action is reachable. Existing tabs retained. Plugin Release build: zero warnings/errors. Live game behavior remains unverified.

## 2026-12-12 — PvP Ledger 1.0.0.3

On Windows x64, .NET SDK 10.0.401, Release, tiered compilation disabled, the same offline runner compared the verified 1.0.0.2 release DLL with the optimized implementation before the version bump. Run `dotnet run --project Tests -c Release -- artifacts/fresh-measurement . --perf` in a fresh output directory with DOTNET_TieredCompilation=0. Medians of seven batches after warmup, measured using Stopwatch and current-thread managed allocation counters. Times include host and disk variability. The comparison used equal-length directory paths, synthetic data and no production profile. The benchmarks do not estimate game FPS or physical SSD writes.

| Operation (iterations per batch) | 1.0.0.2 | 1.0.0.3 |
| --- | ---: | ---: |
| Idle Update and closed Draw (500,000) | 94.7 ns, 0 B | 57.8 ns, 0 B |
| Live three-row overlay, ImGui frame, 1440 × 900 (3,000) | 5.415 µs, 56 B | 4.910 µs, 0 B |
| 24 gauge observations, 4–96, 0–12 KOs, including a new estimator (1,000) | 32.853 µs, 40,752 B | 0.055 µs, 48 B |
| Startup recovery scan of 250 complete matches (3) | 1.037 ms, 420,800 B | 0.696 ms, 239,208 B |
| Unchanged cached page (5,000) | 153.2 ns, 304 B | 60.5 ns, 0 B |
| Durable match save plus updated page (1) | 94.76 ms, 661,280 B | 87.68 ms, 307,832 B |

The range table uses 26 × 101 pairs of signed bytes, built once. Steady-state times exclude initial table construction. Overlay timings varied between trials, including a trial with a slower new frame. Both versions produced 452 vertices in the three-row case. Byte-identical rendered bitmaps were confirmed for the live three-row, five-row, switched-language and expired-feed/capped-gauge cases against the published DLL. Durable save latency varied widely under concurrent disk load. The reproducible improvements are allocations and fewer payload reads.

The fixture contains 250 matches across ten UTC start dates. Both versions read 25 summaries (7,875 B) on cold open. After eight new matches including warmup, additional first-page reads fell from 200 (63,000 B) to zero. Both wrote 16 files (6,976 logical bytes), retaining both forced flushes per match. Targets are zero payload reads on unchanged first-page prepends, zero I/O on a cached open, and at most 25 reads on a missing or invalidated page. Unchanged opens (500), navigation and twelve concurrent requests for the same second page produced zero writes, with 25 summary reads total for the second page. Detail required one read. Recovery of complete histories had zero payload reads or writes in both versions. Metadata enumeration is separate. There is no network activity for these operations.

First-page reuse requires the same character, an unexpired complete page and unchanged path, size, timestamp and order of every retained row. External changes preserving all metadata can remain cached until the original five-minute expiry. Late inserts, repaired rows and changed metadata fall back to page reads. The four-page cap, 1,000 matches, 365 days, 128 MiB retention limits, delivery claims and persistence protocol remain in place. Pending results and completions bypass the 250 ms idle check.

The final full Release rebuild had zero warnings and errors. All 9,017 offline checks passed, including independent enumeration of assist possibilities (gauge 0–100, KO 0–26), duplicate and stale queued results, one durable notification claim under 12 simultaneous attempts, no retry of uncertain delivery, corrupt orphan isolation, capacity pruning, logout and shutdown. The SDK's native SQLite DLL is excluded from managed references in the test runner only. Shared templates, all three embedded standard tab files and their call sites were left untouched. Actual matches, GPU/frame rate, live game callbacks and live Discord delivery remain unverified. Native readers retain their existing game version restriction.

## 1.0.0.4 — Command reference and bilingual installer listing

The Release rebuild completed with zero warnings and errors. The complete offline suite passed 9,185 checks. The UI subset can be run with `dotnet run --project Tests -c Release -- artifacts/ui-check . --ui-only` using a fresh output directory.

The real registered handler for `/pvpledger` opened the main window. The headless ImGui test clicked the language selector for Japanese, English, German, French, Korean, Simplified Chinese and Traditional Chinese. It checked the localized title, rendered command description and registered help in each language. History and History files preceded Settings, Commands, Language settings and Support. There are no external plugin dependencies. Each table contained one command row with three columns (command, description, copy). Clicking the copy icon wrote exactly `/pvpledger` to a test callback without changing the system clipboard. No history payload reads or writes occurred during tab navigation. The existing configuration, history, match and mock webhook checks passed.

The three common C# sources matched the canonical files byte for byte. The seven-file ZIP matched the Release output, including the PNG and license notices. The parsed source and ZIP manifests agreed on identity, version and both Japanese/English listing fields. This was an offline check. No game client, live match or Discord endpoint was used. Native readers retain the existing game build restriction.
