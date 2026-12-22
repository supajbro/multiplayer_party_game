# Impact Pop review

Reference art and timing from Artifacts/DamageConcept/ImpactPop.html and ImpactPop.png. Three headless Unity batch passes with the saved WeaponReticle and DamageNumber prefabs. The robot is the Enemy_Ready reference image behind the live UI. Hits are injected at the HUD boundary. No network or live scene simulation.

- Pass01/ContactDetail.png, HitDetail.png and FinishDetail.png showed a clear shoulder launch, but the trail and gold sparks faded early. Increased spark width, kept opacity longer, extended the trail and added a bend. Added burst smoothing between changing contact points.
- Pass02/HitDetail.png and RailDetail.png showed clearer trails. ContactDetail.png showed streaks touching the small digits and BatDetail.png showed little clearance above the bat. Added a gap at the digit end of the trail, matched the taper across segments and gave the bat more lift.

Captures include 1920x1080 normal contact at 32 ms, launch at 110 ms, float at 310 ms, shotgun, bat, railgun and clustered blast on bright cream. Finisher uses 1440x1080. Burst and reduced motion use 1280x720. Fade uses 2560x1080. Detail and Corner are native crops from the same render targets.
- Pass03/ContactDetail.png, HitDetail.png and FloatDetail.png show a clear launch and unobscured number. BatDetail.png clears the weapon. PulseDetail.png, RailDetail.png, FinishDetail.png, ShotgunDetail.png, BlastDetail.png, Corner.png, BurstDetail.png, MotionDetail.png and FadeDetail.png checked. Batch exit 0. Impact projection, merge, toggle independence, reduced motion, settings bindings, marker scale and expiry checks passed.
