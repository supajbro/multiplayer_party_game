# Jetpack AI

Open JetpackAI.blend in Blender 5.3.1. Keep the repository layout so the relative library link to Assets/_Project/Models/Jetpack/CouchGuys_Jetpack.blend resolves. JetpackSocket instances the original EXPORT - Jetpack collection. The studio and lower detail meshes are hidden in the viewport. Enable only one detail level for rendering.

## Unity

Assets/_Project/Models/JetpackAI/JetpackAI.fbx contains the robot and JetpackSocket. Parent the existing Assets/_Project/Models/Jetpack/CouchGuys_Jetpack.fbx to JetpackSocket with zero local position, identity rotation and unit scale. This preserves the equipment as a single shared asset. The socket is at (0, 0.957, -0.394) metres in character space. The character faces +Z and uses +Y up.

Animate JetpackAI for overall flight. Body controls the torso and carries Head and both Shoulder transforms. Each shoulder carries its Elbow and Hand chain. Rotate the shared pivots so all LODs follow. JetpackSocket is a sibling of Body and can move independently. The flight portrait is a temporary arm and head pose.

Unity 6000.3.11f1 imported a single LODGroup with eight renderers per level. Triangle counts exclude the shared jetpack.

| Level | Triangles |
| --- | ---: |
| LOD0 | 13,684 |
| LOD1 | 8,300 |
| LOD2 | 5,150 |

The FBX importer maps WhiteBody, DarkJoints and DarkVisor to existing Props materials. RacingCyan and Jetpack_Cyan both use Wheelie_Cyan in Unity. Blender uses a separate cyan paint finish for the stripe.

## Review and validation

See Artifacts/JetpackAI for the renders and UnityImport.txt.

1. Established proportions against the existing ear width and pack. The stripe stepped across the crown and the lower torso obscured the outlets from behind.
2. Cut continuous stripe borders into the shell, enlarged the visor and raised the belly. A point appeared on the crown.
3. Smoothed crown height, lengthened the tail, brought the arms inward and adjusted visor shading. The lower lens still looked too straight and the vents sat proud.
4. Curved the lower lens, refined the rear profile and cut six vent recesses. The cut interfered with the chest panel.
5. Isolated the vent cuts, restored the chest assembly, adjusted neck and shoulder surfaces and rounded the chin. Retained the original pack's dimensions and nozzle spacing.

Blender checks covered closed edges, consistent winding, positive signed volume per mesh, nonzero triangle areas, normals, UVs, materials, identity rotations and unit scale. The saved file was reopened to check the library link and export. The isolated headless Unity check verified UVs, normals and external material assignments, and mounted the original jetpack. Both downward exhausts cleared a 0.34 m square by 1 m test volume against all three levels in the resting pose. No gameplay or animated clearance test was performed.
