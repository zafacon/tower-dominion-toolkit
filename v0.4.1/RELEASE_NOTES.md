# Tower Dominion Toolkit v0.4.1

Hotfix for v0.4.0. No new gameplay rules or balance changes.

- Fixed a softlock associated with orphaned neutral preview entities following automatic flat drops or forced pits. Automatic placement retains native Discovery behavior.
- Fixed Smackabichmob road selection: enforce the absolute longest eligible road at actual spawn time, even if native spawn-position selection overrides the planned road.

## Installation

Close the game and extract the ZIP into the Tower Dominion directory, replacing all five Toolkit DLLs together. MelonLoader is required separately.

## Validation

Development tests covered flat and pit drops, with Full Discovery, corrective RNG, and a native-RNG control. No additional automatic Discovery roll or recurring softlock was observed. B1 wave 59 and 60 spawn requests were corrected from 157 to 201 tiles; wave 61 recalculated the longest road to 208 tiles. No fallback was observed. A different-road takeover and exceptional fallback have not been independently live-tested. Experimental Bounded Endless, Early Save and Wave Replay remain excluded.
