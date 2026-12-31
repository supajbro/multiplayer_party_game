# Cash pickup feedback

Reference — [approved compact animation](../../CashPickupConcept/CompactCashPickup.mp4). Unity 6000.3.11f1 batch renders isolate the saved PlayerWeaponHud cash panel and gain graphic over Grass_Implemented_Overview.png. The harness calls ShowCashGain and PresentCurrency on the actual view at zero time scale using explicit unscaled steps. Other HUD panels are hidden. Captures are visual checks of the saved UI, with simulated team balance changes.

1. [Initial 1080p pop](Pass01/Pop.png), [720p burst](Pass01/Burst.png), [impact](Pass01/Hit.png). Gold letter faces merged at small sizes and a strand crossed the counting digits. The isolated project lacked the unrelated health and stamina nested prefabs on this and the second pass.
2. [Revised lettering](Pass02/Burst.png), [flight](Pass02/Flight.png), [impact](Pass02/Hit.png). Lighter face weight and increased spacing separated the digits. Capping and fading the trail kept the amount clear. The dark underlay still left upper edges unprotected on bright surfaces. The mobile SDF shader needed the outline keyword enabled.
3. [Outlined pop](Pass03/Pop.png), [720p burst](Pass03/Burst.png), [dark reduced motion](Pass03/Reduced.png). With the nested prefabs staged, the batch finished successfully. The outline now protected the top edge, but consumed too much of the plus sign at 720p. Reduced the outline width from 0.75 to 0.34 and rebalanced the face and underlay.
4. [1080p pop](Pass04/Pop.png), [flight](Pass04/Flight.png), [impact](Pass04/Hit.png), [settled](Pass04/Settled.png), [720p grouped pickups](Pass04/Burst.png), [1440×1080 long amount](Pass04/Large.png), [2560×1080 flight](Pass04/Wide.png), [reduced motion](Pass04/Reduced.png). The plus sign is legible again and the navy edge holds against the white house. The streak disappears before covering the count. [Unity preview](CashPickup.mp4) uses 60 sequential 1280×720 captures at 25 fps.

The batch checks passed for an initial balance, holding until arrival, combining and queuing gains, spending, reduced motion and hiding and reopening the HUD during a gain. First two passes omitted unrelated nested prefabs in the staging project. Final two passes included them. No live network session, vehicle gameplay, full HUD overlap check or performance profiling was run.

## Pickup timing regression

A simulated balance update 16 ms before the pickup cue reproduced the [red flash](RedFlashBefore/Waiting.png) at $425. The corrected view [holds white](RedFlashFixed/Waiting.png), [counts up green](RedFlashFixed/Arrival.png) and [shows real spending in red](RedFlashFixed/Spending.png). The headless run also exercised a 140 ms lead, queued gains, reduced motion and the two CurrencyFeedbackTests cases directly. No live network connection was used.
