# Console commands — v0.4.0

Open the console with backtick (`\``). Use `help`, `help <verb>`, `help <domain>`, or `help <verb> <domain>` for the live registered syntax. Tab completion uses the same command registry.

The canonical form is **`<verb> [qualifier] <domain> [arguments]`**. This replaces several v0.1.x domain-first commands. Names with spaces may be quoted; selection members are comma-separated; `all` selects the complete catalog.

## Inspect and modify catalogs

- `list foes`, `list waves`, `list blueprints`, `list doctrines`
- `list banned foes` (likewise waves, blueprints, doctrines)
- `ban foes <names|all>` / `unban foes <names|all>` (likewise waves, blueprints, doctrines)

`foes` includes only regular-wave swarm candidates eligible for bans; unused enemy assets are excluded. `waves` is the separate final-wave catalog. Use Tab after `ban foes ` to complete valid foe names.
- `list bans`, `clear bans`
- `list frontiers`, `list selected frontiers`, `select frontiers <names|all>`, `unselect frontiers <names|all>`, `clear frontiers`

## Challenges

- `list challenges`, `list selected challenges`, `list active challenges`
- `show challenges <id>`: name, author, ID, description, and known incompatibilities (incompatible selections and preset loads are rejected with an explanation)
- `select challenges <ids|all>`, `unselect challenges <ids|all>`, `clear challenges`
- Challenges: `cheapest-tower-only` (Cheapest Tower Only, `@DiVerrencia`), `chain-of-command` (Chain of Command, `@DiVerrencia`), `left-turn-only` (Left Turn Only, `@bigbossodin`), `eight-ball` (8-Ball, `@GameFamiliar`), `frozen-logistics` (Frozen Logistics), `low-tech` (Low Tech, `@cookiebat`), and `forced-deployment` (Forced Deployment, `@darksoulsgreat6205`). Selections persist; active challenges are locked for the current run.
- Cheapest Tower Only and Forced Deployment cannot be selected together. Incompatible selections, `select challenges all`, and incompatible preset loads fail atomically with an explanation. Use `show challenges <id>` to inspect known conflicts.
- Read-only indicators on Commander selection, Frontier selection, and the in-run HUD open challenge details and known incompatibilities. Selection is console-only.

## Gameplay rules

- `list rules`, `list enabled rules`, `show rules <id>`.
- `enable rules <ids>`, `disable rules <ids>`, `clear rules`; named rule presets use the usual save/load/list/inspect/delete grammar.
- Available rules: bryta-nest-reroll, rear-guard-longest-path, no-discovery, full-discovery, neutral-tile-preview, no-duplicate-rewards, abundant-tiles, smackabichmob.
- Rules default off; No Discovery and Full Discovery are mutually exclusive. Smackabichmob is the optional B1 Endless balance rule.

## Quality of life

- `enable qol blueprint-bag`, `disable qol blueprint-bag`, `list qol`.
- `store bag <blueprint>`, `retrieve bag <blueprint>`, `list bag`, `clear bag`.
- Right-click to store a stack; left-click a bag card to retrieve it. Default off, persistent preference and run-specific storage. Forced Deployment disables the bag for that run. See [Blueprint Bag](blueprint-bag.md).

- `enable qol foe-stats`, `disable qol foe-stats`: optional foe statistics table with persistent collapse preference and run-specific history. See [Foe Stats](foe-stats.md).

## Settings and presets

- `set seed <value>`, `clear seed`, `status seed`. Accepts a signed integer or canonical six-character GAME ID; invalid requests leave the previous override unchanged. Applies to new runs, not loaded checkpoints.
- `list run archive`, `show run archive <attempt-id>`, `copy run archive <attempt-id>`: completed attempts and results.
- `show run profile`, `copy run profile`: observational run identity, configuration and interventions. See [Run Profile](run-profile.md).
- `set starting tiles <shapes>`, `list starting tiles`, `inspect starting tiles`, `clear starting tiles [D1|D2|D3|D4]`. Shape count determines difficulty; relative orientations are used.
- `set frontier diagnostics on|off`, `status frontier diagnostics`
- `status toolkit`
- For `frontiers`, `challenges`, `bans`, `pins`, and `starting tiles`: `save <domain> as <name>`, `load <domain> <name>`, `list <domain> presets`, `inspect <domain> preset <name>`, `delete <domain> preset <name>`.

Use the in-game `help` for argument validation, dynamically available catalogs, and additional registered operations. Old `seed set`, `select frontier`, `challenge ...`, `list banlists`, and `activate tileset` forms are not canonical in v0.3.0.

### Encounter pins

- `pin foes <names|all>` / `unpin foes <names|all>`; similarly `pin waves` / `unpin waves`.
- `list pinned foes`, `list pinned waves`, `list pins`, `clear pins` (clears active pins in both categories without deleting presets).
- Pins are session-only, and can be explicitly saved with `save pins as <name>`, restored with `load pins <name>`, listed with `list pins presets`, inspected with `inspect pins preset <name>`, and removed with `delete pins preset <name>`.
- Foe pins use the same regular-wave encounter catalog and native eligibility rules as bans; there is no separate tier restriction. Final-wave pins use the same final-wave catalog as bans and respect native availability. Pins have been live-tested with Medacris and Bryta in separate runs, Powerful Host in a final-wave selection, and Breeding Grounds on Difficulty 2 (excluded on Difficulty 1); inclusion remains subject to native eligibility, available nonmandatory choice slots, and duplicate restrictions.
- Ban and pin commands reject direct conflicts; loading conflicting presets is rejected without replacing the current configuration.
- Existing foe bans apply to the regular-wave foe catalog; final-wave bans use the separate wave catalog. Native availability and choice-slot constraints also apply to pins.

### Command scripts

Place plain-text `.tdscript` files in `UserData/TowerDominionToolkit/Scripts/`. Use one canonical command per line; blank lines and full-line `#` comments are ignored. `list script`, `load script <name>`, `set startup script <name>`, `status startup script`, and `set startup script off` control execution. Startup selection persists in `startup-selection.txt` and executes once after catalog readiness. A failed line stops execution; earlier changes are not rolled back. Nested execution is rejected. Limit: 64 KiB and 500 lines. Names use ASCII letters, digits, hyphens and underscores. Startup selection does not execute immediately; use load for that. Scripts are local user configuration, not OS shell scripts.
