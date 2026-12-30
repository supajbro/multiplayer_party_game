# Yard residents

Unity 6000.3.11f1 batch renders of Pedestrian_01 and Pedestrian_07 in an isolated scene. The supplied yard image informed the spacing and side-on view. The flat bright and dark backgrounds isolate readability. These are sampled animation times, with the resident pose, smoke simulation and conversation advanced explicitly.

- Pass01/puff.png at 1280x720 showed an excessive gap, broken TMP glyphs in the staged project and missing exhale. Restored shader includes in staging, world-space simulation and raised the particle limit from 10 to 24. Lowered the anchor and enabled offscreen animator updates in the capture.
- Pass02/puff.png at 1280x720 showed readable but right-aligned text, very little head clearance and faint smoke. Pass02/far.png checked the right speaker at 1440x1080. Centered the resident text, adjusted clearance to 0.55 m above the pivot and increased puff size and count. Captured the lowered hand first to avoid stale skinning in same-frame edit mode renders.
- Pass03/puff.png and Pass03/fade.png at 1280x720 show the opener, exhale and partial fade. Pass03/reply.png at 1920x1080, Pass03/wide.png at 2560x1080 and Pass03/far.png at 1440x1080 show the reply with a clear tail and no clipped text. Pass03/solo.png tests a wrapped one-liner by passing no listener to the controller, with both models still in frame. Batch checks passed for hiding at conversation end and leaving range.

No live network session, generated street scene, or performance profiling was run.
