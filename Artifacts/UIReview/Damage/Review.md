# Damage number review

Unity 6000.3.11f1 batch rendering in an isolated project. Each pass uses the saved WeaponReticle, DamageNumber and SharedSettingsMenu prefabs, shotgun settings, and a simulated local hit. The robot is the BatTelegraph/Enemy_Ready.png reference plate. Blast uses a light backdrop. Design reference is Artifacts/DamageConcept/Preview.png.

Each pass contains Hit.png (1920x1080, 60 ms), Burst.png (1280x720, 140 ms), Blast.png (1920x1080, 80 ms), Finish.png (1440x1080, 120 ms), Fade.png (2560x1080, 470 ms), Motion.png (1280x720, 150% scale and reduced motion) and Settings.png (1280x720). Detail files show native-scale crops.

- Pass01/HitDetail.png touched the head. Pass01/BlastDetail.png showed overlapping labels. Increased horizontal offset from 66 to 112 and separated adjacent victims.
- Pass02/HitDetail.png cleared the face. Pass02/BlastDetail.png separated the totals but had thin strokes against cream. Increased face weight. Replaced fixed rows with spacing that accounts for target height, scale and top-edge clearance.
- Pass03/HitDetail.png and BurstDetail.png show clear spacing. BlastDetail.png and Corner.png show separate, legible values on the light field. FinishDetail.png is amber, MotionDetail.png has a stationary enlarged number, and FadeDetail.png shows the release. Shared settings coverage, burst grouping, separate targets, preference independence, reticle scale and expiry checks passed. No connected multiplayer or live level playtest was performed.
