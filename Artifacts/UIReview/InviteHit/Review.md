# Hologram invite interaction

The supplied reference shows the white plus in a vacant robot visor. The larger hologram rectangle is an alternate pointer target for that bay's existing button. Controller navigation has a single invite stop for each vacancy.

1. [Initial capture](Pass01/Hover.png) at 1920 by 1080. Graphic raycasts reached each vacant plus and direct click dispatch invoked the matching action once. The first hover capture ran before delayed feedback appeared.
2. [Hover](Pass02/Hover.png) after immediate highlight refresh on pointer entry and exit and a settling interval for the existing control. The amber plus and cyan outline refer to the same action. Checked pressed at 1280 by 720, full at 1440 by 1080, and focused with reduced motion at 2560 by 1080.
3. Additional coverage at 1440 by 1080 for a three-player lobby, pointer cancellation, reduced motion hover and a crew member filling the hovered slot.

Validation uses the saved prefabs, real Unity UI raycasts and simulated pointer events in the isolated Unity batch project. The invite listeners are replaced by local counters to avoid sending live Steam invitations. Live Steam overlay, physical mouse and controller tests were not performed. The isolated project reports an unrelated Unity Search startup indexing exception.
