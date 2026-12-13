"""Inspect geometry, FBX round trips and actual robot fit, using headless Blender."""
import bpy,json,math,sys
from pathlib import Path
from mathutils import Vector,Matrix,kdtree
from mathutils.bvhtree import BVHTree
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'Assets/_Project/Models/FlameCouch';R=OUT/'Review'
bpy.ops.wm.open_mainfile(filepath=str(OUT/'FlameCouch.blend'));S=bpy.context.scene
report={};lods=[[o for o in bpy.data.objects if o.type=='MESH' and o.name.endswith('_LOD'+str(l))] for l in range(4)]
for l,obs in enumerate(lods):
 vs=[o.matrix_world@v.co for o in obs for v in o.data.vertices];kd=kdtree.KDTree(len(vs))
 for i,v in enumerate(vs):kd.insert(v,i)
 kd.balance();errors=sorted(kd.find(Vector((-v.x,v.y,v.z)))[2] for v in vs)
 degenerate=sum(p.area<1e-10 for o in obs for p in o.data.polygons)
 bounds=[[min(v[i] for v in vs) for i in range(3)],[max(v[i] for v in vs) for i in range(3)]]
 triangles=[];offset=0
 for o in obs:
  triangles.extend(tuple(offset+k for k in p.vertices) for p in o.data.polygons);offset+=len(o.data.vertices)
 tree=BVHTree.FromPolygons(vs,triangles,all_triangles=True)
 surface_errors=[tree.find_nearest(Vector((-v.x,v.y,v.z)))[3] for v in vs[::max(1,len(vs)//2000)]]
 report['LOD'+str(l)]={'triangles':sum(len(o.data.polygons) for o in obs),'mesh_count':len(obs),'degenerate_faces':degenerate,'bounds_m':bounds,'mirrored_vertex_max_distance_m':errors[-1],'mirrored_vertex_95pct_distance_m':errors[int(.95*len(errors))],'mirrored_surface_max_distance_m':max(surface_errors)}
 assert all(len(o.data.uv_layers)>0 for o in obs)
 assert all(abs(s-1)<1e-5 for o in obs for s in o.scale)
 assert all(abs(a)<1e-5 for o in obs for a in o.rotation_euler)
 assert degenerate==0,(l,degenerate)
for l,obs in enumerate(lods):
 for o in obs:o.hide_render=l!=0;o.hide_set(l!=0)
# Load only the existing player body, without weapons, at its game model scale.
before=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=str(ROOT/'Assets/_Project/Models/CouchGuy/CouchGuy_Redesigned.fbx'))
imported=[o for o in bpy.data.objects if o not in before]
for o in imported:
 if o.type=='ARMATURE':
  o.animation_data_clear()
  for b in o.pose.bones:b.matrix_basis=Matrix.Identity(4)
bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get();copies=[]
prefixes=('Head','Face','Ear','Neck','Torso','Chest','Shoulder','UpperArm','Forearm','Hand','Elbow','Hover','Wrist','Palm','Finger','Thumb')
for o in imported:
 if o.type=='MESH' and o.name.startswith(prefixes) and 'Weapon' not in o.name:
  e=o.evaluated_get(dg);me=bpy.data.meshes.new_from_object(e);me.transform(o.matrix_world);cp=bpy.data.objects.new('Fit_'+o.name,me);S.collection.objects.link(cp);copies.append(cp)
for o in imported:bpy.data.objects.remove(o,do_unlink=True)
bpy.ops.object.select_all(action='DESELECT')
for o in copies:o.select_set(True)
bpy.context.view_layer.objects.active=copies[0];bpy.ops.object.join();robot=bpy.context.object
vs=[v.co for v in robot.data.vertices];lo=Vector([min(v[i] for v in vs) for i in range(3)]);hi=Vector([max(v[i] for v in vs) for i in range(3)])
width=(hi.x-lo.x)*.5;depth=(hi.y-lo.y)*.5;pitch=1.3054
report['robot_fit']={'source':'Assets/_Project/Models/CouchGuy/CouchGuy_Redesigned.fbx','scale':.5,'pose':'unarmed neutral with hover base resting on seat','width_m':width,'depth_m':depth,'seat_pitch_m':pitch,'adjacent_shoulder_clearance_m':pitch-width,'seat_pad_width_m':1.17*1.07,'seat_pad_depth_m':1.38,'outer_arm_inner_x_m':(2.72-.285)*1.07,'outer_robot_extent_x_m':1.5*pitch+width/2}
assert width<1.17*1.07
assert report['robot_fit']['outer_robot_extent_x_m']<report['robot_fit']['outer_arm_inner_x_m']
for i in range(4):
 cp=robot if i==0 else bpy.data.objects.new('Fit_Robot_'+str(i+1),robot.data)
 if i:S.collection.objects.link(cp)
 cp.scale=(.5,.5,.5);cp.location=Vector(((i-1.5)*pitch,-.25,1.15))-Vector(((lo.x+hi.x)*.25,(lo.y+hi.y)*.25,lo.z*.5))
def render(name,loc,target=(0,0,1.55),scale=8.9):
 c=S.camera;c.location=loc;c.rotation_euler=(Vector(target)-c.location).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=scale;S.render.filepath=str(R/(name+'.png'));bpy.ops.render.render(write_still=True)
if 'quick' not in sys.argv:
 render('FourRobotFit',(8,-11,6))
 render('FourRobotFit_Front',(0,-12,3.4));render('FourRobotFit_Side',(12,0,3.4))
# No fit mannequins are saved into the delivered asset.
for l in range(4):
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(OUT/('FlameCouch_LOD%d.fbx'%l)))
 obs=[o for o in bpy.data.objects if o.type=='MESH'];anchors=[o.name for o in bpy.data.objects if o.type=='EMPTY']
 tris=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in obs)
 report['LOD'+str(l)]['fbx_roundtrip_triangles']=tris
 (OUT/'ValidationReport.json').write_text(json.dumps(report,indent=2))
 assert tris==report['LOD'+str(l)]['triangles'],(l,tris)
 for i in range(1,5):assert 'Seat_0'+str(i) in anchors and 'Exhaust_0'+str(i) in anchors
 report['LOD'+str(l)]['fbx_roundtrip_triangles']=tris
(OUT/'ValidationReport.json').write_text(json.dumps(report,indent=2));print('VALIDATED',json.dumps(report),flush=True)
