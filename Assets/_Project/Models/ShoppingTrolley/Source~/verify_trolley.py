import bpy,bmesh,json,math
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
OUT=Path(__file__).resolve().parents[1]
bpy.ops.wm.open_mainfile(filepath=str(OUT/'Source~'/'ShoppingTrolley_Studio.blend'))
asset=bpy.data.collections['ShoppingTrolley_EXPORT'];refs=bpy.data.collections['RobotFit_RENDER_ONLY']
def bvh(o):
 return BVHTree.FromPolygons([o.matrix_world@v.co for v in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons])
checks={};trees={o.name:bvh(o) for o in asset.objects if o.type=='MESH'}
intersections={};grip_contacts=[]
for role in ['Rider','Pusher']:
 hits=[]
 for o in refs.objects:
  if not o.name.startswith('Fit_'+role+'_'):continue
  t=bvh(o)
  for name in ['Basket','Frame']:
   pairs=t.overlap(trees[name])
   if pairs:
    # The silver shaft runs inside the rubber grip. Contact with that hidden shaft at a hand is intentional.
    frame=bpy.data.objects[name];ok=role=='Pusher' and '_Hand_' in o.name and name=='Frame'
    if ok:
     for _,fi in pairs:
      p=frame.matrix_world@frame.data.polygons[fi].center
      if not (abs(p.x)<.49 and abs(p.y-1.09)<.05 and abs(p.z-1.45)<.05):ok=False;break
    row={'robot_mesh':o.name,'trolley_mesh':name,'triangle_pairs':len(pairs)}
    (grip_contacts if ok else hits).append(row)
 intersections[role]=hits
checks['robot_surface_intersections']=intersections
checks['intentional_hand_contact_with_grip_shaft']=grip_contacts
checks['mesh_health']=[]
for o in asset.objects:
 if o.type!='MESH':continue
 bm=bmesh.new();bm.from_mesh(o.data)
 checks['mesh_health'].append({'name':o.name,'triangles':len(bm.faces),'boundary_edges':sum(e.is_boundary for e in bm.edges),'nonmanifold_edges':sum(not e.is_manifold for e in bm.edges),'zero_area_faces':sum(f.calc_area()<1e-10 for f in bm.faces),'uv_layers':len(o.data.uv_layers),'scale':list(o.scale)})
 bm.free()
before={o.name:{'parent':o.parent.name if o.parent else None,'world_position':list(o.matrix_world.translation)} for o in asset.objects}
verts=[o.matrix_world@v.co for o in asset.objects if o.type=='MESH' for v in o.data.vertices]
checks['bounds_m']={'min':[min(v[i] for v in verts) for i in range(3)],'max':[max(v[i] for v in verts) for i in range(3)]}
checks['wheel_pivots']=[]
for label in ['FL','FR','RL','RR']:
 w=bpy.data.objects['Wheel_'+label];s=w.parent
 checks['wheel_pivots'].append({'wheel':w.name,'parent':s.name,'world_center':list(w.matrix_world.translation),'local_axle_axis':[1,0,0],'swivel_world_pivot':list(s.matrix_world.translation),'local_steering_axis':[0,0,1]})
# Validate the actual delivery FBX independently of source.
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(OUT/'ShoppingTrolley.fbx'),use_anim=False)
after={o.name:{'parent':o.parent.name if o.parent else None,'world_position':list(o.matrix_world.translation)} for o in bpy.context.scene.objects}
checks['fbx_roundtrip']={'object_count':len(after),'expected_count':len(before),'missing_names':sorted(set(before)-set(after)),'extra_names':sorted(set(after)-set(before)),'parent_mismatches':[n for n in before if n in after and before[n]['parent']!=after[n]['parent']],'max_pivot_error_m':max((Vector(before[n]['world_position'])-Vector(after[n]['world_position'])).length for n in before if n in after),'triangle_count':sum(len(o.data.polygons) for o in bpy.context.scene.objects if o.type=='MESH')}
checks['passed']=not any(intersections.values()) and all(not (r['boundary_edges'] or r['nonmanifold_edges'] or r['zero_area_faces']) for r in checks['mesh_health']) and not checks['fbx_roundtrip']['missing_names'] and not checks['fbx_roundtrip']['parent_mismatches'] and checks['fbx_roundtrip']['max_pivot_error_m']<.00001
(OUT/'Validation.json').write_text(json.dumps(checks,indent=2))
print(json.dumps(checks,indent=2))
