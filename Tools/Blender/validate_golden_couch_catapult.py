"""Pose sweep, round-trip FBX checks and a four-player visual fit review."""
import bpy, json, math
from pathlib import Path
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/_Project/Models/GoldenCouchCatapult'
bpy.ops.wm.open_mainfile(filepath=str(OUT/'GoldenCouchCatapult.blend'))
S=bpy.context.scene;rig=bpy.data.objects['GCC_Rig'];rig.animation_data.action=None
def pose(p,y=0):
    rig['launch_angle_deg']=p;rig['direction_deg']=y;rig.update_tag();bpy.context.view_layer.update()
def tree(o):
    e=o.evaluated_get(bpy.context.evaluated_depsgraph_get());m=e.to_mesh()
    t=BVHTree.FromPolygons([e.matrix_world@v.co for v in m.vertices],[p.vertices[:] for p in m.polygons]);e.to_mesh_clear();return t
max_error=0;min_overlap=99;min_clearance=99;collisions=[]
for p in range(-15,61,5):
    for yaw in [0,90,180,270]:
        pose(p,yaw);b=rig.pose.bones
        for side in ['L','R']:
            arm=b['Arm_'+side];couch=b['Couch'];barrel=b['Barrel_'+side];rod=b['Rod_'+side]
            max_error=max(max_error,((arm.matrix@Vector((0,0,1.88)))-couch.matrix.translation-Vector(((-1 if side=='L' else 1)*1.82*math.cos(math.radians(yaw)),(-1 if side=='L' else 1)*1.82*math.sin(math.radians(yaw)),0))).length)
            length=(rod.matrix.translation-barrel.matrix.translation).length
            min_overlap=min(min_overlap,1.14+1.2-length)
        if yaw==0:
            for side in ['L','R']:
                arm=tree(bpy.data.objects['GCC_Arm_'+side])
                for comp in ['Barrel_','Rod_']:
                    count=len(arm.overlap(tree(bpy.data.objects['GCC_'+comp+side])))
                    if count:collisions.append({'pitch':p,'parts':['Arm_'+side,comp+side],'triangle_pairs':count})
            e=bpy.data.objects['GCC_Couch'].evaluated_get(bpy.context.evaluated_depsgraph_get());m=e.to_mesh()
            min_clearance=min(min_clearance,min((e.matrix_world@v.co).z for v in m.vertices)-1.54);e.to_mesh_clear()
assert max_error<1e-4,max_error
assert min_overlap>.15,min_overlap
assert min_clearance>.4,min_clearance
assert not collisions,collisions
report={'sampled_poses':64,'max_upper_hinge_error_m':max_error,'minimum_piston_overlap_m':min_overlap,'minimum_couch_to_turntable_vertical_clearance_m':min_clearance,'nonmating_arm_piston_surface_intersections':collisions}
pose(0)
# Bring in actual project robots at the player's 0.5 model scale, for review only.
before=set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=str(ROOT/'Assets/_Project/Models/CouchGuy/CouchGuy_Redesigned.fbx'))
imported=[o for o in bpy.data.objects if o not in before]
for o in imported:
    if o.type=='ARMATURE':
        o.animation_data_clear()
        for b in o.pose.bones:b.matrix_basis=Matrix.Identity(4)
bpy.context.view_layer.update()
prefixes=('Head','Face','Ear','Neck','Torso','Chest','Shoulder','UpperArm','Forearm','Hand','Elbow','Hover','Wrist','Palm','Finger','Thumb')
copies=[];dg=bpy.context.evaluated_depsgraph_get()
for o in imported:
    if o.type=='MESH' and o.name.startswith(prefixes) and 'Weapon' not in o.name:
        e=o.evaluated_get(dg);m=bpy.data.meshes.new_from_object(e);m.transform(o.matrix_world)
        cp=bpy.data.objects.new('Fit_'+o.name,m);S.collection.objects.link(cp);copies.append(cp)
for o in imported:bpy.data.objects.remove(o,do_unlink=True)
bpy.ops.object.select_all(action='DESELECT')
for o in copies:o.select_set(True)
bpy.context.view_layer.objects.active=copies[0];bpy.ops.object.join();robot=bpy.context.object
coords=[v.co for v in robot.data.vertices]
lo=Vector([min(v[i] for v in coords) for i in range(3)]);hi=Vector([max(v[i] for v in coords) for i in range(3)])
width=(hi.x-lo.x)*.5
report['robot_fit']={'source':'CouchGuy_Redesigned.fbx','player_model_scale':.5,'robot_width_m':width,'seat_pitch_m':1.22,'adjacent_clearance_m':1.22-width,'seating_centers_couch_local':[[-1.83,-.18,.80],[-.61,-.18,.80],[.61,-.18,.80],[1.83,-.18,.80]]}
assert width<1.22,width
robots=[]
for i,x in enumerate([-1.83,-.61,.61,1.83]):
    cp=robot if i==0 else bpy.data.objects.new('Fit_Robot_'+str(i+1),robot.data)
    if i:S.collection.objects.link(cp)
    cp.scale=(.5,.5,.5)
    # Centre the robot depth in the seat and put the hover base on the cushion.
    local=Vector((x,-.18,.80))-Vector(((lo.x+hi.x)*.25,(lo.y+hi.y)*.25,lo.z*.5))
    cp.location=rig.pose.bones['Couch'].matrix@local;robots.append(cp)
S.camera.location=(9,-12,8);S.camera.rotation_euler=(Vector((0,-.15,2.5))-S.camera.location).to_track_quat('-Z','Y').to_euler()
S.render.filepath=str(OUT/'Review/FourRobotFit.png');bpy.ops.render.render(write_still=True)
S.camera.location=(0,-15,5);S.camera.rotation_euler=(Vector((0,-.15,2.5))-S.camera.location).to_track_quat('-Z','Y').to_euler()
S.render.filepath=str(OUT/'Review/FourRobotFit_Front.png');bpy.ops.render.render(write_still=True)
# A new scene verifies the file really imports independently of source drivers.
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(OUT/'GoldenCouchCatapult.fbx'))
fbrig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
report['fbx_roundtrip_bones']=list(fbrig.pose.bones.keys())
report['fbx_roundtrip_actions']=[a.name for a in bpy.data.actions]
assert len(fbrig.pose.bones)==9
assert (fbrig.data.bones['Couch'].head_local-fbrig.data.bones['Arm_L'].head_local).length>1.8
(OUT/'MechanicalValidation.json').write_text(json.dumps(report,indent=2))
print('MECHANICAL_VALIDATION',json.dumps(report),flush=True)
