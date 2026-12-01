import bpy
from mathutils import Vector
from pathlib import Path
OUT=Path(__file__).resolve().parents[1]
bpy.ops.wm.open_mainfile(filepath=str(OUT/'Source~'/'ShoppingTrolley_Studio.blend'))
s=bpy.context.scene;c=s.camera;c.location=(0,10,1.55);c.rotation_euler=(Vector((0,.05,.77))-c.location).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=2.75
s.render.filepath=str(OUT/'Renders'/'03_Rear.png');bpy.ops.render.render(write_still=True)
