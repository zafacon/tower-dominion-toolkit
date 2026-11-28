# Foe Stats (QoL)

Optional, default-off overlay. Enable with `enable qol foe-stats`, disable with
`disable qol foe-stats`, and inspect preference with `list qol`.

Tracks foe families, spawned counts, descendants, HP/shield capacity, observed damage
and remaining capacity. Completed waves are retained in a run-specific
`Progress.gd.tdtoolkit-foes.json` sidecar; records beyond the loaded native wave
are excluded. Run totals aggregate recorded waves, and partial coverage is marked
with an asterisk. The collapse preference persists separately from history.
The table uses native UI styling and supports the victory map exploration view.

## Validation — 2026-11-27

User confirmed table appearance, square special-foe presentation, victory map
exploration visibility, collapse/expand preference and historical statistics.
Run ABP2NA logged eight historical records on reload. Headless tests cover math
and settings, not the native hooks. Independent quantitative verification of every
combat counter and extreme-population performance has not been established.

## Endless transition repair — 2026-11-27

Victory totals are now separate from the live wave ledger. Wave advancement
clears the temporary summary while retaining historical records; enemy
initialization provides an advancement fallback if allocation is bypassed.
Endless results aggregate prior waves and observed final-wave damage; partial
coverage remains marked. No damage calculation or balance changes.

AWH8YM live: victory summary 25 waves, Endless W26 resumed with 25 historical
records, W27 completed, forfeit summary 27 waves / 9 families attached to Peek
without observed exceptions. User also reported having seen incomplete-wave
defeat behavior previously; no independent new incomplete-wave log verification.

## 2026-11-28 updates

Mucos rows now use individual primary lineage IDs, attributing deterministic descendants to their root rather than merging all tiers. Legacy aggregate rows retain their identity. W48 verified 13 primaries and 531 descendants; later W58/W64 verified 11 primaries and 1491 descendants. Unattributed descendants remain explicit. Tracking is independent of overlay visibility for S1. Run summaries persist through regular victory and later Endless results. The collapsed header now shows the same aggregate count, remaining HP+shield and depletion (or final count/damage/share) as the expanded total row; user confirmed visual presentation in ATTTBO. No scoring formula changes from the collapse update.
