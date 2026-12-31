# Publication state

## 2026-10-18 — PvP Ledger 1.0.0.0 public preview

- Published at the user's explicit request. New standalone plugin, author Roxyz0501, MIT, Dalamud API 15.
- Repository: https://github.com/Roxyz0501/PvPLedger
- Release: https://github.com/Roxyz0501/PvPLedger/releases/tag/v1.0.0.0
- ZIP: https://github.com/Roxyz0501/PvPLedger/releases/download/v1.0.0.0/PvPLedger-1.0.0.0.zip
- Source/tag commit: `9c42ab6f33892c6e4fc20b7c0f5e168aec5e25fa`.
- ZIP SHA-256: `0FC8FA5B00466141750F81600E351BCAAF3365B540158DCD03DCCC02997EFB26` (57,223 bytes, seven allowlisted entries).
- Compact click-through K/D overlay and personal event feed, official final K/D/A, optional Frontline Battle High assist ranges, per-character bounded history, page/event CSV export and opt-in Discord results. Webhook URL encrypted with Windows DPAPI; no real webhook invoked during development.
- Clean Release: zero warnings/errors. 5,829 offline checks passed, including production ImGui rendering, seven-language glyphs, inference, CSV, cache/read counts, notification deduplication and mock HTTP responses. All three native result signatures uniquely matched the installed executable.
- Actual match events, result/gauge offsets, game rendering/DPI and live Discord delivery remain unverified. Public preview limitation is explicit in manifest, README and release notes. Native readers are restricted to game build `2026.10.06.0000.0000`.
- Anonymous repository and PNG icon returned HTTP 200; public ZIP download matched the verified hash. Canonical tab source matched byte-for-byte. Attribution includes wrath16/PvpStats packet layouts, hook signatures and Battle High offset with original MIT license.
- Source/index publication uses the connected GitHub integration; CLI used for unsupported repository creation and Release/asset operations. Existing shared-index entries preserved.
- Final metadata commit: `08b5b7bd561b2c433aef96a7559f417644fbfb92`. Anonymous normal main URL and commit-pinned index now both return HTTP 200 with 11 entries and PvPLedger 1.0.0.0; all ten pre-existing entries preserved.

- Shared index registration: `82a763d9cb392c87e4ddfa6001ace10e8296b771`. Connector and anonymous commit-pinned URL verified 11 entries; all ten existing entries unchanged. Normal main URL initially returned cached 10 entries.


## 2026-10-22 — 1.0.0.1 published

- Persistence fixes published under the existing publication authorization. Release: https://github.com/Roxyz0501/PvPLedger/releases/tag/v1.0.0.1
- ZIP: `PvPLedger-1.0.0.1.zip`, 68,762 bytes; SHA-256 `9BC24025CEC395457E113F553A7B2A9AFA44C58FFF51D4337EC5F9B409AE59BB`.
- Full suite: 6,247 checks; additional focused persistence run: 25 checks. Release build: zero warnings/errors. Both canonical tab sources match byte-for-byte.
- Settings: changed-only 60-second schedule, exit/logout flush, three valid backups and corruption recovery. History remains per-match, with UTC date directories and legacy read compatibility. Existing retention limits unchanged. Common history-file tab and background-task cleanup added.
- No production data migration or installed-DLL replacement. Actual in-game behavior and live Discord delivery remain unverified.

- Source/tag commit: `0df0cd34a68eaf6fd8949327079a795789dd3a8a`. Shared-index commit: `6f77cfb83cc8b5e74b2d548f2d7d14323ba12739`.
- Anonymous repository, PNG icon and release ZIP returned HTTP 200. Downloaded ZIP matched the recorded SHA-256. Both normal main and commit-pinned indexes returned HTTP 200 with PvPLedger 1.0.0.1 and 13 entries; the other 12 entries were verified unchanged.

## 2026-11-23 — 1.0.0.2 published

- Common StandardPluginInfo and StandardPluginTabs copied byte-for-byte. External plugin dependencies: zero; null drawInfo hides the tab entirely. Existing tabs preserved.
- Release: https://github.com/Roxyz0501/PvPLedger/releases/tag/v1.0.0.2
- Source: 71acc0face77af88f7fa59715a91d6b27a581267. Index: 219c5703dd1d51b0363e5fb0967cc00c77bf41cd. Concurrent index changes preserved by refetching after conflicts.
- ZIP SHA256: 83798293A8BB53A9B1C2FF944B3C26F222B738EDF11EA078549BC6D4E7EF4204. Anonymous repository, ZIP and pinned index returned HTTP 200; ZIP hash/version verified.
- Plugin Release build: zero warnings/errors. 6,249 checks passed; test harness emitted MSB3246 from its SDK wildcard reference. Live game remains unverified.

## 2026-12-12 — PvP Ledger 1.0.0.3

- [Release](https://github.com/Roxyz0501/PvPLedger/releases/tag/v1.0.0.3) and [ZIP](https://github.com/Roxyz0501/PvPLedger/releases/download/v1.0.0.3/PvPLedger-1.0.0.3.zip). Source and tag `174345ab6c96d2642c057c2e5d0f4826af837a3f`. Shared index commit `f274746302288250a2fa51210c4e28abfeb9e121` changed only PvPLedger. All 18 other entries were preserved.
- ZIP 75,552 bytes, SHA-256 `7793da8936c07b8463417bd83798d0ff83feb746b32d325a53de12f6e022b6b7`. Anonymous repository, PNG, release, ZIP and pinned index returned HTTP 200. Public ZIP was byte-identical to the inspected seven-file package. Manifest and release version 1.0.0.3, Dalamud API 15.
- Compared with 1.0.0.2 in the same offline harness, idle Update plus closed Draw fell from 94.7 to 57.8 ns. Managed allocations per 24 Battle High updates including a new estimator went from 40,752 to 48 bytes. A stable three-row overlay went from 56 to 0 bytes per frame. Four rendered cases matched byte for byte. Eight new matches after a 250-match cold load required 0 instead of 200 additional summary reads. Both versions wrote 16 files and 6,976 logical bytes. Conditions and limitations are in VALIDATION.md.
- Full Release build had no warnings or errors. 9,017 checks passed. Templates, three copied shared sources, shared call sites, settings persistence, native readers and webhook protocol were unchanged. No production migration or installed DLL replacement. No live match, in-game FPS or real Discord test.
- The ordinary raw main index initially returned a cached 1.0.0.2. At 11:55 JST it returned HTTP 200 with 1.0.0.3 and the verified install, update and testing URLs.

## 2027-01-01 — PvP Ledger 1.0.0.4

- [Release](https://github.com/Roxyz0501/PvPLedger/releases/tag/v1.0.0.4) and [ZIP](https://github.com/Roxyz0501/PvPLedger/releases/download/v1.0.0.4/PvPLedger-1.0.0.4.zip). Source and tag `91eda63eea98272adcdb6470402ef5a6fc0d4a17`. The [shared index](https://github.com/Roxyz0501/DalamudPluginRepo/commit/c55059d195f28edfc557f068f80a84c17d15874d) changed only PvPLedger. All 24 other entries were preserved. Both ordinary main and commit-pinned raw URLs returned HTTP 200 with the correct install, update and testing links.
- Anonymous repository, release, PNG, tagged manifest and ZIP returned HTTP 200. The public ZIP matched the seven-file package (78,730 bytes, SHA-256 `215e2827808927f352134cd44ff1134fd570233dff159795db4dc606d68e2aa6`). The parsed Japanese and English Punchline and Description matched across the tagged source, ZIP and both indexes for PvPLedger 1.0.0.4, Dalamud API 15.
- StandardPluginCommands.cs, StandardPluginTabs.cs and StandardPluginInfo.cs matched the canonical templates byte for byte on disk and in the public tag. The real ImGui selector, localized command help, tab order and copy button passed in all seven languages. The only command is `/pvpledger`. No subcommand column or dependency tab was displayed. Release build had zero warnings and errors. All 9,185 offline checks passed. No live match, in-game client or real Discord test.
