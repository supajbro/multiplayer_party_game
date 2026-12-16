# Couch Guys: suburbs improvement review

Reviewed 16 December 2026. Scope: improve existing mechanics, their feel, and their connections. No new gameplay features proposed. No gameplay code or assets changed.

## Main finding

The suburbs already contains a strong cooperative delivery game: awkward shared cargo, useful transport, theft and recovery, traffic, physical comedy, unusual weapons, and neighbourhood distractions that can supply help. The largest opportunity is to make these systems produce a readable sequence of decisions: prepare, move together, recognise trouble, improvise, recover, deliver, and spend the reward on the next run.

Prioritise interaction reliability, encounter rhythm, and economic purpose before adding more intensity to individual effects. Preserve the surprising physical outcomes. Make the cause, available response, and recovery consistent.

## Evidence and limits

This is a source and asset investigation, not a completed playtest. Inspected the region definition, chapter and delivery assets, purchase and delivery resolution paths, player movement/stamina/health and interaction paths, cargo and transport systems, threat spawning and telegraphs, environmental rewards, HUD/navigation, audio and game-feel presentation, camera settings, and session handling. Followed current working-tree changes, including ground-approach grapplers, rogue road travel, and rocket tank presentation.

Existing Unity images inspected: `Artifacts/SuburbsConceptImplementation/Implemented_Runtime.png`, `Artifacts/TruckUICurrent/TruckUI.png`, and `Artifacts/UIReview/SharedSettings/Pass04/Gameplay-1920x1080.png`. These establish historical visual context only. The truck capture is an isolated presentation, not evidence of gameplay readability. The suburbs capture shows broad open lawns, long streets, and a prominent hill/exit silhouette; spacing and repetition deserve an in-motion review.

No fresh Unity batch validation, rendering, audio playback assessment, performance recording, or networked playtest was run. Build scenes live in `Assets/Scenes/`; `SampleScene.unity` is binary, so its scene-only Inspector overrides were not established by text inspection. Numbers below identify their source asset/prefab or code default rather than claiming every live instance uses them. Existing validation artifacts are not new passes on this checkout. Subjective findings below are explicitly tuning hypotheses.

## Highest-value changes, in order

### 1. Make accepting, collecting, and delivering a couch consistently fair

**Confirmed:** `DeliveryManager.Instances.cs` creates `DeadlineTick` when the job is accepted. `DispenseDeliveryServer` can then wait indefinitely for another dispatch and for spawn/exit clearance. The timer therefore consumes time before players can collect that couch. This becomes particularly relevant when accepting multiple jobs.

Improve the existing deadline policy so dispenser waiting does not consume the playable delivery allowance. Keep reservation, queue status, and the displayed timer consistent. A blocked conveyor should ask the team to clear it without silently consuming the next job's run.

**Confirmed:** carried completion requires a player carrier and planar proximity to the drop point. A released couch inside the radius does not meet that rule. Loaded completion instead checks a valid delivery vehicle's proximity to the recipient/drop point. The radius defaults in `DeliveryManager.cs` are 5 m for each path; binary scene overrides remain unverified.

Keep the existing completion rules deliberate and make the existing marker/prompt communicate them. A player who drops a couch beside the door should understand immediately whether a final carry is still required. Vehicle delivery should feel like a transport benefit, with a clear handover cue, rather than an inconsistent distance test. Do not accidentally eliminate the doorstep carry where it is intended.

**Success check:** no timed-out job attributable to unavailable cargo; first-time players can complete both carried and loaded deliveries without trying several unexplained positions.

### 2. Give the existing threats a shared rhythm

**Confirmed:** ordinary thief waves, hoverboard raiders, rogue cars, getaway trucks, and environmental events have separate scheduling paths. Shared-cargo threat already merges nearby deliveries and limits ordinary-wave pressure; preserve that work. It does not mean every independent encounter type shares the same recovery window.

Tier assets request ordinary wave intervals of 2–7.5 s for Easy, 2–10 s for Medium, and 2–7.5 s for Hard, before caps, failed placement, player eligibility, and other gates. These are requested opportunities, not measured actual spawn rates. The spawner code default ordinary cap is 15; scene overrides were not established.

Tune the existing delays, cooldowns, caps, and eligibility together. Protect a short chance to regain control after a grapple/ram/knockdown; let a cleared encounter buy enough time to move or load cargo. Keep escalation for extra grouped deliveries, but avoid stacking all disruptive specials onto the same person while they cannot respond. An occasional busy collision of systems is funny; continuous interruption removes choices.

Use the existing preparation → aim lock → attack → recovery telegraphs as the common grammar. Grapplers, rockets and rogue rams should have distinct sounds/silhouettes, but the same understandable promise: the warning is actionable, the committed attack can be avoided, and a miss creates an opening. Ground-approach grappling should remain distinguishable from a player-targeted grapple.

**Success check:** players can name what hit them and what they could have done; clearing an encounter produces visible cargo progress. Compare solo, two humans, and four humans, with and without existing helpers.

### 3. Reconcile progression and reward tuning with the jobs players actually buy

**Confirmed:** the seven-stage chapter asset defines rewards of $100–$500 and later stages marked as requiring a van. The current `TryStartDeliveryServer` path accepts tier jobs based on valid NPC/configuration, money, and an available destination. It does not check `CanStartCurrentStageServer` or `RequiresVan`. Successful jobs pay the tier/destination reward, then advance the current chapter stage; the chapter method's returned reward is ignored. `VehiclePurchaseBehaviour` does not use `TruckUnlocked`.

This is disconnected state, not proof that the game should force seven linear deliveries. Make the existing progression state, displayed promises, vehicle availability, and payouts agree with the intended current loop. Avoid balancing the game against the small chapter reward table when that is not the paid reward. Do not reintroduce a restrictive campaign just to satisfy old fields.

Current tier asset economy, before destination modifiers and equipment/loss costs:

| Job | Entry | Reward | Net success |
| --- | ---: | ---: | ---: |
| Easy | $0 | $1,500 | $1,500 |
| Medium | $500 | $5,500 | $5,000 |
| Hard | $2,000 | $14,000 | $12,000 |

Shop assets price the sled at $3,000, magnetic hoverboard at $8,000, hover truck at $30,000, and Flame Couch at $100,000. Without modifiers or other spending, those equal 2, 6, 20, and 67 successful Easy jobs respectively; $30,000 equals 6 net Medium successes. These are arithmetic reference points, not measured unlock times.

Tune prices, entry costs, rewards, and existing transport benefits as one curve. Each vehicle should become attainable while its handling/cargo advantage is still interesting. Protect room for weapons/healing purchases without making every support purchase feel like delaying the only sensible transport upgrade. Judge costs against whole-team income and replacement costs.

**Success check:** teams buy and use multiple existing transport options during normal progression, and can explain why each purchase helps their next run.

### 4. Make route difficulty reflect the journey

**Confirmed:** `DeliveryTierConfig.CalculateDuration` uses route distance, final carry, and elevation, but saved asset bounds are Easy 300–300 s, Medium 425–450 s, and Hard 575–600 s. Easy is fixed at five minutes; Medium and Hard have only 25 seconds of route-dependent variation. House identity selects the tier; route measurements do not dynamically reclassify it.

Rebalance those bounds against actual carried and vehicle runs. Preserve time for fighting, loading, mistakes, and recovery; avoid making a scenic/hilly run effectively much tighter than its tier peers merely because its route allowance saturates. Review both extremes: repetitive uneventful travel and routes where independent penalties consume the entire margin.

The minimap already tracks couches, locally transported cargo, delivery destinations, players and pings, and supports destination cycling. Its displayed delivery metres are planar distance, not road-route distance. Improve the existing display's meaning and target continuity at loading/unloading boundaries. A nearby marker across a hill should not imply a short drive. Validate turns, driveway access, summit approach, and the final carrying segment with the largest saved couch variants.

Improve generated placement of existing houses, gardens, parks and streets to reduce empty traversal and repeated-looking approaches while retaining cargo clearances. Use existing parks and distinctive houses as recognisable orientation points. Retain the major hill silhouette visible in the old render; verify its allowed-vehicle restriction is understandable before a player reaches an invisible movement limit.

**Success check:** route duration differences are reflected in allowance; the team can orient itself without repeatedly opening the full map; scenery never blocks the usable cargo route.

### 5. Make cooperation feel better at the hands and camera

The carrying settings already reward additional carriers with speed, and stamina drain decreases with carrier count. The sled already trades speed for very low stamina cost and can carry multiple items. Preserve those distinctions.

**Confirmed:** stamina recovers only when not carrying. Holding a couch still stops movement drain but does not recharge it. The saved `Prefabs/Players/Player.prefab` has capacity 100, carry drain 1.5/s and additional carrying-sprint drain 1/s; this differs from the component defaults and the older root `Prefabs/Player.prefab`. Check the actually spawned prefab before tuning. Exhaustion does not establish a bug by itself; it establishes a rule players need to understand.

Tune attachment distance, grip compliance, movement smoothing, slope response, and auto-loading delay together. Make a deliberate turn or door approach produce predictable cargo movement while retaining weight and comedy. Make the existing magnetic aura, grip animation and drag sound show whether a player has attached, is pulling effectively, or has released. Keep any join/release feedback brief enough for repeated carrying.

Camera framing should preserve the couch, near-side obstacle and teammates during turns, slopes, throws and load transitions. Existing carry-distance widening, camera collision, grapple framing, cosmetic kick limits and reduced-motion support are useful foundations. Avoid using stronger camera shake to conceal unclear impacts. Aim already excludes cosmetic game-feel motion; preserve that separation.

**Success check:** adding a second carrier feels immediately useful; the group can turn through the same driveway repeatedly without unexplained detachment, camera obstruction, or conflicting loading behaviour.

### 6. Mix the feedback that already exists into a readable hierarchy

**Confirmed:** interaction audio already covers grab/release, load/unload, scrape/impact, inventory, reload, throw, revive, exhaustion, vehicle transitions, trolley roll, grapple, railgun, recycling, healing and boosts. Game-feel settings already cover recoil, landings, crashes, wind/FOV, explosions, couch impacts and delivery celebration. This is a substantial existing feedback vocabulary.

Most interaction cues in `InteractionAudioSettings.asset` use volume 0.9 and 6–22 m attenuation distances. The voice pool has 40 slots. `InteractionAudioVoice.Create` rejects a new cue when full without distinguishing its gameplay importance. This can drop a local cue if the pool is saturated; actual saturation was not measured. Enemy/vehicle/music sources are separate, so 40 is not a total game audio cap.

Prioritise existing warning, revive, depletion and confirmation cues over continuous nearby scrape/roll/charge clutter. Tune ranges, pitch, frequency content and concurrency so a teammate's movement has presence without competing with a committed attack warning. Use distance and direction to make threats readable, and keep local action confirmations crisp. Check duplicate grab/release/impact sounds when several replicated state transitions occur together.

Neighbourhood music already includes ambience breaks, rogue proximity music and boost overrides. `SetCombatActive` has no C# callers in the scanned project, so its combat-reduction hook is not connected through code; serialized UnityEvent wiring was not established. Tune existing transitions together, especially boost during rogue proximity, so the soundtrack responds coherently. Do not replace every calm moment with a loop.

For visuals, reserve the strongest flash, recoil and particle bursts for significant events. Keep existing outlines, preparation signals, impact effects and currency feedback readable when simultaneous. Preserve reduced motion; verify actual gameplay backgrounds rather than isolated HUD captures.

**Success check:** a player can hear/see the important warning during four-player cargo and combat noise; hit, elimination, shutdown, recovery and delivery success have clearly different meanings.

### 7. Make existing neighbourhood diversions pay back into the run

These systems already connect to delivery through resources, movement or interference. Improve their visibility, timing and risk/reward rather than inventing more side activities.

The saved pillow prefab rolls a 25% orb chance every 10 seconds while eligible and without an active orb: nominal mean wait 40 seconds, before failed placement. This is independent of bounce performance. The speed-boost asset gives 4× speed and 4× jump-height multipliers for 180 seconds, substantially stronger than its code defaults. Test its interaction with grip limits, turning, landing, camera and traffic. The goal is controllable exhilaration; the multiplier alone does not prove it is overpowered.

Garden gnomes have a 5% railgun-drop chance in the saved settings. If a railgun is not successfully dropped, breaking a gnome requests the existing angry swarm. Swarm settings allow 5–10 per summon and 80 active; actual placement and safety gates may prevent those counts. Make the existing shatter, reward and arriving-swarm presentation clearly communicate that consequence, particularly for accidental vehicle contacts. Do not mistake the swarm for an unrelated random attack.

Fountains already launch players and provide healing/weapon rewards; flying robots provide recoverable jetpack fuel; Balloon Buddy supplies the balloon gun; existing Wheelie rewards supply assistance. Tune placement and presentation so these opportunities can be noticed and collected without losing track of the couch. Favour brief, readable interruptions that help the team resume its current delivery.

## Mechanic-by-mechanic coverage and improvement direction

The table covers the discovered suburbs systems at the mechanic level. Rows marked as tuning/review are hypotheses requiring runtime checks, not confirmed defects.

| Existing mechanic | Improvement direction |
| --- | --- |
| Dispatcher, conversation, roller doors and conveyor | Protect collection time; keep talk/door/carry targeting predictable; shorten repeated transaction friction. |
| Dispatcher idle banter and attack retaliation | Preserve personality; keep reactions brief and avoid burying delivery/purchase information. |
| Job purchase, tier choice and concurrent deliveries | Make price, risk, timer and destination clear; preserve deliberate batching and shared cargo pressure. |
| Chapter bookkeeping and truck unlock | Reconcile with current tier-job rules and actual shop gates. Confirm intended progression before changes. |
| Couch grip, carrying, dragging and sprinting | Tune weight, turn response and attachment as a unit; make cooperation's benefit apparent. |
| Stamina and exhaustion | Explain release-to-recover; confirm active prefab settings; avoid long compulsory inactivity. |
| Walking, slopes and jumping | Preserve reliable footing and readable uphill slowdown; review abrupt curb/slope changes with cargo. |
| Sled and cargo/weapon storage | Make docking and load/full feedback predictable; preserve its efficient multi-cargo hauling role. |
| Shopping trolley pushing and basket riding | Tune curb contact, turning and passenger attachment together; retain harmless physical comedy. |
| Magnetic hoverboard, deck riders and mounted weapon | Keep steering, mounting, aiming and cargo retention readable under network delay; retain nimble transport identity. |
| Hover truck, cargo loading and turret | Make purchase advantage tangible; review close-range manoeuvring, cargo visibility and prompt ownership. |
| Flame Couch and ambush | Review route/terrain handling, smoke readability and encounter overlap; keep its distinctive spectacle useful to the run. |
| Ordinary thieves and tactical groups | Tune approach and wave spacing around actual delivery progress; preserve existing cargo grouping and natural departure. |
| Speaker thief | Preserve non-attacking group-companion behaviour; make its audio identity distinct without masking warnings. |
| Grappler thief | Distinguish travel grapple from attack; protect aim-lock counterplay and existing post-grapple recovery. |
| Rocket thief/tank presentation | Match muzzle, launch warning and projectile origin; retain existing hard-tier gating. Medium's stored rocket fields do not imply active rockets: code explicitly gates them to Hard. |
| Rogue cars | Preserve readable road arrival, ram commitment and recovery; distinguish them from ordinary traffic early enough to react. |
| Getaway truck and stolen-couch recovery | Make existing steal/load/escape states legible; validate chase margin against available transport and corners. Preserve the configured minimum chase time. |
| Baseball-bat robot | Tune approach/strike/recovery against knockdown windows and other specials; protect time to regain control. |
| Ordinary traffic | Preserve post-hit yielding and vehicle-contact protections already implemented; review crossings and sightlines while carrying. |
| Pedestrians and recipient | Keep reactions readable and doorstep access clear. A dead recipient currently prevents that job's successful receipt; validate recovery/failure communication for accidental combat. |
| Punch combo and baseball bat | Tune buffered strikes, contact timing, knockback and recovery so the animation matches the effect; preserve vehicle-launch comedy. |
| Pistol, shotgun and assault rifle | Differentiate existing recoil/audio/ranges; ensure hit, elimination, ammo and reload cues remain readable while protecting cargo. |
| Rocket launcher | Preserve authoritative launch socket alignment; review self/vehicle effects and explosion clutter in crowded scenes. |
| Grapple gun | Clarify attachment, pull, arrival and depletion through existing rope/audio/energy presentation; preserve the existing variety of valid targets. |
| Balloon gun and lifted objects | Make lift start/end and target behaviour consistent; prevent balloons/lines obscuring aiming and cargo state. |
| Gnome railgun | Keep charge, sustained beam, energy and heat distinct; preserve continuous feedback rather than per-damage-tick camera kicks. |
| Jetpack and recovered fuel | Align burst/cooldown/total-fuel readability and smoke with carried movement; review safe re-entry into ground carrying. |
| Healing, hotbar, pickup, throw/drop | Use existing prompts to explain blocked use, stack/slot state and the tap-versus-hold distinction; protect deliberate item transfer. |
| Recycling | Retain assisted throw and arrival-only refund; make the existing 25% refund and credited team payout legible. |
| Garden gnomes and angry swarms | Communicate break → rare railgun or swarm consequence; review accidental multi-break pressure. |
| Jumping pillow and boost orb | Tune reward availability and powerful boost against route control; preserve bounce deformation and launch feel. |
| Park fountain | Align build-up, eruption, launch and reward presentation; keep the return to delivery obvious. |
| Golden couch catapult | Keep warning/launch/reset phases readable; review player/cargo landing and recovery, including unlucky timing. |
| Balloon Buddy and flying robots | Make existing reward/drop opportunities identifiable; check approach/cleanup timing against collection. |
| Wheelie squad and configured AI teammates | Improve existing carry/support/combat/revive prioritisation; avoid fighting human steering or chasing away from the delivery. Separate debug bots from player-facing helpers. |
| Health, knockdown, revive and respawn | Preserve revival priority; review repeated loss of control and 30 s saved respawn delay against delivery pacing. Communicate what is happening during downtime. |
| Minimap, expanded map, pings and cycling | Maintain couch/job identity across transport changes; clarify distance meaning and destination-cycle input for the active device. |
| Emotes and robot expressions | Preserve quick personality between tasks; keep cancellation and incompatible-action feedback consistent. |
| Camera, HUD and prompts | Keep near obstacles/cargo readable; reduce prompt switching latency where the selected action changes; verify device glyphs and colour-independent states. |
| Region borders, summit restriction and fall recovery | Make boundaries/allowed vehicle rule clear; validate cargo and attached players recover together without losing job identity. |
| Pause, settings, retry and session lifecycle | Keep local input suppression clear while network time continues; verify downed/respawn/game-over behaviour from actual session states. |

## Suggested implementation order and validation

1. Correct timer/dispenser fairness and reconcile the intended progression/economy source of truth. Validate accepted, queued, dispensed, failed, successful and concurrent jobs.
2. Tune a representative Easy carry, Medium transport and Hard mansion run together. Measure time spent progressing, fighting, loading, recovering and travelling back. Use multiple seeds and party sizes.
3. Tune existing threat cooldowns and overlap around those routes. Repeat grapple + ram, rocket + knockdown, theft + traffic, and accidental gnome multi-break scenarios.
4. Polish attachment/loading/camera response and existing prompt priority using the same runs, including a remote client with latency. Host-only success is insufficient evidence for game feel.
5. Rebalance purchases and environmental rewards against those measured runs, then mix the existing audio and effects under realistic simultaneous activity.

Use the existing performance recorder to investigate measured hitches during crowded scenarios, with recording-off comparisons. No performance bottleneck was established by this scan; do not spend polish time on speculative broad optimisation.

For implementation, use serialized settings and saved prefabs under `Assets/_Project/Prefabs/`; preserve Inspector customisations. Use non-interactive Unity batch authoring/validation only. Significant UI changes require actual Unity gameplay renders and 3–5 corrective visual passes under the project skill, including low resolution, bright scenery, multiple delivery rows, downed state and vehicle state. This documentation-only investigation does not constitute those passes.

## Primary source map

- Delivery lifecycle and handover: `Assets/_Project/Scripts/Gameplay/Delivery/DeliveryManager.Instances.cs`, `DeliveryManager.cs`, `DeliveryManager.Getaway.cs`.
- Difficulty and economy: `Assets/_Project/Settings/Delivery/{Easy,Medium,Hard}Delivery.asset`, `Assets/_Project/Settings/Shop/`, `Assets/_Project/Scripts/Gameplay/Delivery/DeliveryTierConfig.cs`.
- Chapter: `Assets/_Project/Settings/Gameplay/SuburbsChapterDefinition.asset`, `Assets/_Project/Scripts/Gameplay/Delivery/SuburbsChapterManager.cs`, `Assets/_Project/Scripts/Gameplay/Shop/VehiclePurchaseBehaviour.cs`.
- Spatial tuning: `Assets/_Project/Settings/Regions/Region_Suburbs.asset`, `Assets/_Project/Scripts/Gameplay/Delivery/NeighbourhoodMap.cs`, `Assets/_Project/Scripts/ProceduralGeneration/`.
- Carry and health: `Assets/_Project/Scripts/Gameplay/Couch/`, `Assets/_Project/Scripts/Player/PlayerCouchCarrier.cs`, `PlayerStamina.cs`, `PlayerHealth.cs`, `Assets/_Project/Prefabs/Players/Player.prefab`.
- Threat timing: `Assets/_Project/Scripts/Gameplay/Enemies/EnemySpawnManager.cs`, `EnemySpawnManager.HoverboardRaiders.cs`, `ThreatTelegraph.cs`, `Assets/_Project/Scripts/Gameplay/Traffic/TrafficManager.RogueCars.cs`.
- Feedback: `Assets/_Project/Scripts/Feedback/`, `Assets/_Project/Resources/Audio/InteractionAudioSettings.asset`, `Assets/_Project/Resources/Feedback/GameFeel.asset`, `Assets/_Project/Scripts/Gameplay/Depot/NeighbourhoodMusic.cs`.
- Environmental resources: `Assets/_Project/Prefabs/Environment/JumpingPillow/JumpingPillow.prefab`, `Assets/_Project/Settings/PlayerSpeedBoostSettings.asset`, `Assets/_Project/Resources/{GardenGnomeSettings,AngryGnomeSettings,GoldenCouchCatapultSettings}.asset`, `Assets/_Project/Scripts/ProceduralGeneration/ParkFountain.cs`.
