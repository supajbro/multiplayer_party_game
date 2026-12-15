# Grapple feel

While pulling a couch, character or vehicle, aim and press **R** to throw it and detach. The same Reload action is bound to **gamepad west / X / Square**. Fire still cancels a grapple. Reload does not throw from a world anchor. The project's other gameplay actions retain their existing bindings.

Throws add momentum in the aim direction with a little lift, cap the resulting speed, and release the server's target claim. Vehicles receive half the impulse. Couches reuse their existing temporary launch-speed allowance; NPCs reuse their airborne ragdolls and players receive the impulse through their owning movement motor.

Tune `Assets/_Project/Settings/Weapons/GrappleGun.asset` in the Inspector:

| Setting | Value | Purpose |
| --- | --- | --- |
| Trajectory Correction | 1.5 (previously 6) | Retains more sideways movement for wider arcs |
| Throw Impulse | 24 m/s | Velocity added to non-vehicle targets |
| Throw Lift | 0.3 | Upward bias added to the aim direction |
| Vehicle Throw Multiplier | 0.5 | Keeps vehicle launches less extreme |
| Throw Maximum Speed | 40 m/s | Resulting launch speed cap |
| Throw Spin | 2 | Couch tumble |
| Rope Extend / Settle / Retract | 0.08 / 0.35 / 0.12 s | Fast shot, short attachment oscillation, cosmetic retrieval |
| Rope Snap Amplitude / Sag | 0.3 / 0.18 m | Attachment movement and slack appearance |
| Pull Pitch | 0.8–1.35 | Loop pitch across effort range |
| Pull Quiet Volume | 0.4 | Minimum loop volume multiplier |

The saved gun and legacy player rope have 16 authored positions. Runtime presentation moves those positions without constructing any hierarchy or adding components. Rope movement is cosmetic; it does not change collision or grapple authority. Effort is estimated from endpoint closing speed, so blocked pulls sound strained and the rope straightens. Arrival, cancellation, breakage and throwing reuse different existing sound cues. No sound clips or shared audio settings are overwritten.

Run `Tools/run-grapple-feel-validation.ps1` for the isolated Unity batch probe. It stages current runtime sources and serialized dependencies under `.utmp/grapple-feel-validation`, checks actual host throws, and renders the saved rope at three phases. Results are written to `Validation.txt` and `Rope-0.png` through `Rope-2.png` here.

Suggested hands-on checks: curve around a roof corner and release toward the next roof; pull a couch then aim it toward an open truck; pull and throw a thief; compare mouse and gamepad throws; repeat as a remote client with latency. Batch checks cannot establish subjective feel or remote-client responsiveness.
