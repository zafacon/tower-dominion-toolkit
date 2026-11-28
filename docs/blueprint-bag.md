# Blueprint Bag (QoL)

Optional visual storage for blueprint stacks, especially useful in Endless. Defaults off; no hand limit or native ownership changes.

## Controls

- `enable qol blueprint-bag`, `disable qol blueprint-bag`, `list qol`.
- Right-click a hand card to store its entire stack; left-click a bag card to retrieve it. BAG counts distinct stored types.
- `store bag <blueprint>`, `retrieve bag <blueprint>`, `list bag`, `clear bag`. Contextual completion uses eligible names.
- New copies of a stored type accumulate in the native stack; new types remain in hand. Retrieval appends to the native visual layout. Disabling restores stored stacks. Forced Deployment suppresses the feature without changing the saved preference.

## Implementation

The native BlueprintUI and inventory remain authoritative. The Toolkit removes visual layout entries and hides stored cards with CanvasGroup, restoring those entries on retrieval. Independent bag cards reuse native sprites, geometry, materials and mask settings. The five-column grid scrolls independently of camera zoom. Tooltips are intentionally excluded.

Preference is stored in `qol-blueprint-bag.json`. Run-specific IDs are stored in `Progress.gd.tdtoolkit-qol.json`, associated with the native save by SHA-256 and logical checkpoint metadata. Writes are atomic. An equivalent checkpoint or an earlier wave with matching seed, hero and difficulty can restore IDs; unrelated or older native checkpoints are rejected. While the hand is available, the sidecar is refreshed on native save changes (500 ms polling). Pending IDs retry every 250 ms, with a 10-second eligible-hand restoration window. New runs and Retry clear bag contents, preserving preference. Native hand initialization removes stale injected controls.

## Validation — 2026-11-25

User validated console/mouse transfers, persistence, empty state, card rendering, native-style controls, scrolling and camera isolation, Retry, and Forced Deployment exclusion including stale-button cleanup. Four persistence regression tests added; full suite 508 passing, Release build zero warnings/errors. Native hooks are not covered by headless tests. Unusual save timing, corrupt metadata, frozen-hand disable and extreme inventory stress remain untested. No public release.

## Validation — 2026-11-27

User confirmed final card rendering and successful reload after the persistence changes; runtime log confirmed three stacks representing four copies restored. A subsequent run loaded five pending IDs. Exceptional timing and same-seed scenarios remain unverified.
