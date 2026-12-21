# Minimap artwork

The transparent illustrations are individual imports from a sprite sheet generated against Artifacts/MinimapConcept/PlayerWeaponHud-Minimap.png. The existing decorative frame is a separate layer in PlayerWeaponHud and is unchanged.

## Inspector setup

- Edit NeighbourhoodMap on Prefabs/Players/Player for solo and multiplayer. The older Prefabs/Player also has these bindings. The visible radius controls the compact view. Both views share one cached texture.
- The three house images, DepotGarage, LawnTree and GardenHedge are 256 px square, with Read/Write enabled for the map bake. Keep a transparent surround. Assign house variants on GeneratedProperty. Keep the front of the artwork facing down. Clear Upright Houses to rotate the buildings with their lots.
- Change the two lawn colours, sidewalk and curb widths, house fill, scenery textures and pickup sprite and size on NeighbourhoodMap. The decorative trees use a deterministic layout on empty lawn and do not indicate exact world obstacles.
- MinimapPlayerMarker contains RobotHead and DirectionTriangle. The arrow pivots around the head. The local artwork is white with cyan accents. Other players and AI retain their respective tints.
- CouchPickup is used only for pickups. Numbered destinations retain their navigation styling.

See Artifacts/UIReview/Minimap for the batch review. The screenshots use representative world data and the saved HUD.

