# Crew lobby review

The visual target was ArtSource/HostingConcepts/Hosting-3.png and the original two-player screenshot. Captures use MainMenu in the isolated Unity batch project, with the saved crew screen, 3D stage, player palette, menu camera and controllers. Offline roster fixtures supply Steam member state. The isolated project uses a generic object reference for an unused gameplay visual field in its older gameplay dependency set. The main project catalog is unchanged.

Each pass includes Solo.png and Waiting.png at 1920 by 1080, plus 1280 by 720, 1440 by 1080 and 2560 by 1080 full crews. Validation.txt in each folder records the checks.

- [Pass 1](Pass01/Solo.png) replaced the rings with a centered modular conveyor. [Four bays](Pass01/Waiting.png) exposed hard beam edges, overlapping shadows, a cramped invite and low disabled arrow contrast.
- [Pass 2](Pass02/Waiting.png) simplified the shadow to one underneath the assembly, softened the beam, widened the invitation and increased contrast. Public was offset from the title and the small waiting label needed more room.
- [Pass 3](Pass03/Crew-capacity-3.png) added a globe and flexible visibility row, a local ownership underline and explicit directional navigation. [Guest status](Pass03/Crew-guest-not-ready.png) fit the bounds but adjacent text came too close on Hover Delivery.
- [Pass 4](Pass04/Crew-guest-not-ready.png) reserves a gap between model and readiness labels, keeps a consistent envelope icon size and checks focus on a vacancy, the pressed state while paused and selection recovery after the roster fills.

The conveyor is a screen-space texture with editable sections, layered with the real robot previews. It retains the existing idle poses, backdrop and input feedback. The concept wave and conveyor movement are not new animations. Live Steam networking, physical controller testing and a full game build are outside these offline captures. The isolated Editor reported an unrelated Unity Search indexing exception on startup.

Final run passed all 374 assertions. All 220 pre-existing local file IDs were preserved. The installed prefab matches the rendered copy apart from trailing YAML whitespace.
