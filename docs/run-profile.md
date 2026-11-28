# Toolkit Run Profile

Commands: `show run profile`, `copy run profile`. The in-run PROFILE button opens Overview, Modifiers and History, with starting-tile topology, native styling, scrolling and copyable text. Observational only: no gameplay enforcement or extra RNG draws.

## Coverage
- Native finalized GAME ID, commander, difficulty, Toolkit version, seed origin, requested/prepared override, starting tiles and observed interventions.
- Configuration snapshots every 500 ms, with changes attributed by wave and evidence category. Active challenges, configured bans/pins, gameplay rules, QoL and corrective RNG status are distinct from observed interventions.
- Actual swarm removals, successful pins and reward rerolls are recorded separately from configuration; Commander, difficulty and owned Frontier skills are read from live native services at run start; saved Frontier data provides checkpoint confirmation.
- B1 balance identity is independent of Toolkit version. Nonstandard gameplay parameters are marked custom balance; visual-only settings do not change the identity. No balance changes.

## Persistence
Atomic sidecar `Progress.gd.tdtoolkit-profile.json`. Save requests are serviced after two stable observations of the native checkpoint; the native bytes and logical association must match before writing. Reload requires the same full logical checkpoint and seed. New runs reset history; missing or mismatched profiles are marked partial. The last profile remains in memory after run stop. Gameplay settings are not restored by the profile.

## Validation — 2026-11-27
- D397XA partial profile retained 17 entries including ban addition/removal across restart. F46F79 retained history while session-only bans/pins cleared.
- APRJ2U native Unicode clipboard verified without trailing NUL/invalid characters; starting tile attribution and identity header checked.
- BAZ1YP explicit encoded override matched finalized native identity and save; corrective existence-only consumption persisted, then restored on restart alongside all 35 profile entries. Positive neutral identity, tile and position matched predictions. Commit registration guard subsequently live-validated with no recurrence of the observed exception.
- AAAKCZ numeric request 12345 matched native root 0x3039, save and profile; invalid ABCDE rejected without replacing the pending request. Native generation also validated.
- User confirmed PROFILE native background styling after asset revision refresh.

## Results / Peek integration — 2026-11-28
The same PROFILE panel attaches to the active native GameOverView at the upper
right, including Peek, and returns to its gameplay anchor when play resumes.
No native results initialization hooks are used. The results view takes
precedence over the stale pause flag after forfeit. BBTO6A: user confirmed
button visibility, all three tabs and clipboard export; log confirmed active
results attachment with pause=True and visible=True. Dedicated victory-to-Endless
profile transition and ordinary defeat regression remain to be checked if needed.

## Limitations / next work
Polling can miss brief intermediate configuration changes. Exact checkpoint matching can lose history when native progress advances without matching sidecar persistence. Full feature-use attribution and exceptional recovery remain open. Not competitive verification. Headless tests cannot prove native hook coverage. No public release.

## Attempt archive, C1 and S1 — 2026-11-28

Each attempt has a unique ID, retained on save/resume and renewed on Retry even for the same GAME ID. Completed results are archived in SaveFolder/ToolkitRunArchive, with separate regular-victory and later Endless defeat milestones. Use list run archive, show run archive <attempt-id>, or copy run archive <attempt-id>. Forfeit follows the native defeat outcome.

C1 hashes normalized observed configuration independently of seed, attempt, Toolkit version and cosmetic settings. It includes commander, difficulty, regular-wave count, Frontiers, starting tiles, gameplay rules, active challenges, bans/pins, Blueprint Bag, corrective RNG and B1 gameplay parameters. Incomplete evidence is marked with an asterisk in the UI; C1 is not proof of play. Matching initial/current IDs are consolidated, with changed IDs (including reversals within the same wave) in History and copied text. History is reconstructed from sampled entries, not an exhaustive event log. D9M6OA and K95FGH validated complete initial identity with 14 Frontiers. NMLLJO validated A -> B -> A across W1/W3.

S1 uses completed-wave count plus two decimal digits representing floored percentage of observed effective durability damage on the interrupted wave, capped at 99. Victory advances to the next integer (W35 -> 36.00, W25 -> 26.00). Damage credit is capped per initialized foe, includes health and shields, and expected durability uses allocated population, deterministic Mucos descendants, observed per-type durability and actual dynamic spawns. Missing expected type evidence can make the denominator unavailable; display remains .00 while internal evidence distinguishes unavailable from zero. Future conditional summons are not predicted; same-type dynamic spawns can obscure missing allocated primary counts. W1 forfeit 1.00, W2 defeat 2.98 and W3 defeat 3.38 observed. Score is frozen at first result observation; historical archives are not rewritten.
