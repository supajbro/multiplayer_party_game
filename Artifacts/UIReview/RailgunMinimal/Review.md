# Railgun HUD review

The reference images are Screenshots/RailMinimalDetail.png and RailHotDetail.png. Each pass includes full Unity renders and matching Detail crops. Normal and Overheated are 1920×1080, Bright is 1280×720, Empty is 1440×1080 and Jetpack is 2560×1080. Preview scenes use solid backgrounds and simulated values.

- Pass01 matched the reference on dark backgrounds. Empty tracks faded into the light background and 720p text was small.
- Pass02 increased track opacity, outline opacity and font size. The warning used nearly the full bar width and the empty track still lacked contrast.
- Pass03 darkened both tracks and settled on 15 px labels at the reference resolution. The warning fits, empty tracks remain visible and jetpack cooldown clears both meters.
All five isolated weapon-controller checks passed in RailgunChecks.txt. The broader HUD suite stopped before the weapon tests on the unrelated default delivery frame visibility assertion.
