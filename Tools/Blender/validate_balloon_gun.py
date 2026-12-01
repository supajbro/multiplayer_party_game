"""Read-only FBX roundtrip check and packed LOD renders, run in Blender batch mode."""
import bpy, json
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'ArtSource/Weapons/BalloonGun'
bpy.ops.wm.open_mainfile(filepath=str(OUT/'BalloonGun.blend'))
for name in ('BalloonGun_GripPivot','InflatedBalloon_StringPivot'):
    for o in bpy.data.objects[name].children_recursive:o.hide_render=True
before=set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=str(ROOT/'Assets/_Project/Models/Weapons/BalloonGun/BalloonGun.fbx'))
imported=set(bpy.data.objects)-before
meshes=[o for o in imported if o.type=='MESH']
for o in meshes:
    for i,m in enumerate(o.data.materials):
        original=bpy.data.materials.get(m.name.split('.')[0])
        if original:o.data.materials[i]=original
    o.hide_render=not o.name.endswith('LOD0')
camera=bpy.data.objects['PresentationCamera'];camera.location=(-1.05,-.72,.58)
camera.rotation_euler=(Vector((0,-.09,.1))-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.ortho_scale=.79
scene=bpy.context.scene
for level in (0,1):
    for o in meshes:o.hide_render=not o.name.endswith('LOD'+str(level))
    scene.render.filepath=str(OUT/('Export_LOD'+str(level)+'.png'));bpy.ops.render.render(write_still=True)
report={}
for name in ('BalloonGun','InflatedBalloon'):
    if name=='InflatedBalloon':
        before=set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=str(ROOT/'Assets/_Project/Models/Weapons/BalloonGun/InflatedBalloon.fbx'))
        meshes=[o for o in set(bpy.data.objects)-before if o.type=='MESH']
    points=[o.matrix_world@Vector(v) for o in meshes if o.name.endswith('LOD0') for v in o.bound_box]
    report[name]={'blender_bounds_min':[min(p[i] for p in points) for i in range(3)],
        'blender_bounds_max':[max(p[i] for p in points) for i in range(3)]}
(OUT/'FBXRoundtrip.json').write_text(json.dumps(report,indent=2))
print('ROUNDTRIP',report)
