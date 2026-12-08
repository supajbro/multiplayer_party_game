"""Explicit Blender background authoring. New art only; existing trees are untouched."""
from pathlib import Path
import bpy, math, random, json
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/_Project/Models/Environment/WoodlandVerge'
SOURCE = ROOT / 'ArtSource/Environment/WoodlandVerge'
for path in (OUT, SOURCE): path.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
stats = []

def export(obj):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=str(OUT / (obj.name + '.fbx')), use_selection=True,
        object_types={'MESH'}, axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
        bake_space_transform=False, add_leaf_bones=False, bake_anim=False)
    stats.append({'name': obj.name, 'triangles': sum(len(p.vertices)-2 for p in obj.data.polygons),
        'size_m': list(obj.dimensions), 'vertices': len(obj.data.vertices)})

for variant, count, maxheight in [('BroadGrass', 28, .68), ('WispyGrass', 32, 1.05), ('SeedGrass', 21, .95)]:
    rng = random.Random(801 + len(stats))
    vertices, faces, heights = [], [], []
    def blade_point(p, h):
        vertices.append(p); heights.append(h); return len(vertices)-1
    for blade in range(count):
        angle = rng.random()*math.tau
        radius = math.sqrt(rng.random())*.43
        root = Vector((math.cos(angle)*radius, math.sin(angle)*radius, -.025))
        direction = Vector((math.cos(angle+.4), math.sin(angle+.4), 0))
        side = Vector((-direction.y, direction.x, 0))
        h = maxheight*rng.uniform(.48, 1)
        width = rng.uniform(.018, .038) if variant != 'BroadGrass' else rng.uniform(.03,.055)
        bend = rng.uniform(.16,.42)
        a=blade_point(root-side*width,0); b=blade_point(root+side*width,0)
        middle=root+Vector((0,0,h*.53))+direction*bend*.25
        c=blade_point(middle-side*width*.68,.53); d=blade_point(middle+side*width*.68,.53)
        tip=root+Vector((0,0,h))+direction*bend
        e=blade_point(tip,1)
        faces.extend([(a,b,d,c),(c,d,e)])
        if variant=='SeedGrass' and blade % 2==0:
            # Tiny tapered seed head: silhouette geometry, no alpha texture.
            for k in range(3):
                p=tip+Vector((0,0,.035*k))
                a=blade_point(p-side*.022,.95);b=blade_point(p+side*.022,.95)
                c=blade_point(p+Vector((0,0,.045)),1)
                faces.append((a,b,c))
    mesh=bpy.data.meshes.new(variant);mesh.from_pydata(vertices, [], faces);mesh.update()
    obj=bpy.data.objects.new(variant,mesh);scene.collection.objects.link(obj)
    uv=mesh.uv_layers.new(name='BladeHeight')
    colors=mesh.color_attributes.new(name='Colour',type='FLOAT_COLOR',domain='CORNER')
    for poly in mesh.polygons:
        tint=rng.uniform(.86,1.12)
        for li in poly.loop_indices:
            vi=mesh.loops[li].vertex_index
            uv.data[li].uv=(.5,heights[vi])
            colors.data[li].color=(tint,tint,tint,1)
    export(obj)

for i in range(2):
    rng=random.Random(220+i)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1)
    obj=bpy.context.object;obj.name='VergeRock_'+str(i+1)
    for v in obj.data.vertices:
        f=rng.uniform(.85,1.15)
        v.co.x*=.8*f;v.co.y*=.6*f
        v.co.z=max(-.12,v.co.z*.5*f+.18)
    obj.data.update();export(obj)

# Save editable Blender source with a simple separated asset lineup.
for i,obj in enumerate(list(scene.objects)): obj.location.x=i*2.5
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'WoodlandVerge.blend'))
(SOURCE/'ModelStatistics.json').write_text(json.dumps(stats,indent=2))
print('WOODLAND_MODELS '+json.dumps(stats))
