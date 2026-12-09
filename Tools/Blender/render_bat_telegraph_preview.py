import bpy
from pathlib import Path
root=Path(__file__).resolve().parents[2]
bpy.ops.wm.open_mainfile(filepath=str(root/'ArtSource/Animations/BaseballBatTelegraph/BaseballBat_Telegraph.blend'))
scene=bpy.context.scene
scene.render.resolution_x=600;scene.render.resolution_y=675
output=root/'Artifacts/BatTelegraph/Frames';output.mkdir(parents=True,exist_ok=True)
for i in range(36):
    seconds=min(i/30,1.15)
    scene.frame_set(int(1+seconds*60),subframe=(1+seconds*60)%1)
    scene.render.filepath=str(output/f'{i:03d}.png')
    bpy.ops.render.render(write_still=True)
