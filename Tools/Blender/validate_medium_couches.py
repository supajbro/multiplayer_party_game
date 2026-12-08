"""Headless FBX round-trip checks and a preview of the exported LOD0 meshes."""
from pathlib import Path
import bpy, json, math
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/_Project/Models/Couch/Medium'
REVIEW=ROOT/'Tools/Blender/Exports/MediumCouches'
SOURCE=ROOT/'ArtSource/Couches/Medium'
bpy.ops.wm.open_mainfile(filepath=str(SOURCE/'medium_couch_03_sunset_club.blend'),load_ui=False)
scene=bpy.context.scene
atlas=bpy.data.materials['MC_SharedUpholsteryAtlas']
for col in list(bpy.data.collections):
    if col.name.startswith('MODEL '):
        for o in list(col.objects):bpy.data.objects.remove(o,do_unlink=True)
        bpy.data.collections.remove(col)
checks=[];roots=[];errors=[]
for i,path in enumerate(sorted(OUT.glob('*.fbx'))):
    before=set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path),use_anim=False)
    imported=set(bpy.data.objects)-before
    meshes=sorted((o for o in imported if o.type=='MESH'),key=lambda o:o.name)
    assert len(meshes)==3,(path.name,len(meshes))
    entry={'file':path.name,'lods':[],'missing_texture_files':[]}
    for o in meshes:
        assert o.name.endswith(('LOD0','LOD1','LOD2')),o.name
        assert len(o.data.materials)==1,(o.name,len(o.data.materials))
        assert len(o.data.uv_layers)==1,o.name
        assert all(math.isfinite(v) for vertex in o.data.vertices for v in vertex.co),o.name
        assert all(math.isfinite(v) and -.0001<=v<=1.0001 for uv in o.data.uv_layers.active.data for v in uv.uv),o.name
        assert not o.data.validate(),o.name
        o.data.calc_loop_triangles()
        bounds=[o.matrix_world@Vector(c) for c in o.bound_box]
        dims=[max(v[j] for v in bounds)-min(v[j] for v in bounds) for j in range(3)]
        assert 2.5<dims[0]<2.9,(o.name,dims)
        assert abs(min(v.z for v in bounds))<.002,(o.name,min(v.z for v in bounds))
        entry['lods'].append({'name':o.name,'triangles':len(o.data.loop_triangles),'dimensions_m':dims,'material_slots':len(o.data.materials),'uv_layers':len(o.data.uv_layers)})
        for mat in o.data.materials:
            if mat and mat.use_nodes:
                for n in mat.node_tree.nodes:
                    if n.type=='TEX_IMAGE' and n.image:
                        f=Path(bpy.path.abspath(n.image.filepath))
                        if not f.exists():entry['missing_texture_files'].append(str(f))
        o.hide_render=not o.name.endswith('LOD0')
        # Same atlas shading used for the source renders, on exported geometry.
        o.data.materials.clear();o.data.materials.append(atlas)
    assert not entry['missing_texture_files'],entry['missing_texture_files']
    tris=[lod['triangles'] for lod in entry['lods']]
    assert tris[0]>tris[1]>tris[2],tris
    root=next(o for o in imported if o.type=='EMPTY' and o.parent is None)
    assert root.location.length<.0001,root.location
    root.location.x=i*3.35
    root.rotation_euler.z=math.radians(-10)
    roots.append(root);checks.append(entry)

labelmat=bpy.data.materials.new('Review label brown');labelmat.use_nodes=True
labelbs=next(n for n in labelmat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
labelbs.inputs['Base Color'].default_value=(.12,.075,.035,1)
labelbs.inputs['Roughness'].default_value=.9
for light in [o for o in scene.objects if o.type=='LIGHT']:
    light.location.x+=3.35;light.data.size=7;light.data.energy*=1.5
    light.rotation_euler=(Vector((3.35,0,.6))-light.location).to_track_quat('-Z','Y').to_euler()
for i,label in enumerate(('01  CHESTERFIELD','02  HARBOUR CHAISE','03  SUNSET CLUB')):
    text=bpy.data.curves.new(label,'FONT');text.body=label;text.size=.17;text.align_x='CENTER';text.extrude=.001
    obj=bpy.data.objects.new(label,text);scene.collection.objects.link(obj)
    obj.location=(i*3.35,-1.32,.005);text.materials.append(labelmat)

camera=scene.camera
camera.location=(3.35,-8,5.5)
camera.rotation_euler=(Vector((3.35,-.1,.62))-camera.location).to_track_quat('-Z','Y').to_euler()
camera.data.ortho_scale=10.2
scene.render.resolution_x=2100;scene.render.resolution_y=900;scene.render.resolution_percentage=100
scene.cycles.samples=48
scene.render.filepath=str(REVIEW/'medium_couches_contact_sheet.png')
bpy.ops.render.render(write_still=True)
result={'status':'PASS','tool':'Blender '+bpy.app.version_string,'checks':'FBX reimport; three descending LODs; finite vertices and UVs; valid mesh indices; one atlas material; metre-scale bounds; floor pivot; no missing linked textures','models':checks,'unity_validation':'Not run: model-only delivery; no Unity Editor or prefab integration.'}
(REVIEW/'validation.json').write_text(json.dumps(result,indent=2))
print('MEDIUM_COUCHES_VALIDATION_PASS',json.dumps(result),flush=True)
