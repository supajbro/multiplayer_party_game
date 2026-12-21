# Golden Couch manual aiming

Headless Unity 6000.3.11f1 rendered the saved launcher and aiming prefab in a flat test scene using the runtime meter and trajectory code. The camera was positioned for the aiming view. This is an isolated layout check without the rest of the player HUD, live camera collision, or a populated neighbourhood. Reference was the requested dotted gold trajectory and the project's rounded visor HUD, Barlow typography and cyan instrument accents.

Each Pass01 through Pass04 folder contains the same four captures. The filename is the pixel width.

| Resolution | State | Final capture |
|---|---|---|
| 1920 × 1080 | Keyboard and mouse, 70% | [56 m](Pass04/1920.png) |
| 1280 × 720 | Gamepad, full power | [80 m](Pass04/1280.png) |
| 2560 × 1080 | Keyboard and mouse, idle | [Minimum range](Pass04/2560.png) |
| 1440 × 1080 | Boarding | [Prompt](Pass04/1440.png) |

1. [Initial capture](Pass01/1280.png) showed the gauge covering the couch. The isolated project's default render pipeline also rendered the URP model magenta.
2. [Desktop URP capture](Pass02/1280.png) restored model materials and moved the gauge clear of the couch. The landing ring was thin and the trajectory particles didn't appear.
3. [Dotted arc](Pass03/1920.png) used saved mesh dots and a thicker ring. The arc apex overlapped the top gauge and went offscreen at full power.
4. [Offset framing](Pass04/1280.png) reduced downward pitch and shifted the instrument right. The tested 45-degree arc fits at full power. Text and controls fit at the four tested sizes. The distance is grouped with power to keep the target clear.

The fourth run checked serialized references, boarding bounds, aim clamping, a wall in the flight path and twelve clear shots at 20, 45 and 60 degrees across four headings. The isolated captures do not validate split-device switching, high-angle camera motion, network latency or performance under load.

## Play mode checks

The isolated FishNet host passed [network action checks](Host.txt) and [simulated keyboard and mouse checks](HostInput.txt). The latter routed synthetic devices to the unfocused batch player and pressed E three times, moved the mouse, then held and released the left button. Unity also reported a SearchDatabase startup exception in its editor indexer. The gameplay checks completed with exit code 0. Separate remote clients, real gamepad input, multiplayer cargo and performance profiling remain unverified.
