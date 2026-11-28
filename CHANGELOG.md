# Changelog

## [Unreleased]

## [0.4.1] — Automatic placement and B1 road hotfixes

- Prevent automatic flat and pit registrations from creating orphaned corrective neutral previews. Preserve native automatic placement and Discovery behavior.
- Enforce Smackabichmob's longest eligible road at the actual spawn request, even when native path selection overrides its allocation. No B1 balance changes.
- Live tests covered both automatic placement types and B1 waves 59–61. A different-road takeover and exceptional fallback remain untested.

## [0.4.0] — Run analysis, optional B1 balance and gameplay tools

Includes the three 0.4.0 prereleases below.

- Added optional Smackabichmob (B1), an Endless boss beginning at W50 with HP-derived invasion cost and longest eligible road selection.
- Added Run Profile in gameplay and results/Peek, with clipboard export, unique attempt IDs, persistent result archives, C1 configuration fingerprints/history and S1 wave scores.
- Added optional Foe Stats with per-wave and run totals, individual Mucos lineage attribution, HP/shield and damage tracking, and a compact total row.
- Added persistent command scripts and startup execution.
- Corrected native seed validation and corrective RNG checkpoint restoration. Neutral preview decisions commit only on accepted registration; valid placements preserve native Zone RNG, with native fallback on invalid predictions.
- Fixed Bryta reconnaissance display after rerolls, Armored Staging Ground tank path choice, and run restoration/UI lifecycle issues.
- Experimental general Bounded Endless, Early Save and Wave Replay are not included.
- Scores and fingerprints are observational, not competitive verification. Exceptional neutral fallback and exhaustive cross-version compatibility are not established.

## [0.4.0-pre.3] — Blueprint Bag and combat display fixes (pre-release)

- Added optional persistent Blueprint Bag, with whole-stack storage, native-style scrolling and camera input isolation. Disabled by default; incompatible with Forced Deployment.
- Fixed Armored Staging Ground per-wave damage display to include its own Auctoritas tank damage. End-game aggregation remains pending.
- Fixed Chain of Command compatibility with platform slots and Assault Team deployment.
- Fixed challenge HUD teardown and modal visibility between runs and reward screens.
- This pre-release retains the gameplay rules and RNG changes from pre.2. Broader native compatibility testing remains pending.

## [0.4.0-pre.2] — Gameplay fixes and Abundant Tiles (pre-release)

- Add **Abundant Tiles**, providing one tile-placement opportunity every round while preserving nest rounds as their single placement.
- Repair Armored Staging Ground Auctoritas HP upgrade targeting for the native +1250/+2500 HP effects.
- Correct the HQ repair tooltip to include external per-battlefront doctrine repair contributions.
- Retain the corrective RNG and gameplay Rules introduced in 0.4.0-pre.1.

## [0.4.0-pre.1] — Corrective RNG and gameplay rules (pre-release)

- Added isolated corrective RNG streams and persistence for Toolkit-controlled gameplay decisions, avoiding mutation of Unity's shared global RNG.
- Added persistent Gameplay Rules, including Bryta Nest Reroll, Rear Guard Longest Path, No Discovery, Full Discovery, Neutral Tile Preview, and No Duplicate Rewards.
- Added corrective neutral discovery placement so previewed neutral identity/position remains stable through zone transforms and final placement; Neutral Tile Preview remains independently optional.
- Added No Duplicate Rewards to redraw repeated random blueprint or doctrine identities within one reward-choice bundle through the game's native weighted selectors.
- Improved console input isolation while the Toolkit console is open.
- Expanded automated coverage to 503 passing tests.
- This is a **pre-release for broader player testing**. Native hooks and rule combinations are not exhaustively validated across all game versions and configurations.

## [0.3.2] — Native encounter pinning

- Added session-only `pin` and `unpin` for regular-wave foes and final-wave encounters, with named persistent pin presets. Pins request native choice inclusion without increasing slots or bypassing encounter eligibility.
- Added readable `list pins` / `list pinned` output and atomic ban/pin conflict validation, including preset loading.
- Verified native regular-wave pins for Medacris and Bryta, and final-wave pins for Powerful Host and Breeding Grounds on Difficulty 2; Breeding Grounds is excluded on Difficulty 1.
- Expanded automated tests to 419 passing cases.

## [0.3.1] — Challenge restrictions and compatibility

- Added **Low Tech** (`@cookiebat`): Tech is capped at zero, including initial grants and displayed gains; research, upgrades and doctrines remain available when otherwise affordable.
- Added **Forced Deployment** (`@darksoulsgreat6205`): only the leftmost available blueprint may be placed, including duplicate cards; selling and cancelling are disabled.
- Added automatic challenge-specific blueprint bans: Forced Deployment excludes Mission control; Cheapest Tower Only excludes Mission control and Scout Hideout. Manual bans remain independent.
- Expanded shared Commander, Frontier and in-run challenge popups with combined restrictions, a wider layout, a fixed heading and scrolling descriptions.
- Declared Cheapest Tower Only and Forced Deployment incompatible. Selection and preset replacement reject the combination without changing saved selections; `show challenges <id>` and the popup explain the incompatibility.
- Extended game-independent challenge regression coverage; in-game confirmation was reported for Low Tech, Forced Deployment and the shared popup. Compatibility rejection still requires an in-game smoke test.


## [0.3.0] — Expanded challenges and Frontier reliability

- Restricted the `foes` catalog and ban completion to characters actually present in configured regular-wave swarms, excluding unused enemy assets.
- Resolved short swarm IDs through game character resources, keeping canonical GUIDs for ban enforcement and separating final-wave candidates.
- Verified in-game: 22 foe candidates, Tab completion and foe bans working.

- Added **Chain of Command**: buildings must connect orthogonally to the HQ network; selling and cancelling are blocked and their buttons visibly disabled. Yellow crosses mark available network-adjacent tiles, regardless of other native building-placement limitations.
- Added **8-Ball** (single reinforcement bundle), **Frozen Logistics** (recurring production caps with corrected displayed income), and **Left Turn Only** (restrict upgrades to the left path).
- Added Frontier Start protection while saved modifiers restore and the game's native dotation score finishes updating.
- Kept the challenge indicator visible on the Commander screen when Start replaces Next without Frontier modifiers.
- Fixed Chain of Command overlay visibility between consecutive runs and avoided a native special-reward initialization hook that crashes Frontier setup.
- Expanded game-independent tests to 400 passing cases; challenge placement, button behavior, and Frontier UI were additionally exercised in-game.

## [0.2.1] — HUD lifecycle and console wrapping

- Guarded challenge HUD positioning against destroyed IL2CPP objects during post-game transitions, hiding the indicator when the gameplay HUD is unavailable.
- Wrapped long console output within the available panel width, including `foes` listings, and adjusted row layout to prevent overlap.

## [0.2.0] — Command engine and challenges

- Replaced legacy command dispatch with a canonical, verb-first command grammar shared by execution, contextual help, and Tab completion. Commands now return structured results; some older command forms were removed. Run `help` to discover current syntax.
- Added persistent challenge selections, run-locked active challenges, challenge presets, and the first challenge, **Cheapest Tower Only** (suggested by `@DiVerrencia`).
- Added read-only challenge indicators and shared detail popups to Commander selection, Frontier selection, and the in-run HUD.
- Added optional author attribution to challenge descriptions and `show challenges <id>`.
- Restricted the F8 native HUD inspection probe to Debug builds; release packages exclude it.
- Expanded game-independent automated coverage to 379 passing tests. Current challenge, commands, and challenge UI were verified in-game by the project maintainer.

**Compatibility:** v0.2.0 uses the canonical command forms; consult `docs/commands.md` and in-game `help` when migrating from v0.1.x. Update all four Toolkit DLLs together.

## [0.1.1] — Preview and console improvements

- Improved console readability with opaque background and panels.
- Fixed IL2CPP-compatible rendering of console panel backgrounds.
- Corrected starting-tile preview orientation using HQ-outward clockwise/anticlockwise conventions, without changing game placement.
- Expanded console help to cover command variants and focused topics.
- Clarified relative starting-tile configuration syntax.

## [0.1.0] — Initial release

- In-game Toolkit console and entity catalog.
- Seed override and verification.
- Session-only bans with persistent named banlists.
- Persistent Frontier modifier selection.
- Relative starting-tile configurations, named presets and console previews.
- Version reporting and main-menu Toolkit version label.

Validated with MelonLoader 0.7.3 and Tower Dominion Leak Fix 1.5.0: all ten mods loaded, with Frontier selection, starting-tile configuration, and foe bans exercised in-game.
