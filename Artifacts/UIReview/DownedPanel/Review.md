# Compact DownedPanel

[Approved concept](../../PlayerDownUI/DownedPanel-CompactConcept-v2.png) with the multiplier label omitted. The panel uses a 632 x 120 reference rectangle centered 17.5% from the top.

Unity 6000.3.11f1 ran in batch mode with graphics disabled. An isolated project loaded the saved DownedPanel subtree with its controller, fonts and sprites. Only its root parent reference was detached for this test.

- Initial measurements found the give-up suffix needed 114 units and the held suffix needed 107. The original slot allowed 104. Moving the key left and widening the slot to 120 resolved both.
- Final headless checks passed at simulated 1920 x 1080, 1280 x 720, 2560 x 1080 and 1440 x 1080. Checks covered text widths, panel bounds, countdown fill, solo, teammate available, held input, urgency, revive, return, fade, pulse, translucent border and reduced motion.
- No rendered passes completed. The required -nographics mode prevents screenshots. Full HUD placement, in-game contrast, motion and visual comparison against the concept remain unverified.
