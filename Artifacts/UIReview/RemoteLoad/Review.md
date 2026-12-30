# Magnetic loading prompt review

Each pass contains Unity batch renders from the saved PlayerWeaponHud prefab using InteractionPromptView. The source reference was the depot screenshot with its single release prompt. The camera backgrounds are controlled bright and neutral fields. These captures check HUD legibility independently of scene lighting.

| File in each pass | State |
| --- | --- |
| InteractionPrompt-1280x720.png | Y, completed hold on white |
| InteractionPrompt-1440x1080.png | E, truck full |
| InteractionPrompt-1920x1080.png | E, halfway through hold |
| InteractionPrompt-2560x1080.png | E, ready |

- Pass01 showed poor contrast on white, including inside the key ring.
- Pass02 used the saved navy backing with cyan loading and amber capacity text. The right side had excess empty space.
- Pass03 narrowed the backing separately for loading and full states. The two lines fit, the key stays vertically centred and the ring remains visible. The non-loading layout retains its authored width.

Only the HUD was rendered. Dock lighting, flight, audio and concurrent play require an in-game check.
