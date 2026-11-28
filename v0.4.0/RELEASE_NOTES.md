# Tower Dominion Toolkit v0.4.0

Stable successor to v0.3.2, incorporating all three v0.4.0 prereleases.

## Highlights

- Optional Smackabichmob (B1) Endless rule, beginning at wave 50.
- Run Profile with unique attempt IDs, persistent result archives, C1 configuration fingerprints and history, and S1 wave scores.
- Optional Foe Stats, including Mucos lineage attribution, HP/shield and damage tracking, run totals, and compact totals when collapsed.
- Blueprint Bag, persistent command scripts, and improved gameplay rules.
- Corrective RNG checkpoint persistence and neutral previews that preserve the native Zone RNG on validated placements.
- Seed validation, Bryta reconnaissance display, staging ground tank routing, and UI/restoration fixes.

## Installation

Close the game, extract the ZIP into the Tower Dominion directory, and replace all five Toolkit DLLs together. MelonLoader is required separately. Open the console with backtick and use `help` or `status toolkit`.

## Validation and limitations

584 game-independent tests passed; game adapter builds with zero warnings or errors. Normal neutral placement, save/resume, Foe Stats, B1 and run profile behavior were live-tested during development. Exceptional neutral fallback, exhaustive compatibility and exact release-package live regression remain unverified. S1 and C1 are observational, not competitive verification. Experimental Bounded Endless, Early Save and Wave Replay are excluded.
