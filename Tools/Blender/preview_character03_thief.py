from pathlib import Path
import bpy
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2]
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSource/Characters/Character03Thief/Character03_Thief.blend'))
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=24
scene.render.resolution_x=1000;scene.render.resolution_y=1100;scene.render.resolution_percentage=100
if not scene.world:scene.world=bpy.data.worlds.new('Preview world')
scene.world.color=(.25,.25,.25)
for pos,power in [((3,-4,5),500),((-4,-2,3),250),((1,4,4),400)]:
 bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=power;o.data.size=4;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add();cam=bpy.context.object;scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=2.65
for name,pos,target,scale in [('Front',(2,-6,2.1),(0,0,1.05),2.65),('Back',(-3,5,2.5),(0,0,1.05),2.65),('FaceFront',(0,-4,1.75),(0,0,1.65),.85),('FaceSide',(4,-3,1.8),(0,0,1.65),.85)]:
 cam.data.ortho_scale=scale
 cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
 scene.render.filepath=str(ROOT/f'Artifacts/Character03Thief/{name}.png');bpy.ops.render.render(write_still=True)
