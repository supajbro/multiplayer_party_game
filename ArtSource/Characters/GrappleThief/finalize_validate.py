import bpy,json,math,bmesh
from pathlib import Path
from mathutils import Vector
R=Path.cwd();O=R/'ArtSource/Characters/GrappleThief';A=R/'Artifacts/GrappleThief';D=R/'Assets/_Project/Models/Thieves/GrappleThief'
bpy.ops.wm.open_mainfile(filepath=str(O/'GrappleThief.blend'));s=bpy.context.scene;rig=bpy.data.objects['GrappleThief_Rig']
# Same metre convention and overall height as the existing 2.34m Couch Guy.
rig.scale=(.915,.915,.915);bpy.context.view_layer.update()
# Source materials carry consistent FBX viewport colors as well as render values.
for m in bpy.data.materials:
 if m.name.startswith('GT_'):m.diffuse_color=m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value
for lod in range(3):
 c=bpy.data.collections['GrappleThief_LOD'+str(lod)];c.hide_viewport=False;c.hide_render=False
 bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
 for o in c.objects:
  o.hide_set(False);o.select_set(True)
  bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.000001)
  bad=[f for f in bm.faces if f.calc_area()<1e-12]
  if bad:bmesh.ops.delete(bm,geom=bad,context='FACES')
  bm.to_mesh(o.data);bm.free();o.data.update()
  bpy.context.view_layer.objects.active=o
  no=o.modifiers.new('Final surface normals','WEIGHTED_NORMAL');no.keep_sharp=True;bpy.ops.object.modifier_apply(modifier=no.name)
 bpy.ops.export_scene.fbx(filepath=str(D/('GrappleThief_LOD%d.fbx'%lod)),use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,use_mesh_modifiers=True,mesh_smooth_type='FACE',apply_unit_scale=True)
 c.hide_render=True;c.hide_viewport=True
# Store finished source with editable components and export collections.
bpy.ops.wm.save_as_mainfile(filepath=str(O/'GrappleThief.blend'))
# Render actual exported LOD0 geometry, instead of the higher density authoring surfaces.
for o in s.objects:
 if o.type=='MESH' and o.get('rig_bone') and not o.name.endswith(('_LOD0','_LOD1','_LOD2')):o.hide_render=True
c=bpy.data.collections['GrappleThief_LOD0'];c.hide_render=False;c.hide_viewport=False
cam=s.camera;cam.data.ortho_scale=3.05
for name,loc in [('Front',(0,-7,2.9)),('Side',(7,.1,2.8)),('Rear',(0,7,2.9)),('ThreeQuarter',(3.9,-6,3.2))]:
 cam.location=loc;cam.rotation_euler=(Vector((0,.12,1.22))-cam.location).to_track_quat('-Z','Y').to_euler();s.render.filepath=str(A/(name+'.png'));bpy.ops.render.render(write_still=True)
# Inspect all exported assets by importing into an empty scene, including skin/UV checks.
reports=[]
for lod in range(3):
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(D/('GrappleThief_LOD%d.fbx'%lod)))
 meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];rigs=[o for o in bpy.context.scene.objects if o.type=='ARMATURE'];assert len(rigs)==1
 bones=set(b.name for b in rigs[0].data.bones);assert {'Root','Torso','Head','Backpack','Hover','Hand_L','Hand_R'}.issubset(bones)
 tri=0;points=[]
 for o in meshes:
  assert len(o.data.uv_layers)>0,o.name
  assert all(abs(sum(g.weight for g in v.groups)-1)<.001 for v in o.data.vertices),o.name
  assert any(m.type=='ARMATURE' for m in o.modifiers),o.name
  o.data.calc_loop_triangles();tri+=len(o.data.loop_triangles);points += [o.matrix_world@v.co for v in o.data.vertices]
  assert all(t.area>1e-12 for t in o.data.loop_triangles),o.name
 height=max(p.z for p in points)-min(p.z for p in points)
 reports.append({'LOD':lod,'triangles':tri,'meshes':len(meshes),'bones':len(bones),'height_m':round(height,4),'uvs':True,'normalized_rigid_skin':True,'nondegenerate':True})
assert reports[0]['triangles']>reports[1]['triangles']>reports[2]['triangles']
(A/'export_validation.json').write_text(json.dumps(reports,indent=2));print('VALIDATED',reports)

