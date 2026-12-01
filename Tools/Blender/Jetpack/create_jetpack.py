"""Explicit offline authoring. Run Blender -b --python this_file -- 1|2|3|4.
No import hooks; no player assets are modified. Metres; Blender -Y forward.
"""
import bpy, bmesh, math, sys, json
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[3]
OUT=ROOT/'Assets/_Project/Models/Jetpack'
PASS=int(sys.argv[sys.argv.index('--')+1])
OUT.mkdir(parents=True,exist_ok=True)
REVIEW=OUT/'Review'; REVIEW.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
# Append source materials verbatim and use the source robot as a hidden fit reference.
with bpy.data.libraries.load(str(ROOT/'Assets/_Project/Models/CouchGuy/CouchGuy_Redesigned.blend'),link=False) as (src,dst):
    dst.objects=[n for n in src.objects if not n.startswith(('Studio','Weapon','CouchGuy_HeroCamera'))]
reference=bpy.data.collections.new('REFERENCE_ONLY - original robot, excluded from FBX')
bpy.context.scene.collection.children.link(reference)
for o in dst.objects:
    if o: reference.objects.link(o)
for o in reference.objects:
    if o.animation_data: o.animation_data_clear()
    if o.type=='ARMATURE': o.data.pose_position='REST'
reference.hide_render=True
white=bpy.data.materials['WhiteBody']; dark=bpy.data.materials['DarkJoints']
silver=bpy.data.materials['WarmWhitePanels']
cyan=bpy.data.materials.new('Jetpack_Cyan'); cyan.use_nodes=True
p=next(n for n in cyan.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
p.inputs['Base Color'].default_value=(.005,.72,.9,1)
p.inputs['Metallic'].default_value=.15; p.inputs['Roughness'].default_value=.23
p.inputs['Emission Color'].default_value=(0,.85,1,1); p.inputs['Emission Strength'].default_value=2.3 if PASS<3 else 1.6
cyan.diffuse_color=(0,.85,1,1)
assets=bpy.data.collections.new('EXPORT - Jetpack'); bpy.context.scene.collection.children.link(assets)
def move(o,col=assets):
    for c in list(o.users_collection): c.objects.unlink(o)
    col.objects.link(o)
def empty(name,loc,parent=None):
    o=bpy.data.objects.new(name,None); assets.objects.link(o);o.location=loc;o.parent=parent
    o.empty_display_size=.06;o.empty_display_type='ARROWS';return o
mount=(0,.535,1.04) if PASS<3 else (0,.49,1.06)
root=empty('Jetpack_Mount',(0,0,0))
root['mount_blender_player_space_m']=list(mount)
root['mount_unity_player_space_m']=[0,mount[2],-mount[1]]
root['forward']='Unity +Z player forward; pack projects toward -Z; +Y up'
root['description']='Iteration 5 reference. Mount origin at inner attachment face.'
def finish(o,name,mat,bevel=0,weighted=True):
    o.name=name; move(o);o.data.materials.append(mat)
    bpy.context.view_layer.objects.active=o
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        mod=o.modifiers.new('Soft manufactured edge','BEVEL');mod.width=bevel;mod.segments=3
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for f in o.data.polygons:f.use_smooth=True
    if weighted:
        mod=o.modifiers.new('Weighted surface normals','WEIGHTED_NORMAL');mod.keep_sharp=True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    else:
        for f in o.data.polygons:
            if len(f.vertices)>4:f.use_smooth=False
    o.parent=root
    return o
def box(name,loc,dim,mat,bev):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.scale=dim
    return finish(o,name,mat,bev)
def mesh(name,verts,faces,mat,bev=0,weighted=True):
    m=bpy.data.meshes.new(name);m.from_pydata(verts,[],faces);m.update()
    bm=bmesh.new();bm.from_mesh(m);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(m);bm.free()
    o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    return finish(o,name,mat,bev,weighted)
def shield(name,poly,yback,yfront,mat,bev):
    n=len(poly);v=[(x,y,z) for y in (yback,yfront) for x,z in poly]
    f=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return mesh(name,v,f,mat,bev)
def lathe(name,x,y,profile,mat,n=24,closed=False):
    v=[(x+r*math.cos(i*math.tau/n),y+r*math.sin(i*math.tau/n),z) for r,z in profile for i in range(n)]
    f=[]
    for k in range(len(profile)-1):
        for i in range(n):j=(i+1)%n;f.append((k*n+i,k*n+j,(k+1)*n+j,(k+1)*n+i))
    if closed:
        k=len(profile)-1
        for i in range(n):j=(i+1)%n;f.append((k*n+i,k*n+j,j,i))
    else:
        f += [tuple(reversed(range(n))),tuple(range((len(profile)-1)*n,len(profile)*n))]
    return mesh(name,v,f,mat,weighted=PASS==1)
width=1.0 if PASS==1 else .88
depth=.39 if PASS==1 else .33
spacing=.285 if PASS==1 else .25
# Minimal rounded centre shield, broad shoulders and a taper into the thruster gap.
poly=[(-.31,.29),(.31,.29),(.335,.21),(.21,-.20),(.14,-.27),(-.14,-.27),(-.21,-.20),(-.335,.21)]
if PASS>=2:poly=[(x*.90,z*.94) for x,z in poly]
shield('Core_Graphite',[(x*1.12,z*1.06) for x,z in poly],.018,depth-.065,dark,.045)
shield('Shell_Centre',poly,.07,depth,white,.052 if PASS<3 else .06)
for sign,side in ((-1,'L'),(1,'R')):
    x=sign*spacing
    # A compact domed shoulder cowl: elliptical rings taper into the nozzle collar.
    prof=[(.115,-.16),(.165,-.11),(.185,.03),(.173,.16),(.125,.265),(.055,.29)]
    if PASS>=2:prof=[(.121,-.155),(.15,-.14),(.17,-.09),(.18,-.015),(.178,.08),(.157,.17),(.12,.235),(.065,.27),(.025,.275)]
    if PASS==1:prof=[(r*1.12,z) for r,z in prof]
    n=24 if PASS==4 else 20;v=[(x+r*math.cos(i*math.tau/n),.16+r*.80*math.sin(i*math.tau/n),z) for r,z in prof for i in range(n)]
    f=[tuple(reversed(range(n))),tuple(range((len(prof)-1)*n,len(prof)*n))]
    for k in range(len(prof)-1):
        for i in range(n):j=(i+1)%n;f.append((k*n+i,k*n+j,(k+1)*n+j,(k+1)*n+i))
    mesh('Shell_Cowl_'+side,v,f,silver if PASS<3 else white,weighted=PASS==1)
    box('Mount_Tab_'+side,(sign*.19,.045,.285),(.105,.10,.20 if PASS==1 else .135),dark,.035)
    pieces=[]
    body=[(.129,-.13),(.144,-.15),(.144,-.18),(.125,-.20),(.13,-.31),(.146,-.335),(.146,-.36),(.112,-.36),(.108,-.335),(.108,-.25)]
    if PASS>=3:body=[(.129,-.13),(.144,-.15),(.144,-.18),(.137,-.20),(.137,-.31),(.146,-.335),(.146,-.36),(.112,-.36),(.108,-.335),(.108,-.25)]
    pieces.append(lathe('Thruster_'+side,x,.17,body,dark,closed=PASS>=3))
    ring=[(.109,-.348),(.122,-.352),(.124,-.36),(.116,-.369),(.094,-.369),(.087,-.361),(.09,-.35)]
    if PASS>=2:ring=[(.12,-.351),(.147,-.354),(.147,-.363),(.137,-.371),(.10,-.371),(.09,-.363),(.09,-.351)]
    if PASS==4:ring=[(.126,-.351),(.147,-.354),(.147,-.363),(.140,-.371),(.122,-.371),(.116,-.363),(.116,-.351)]
    pieces.append(lathe('Exhaust_Ring_'+side,x,.17,ring,cyan,closed=PASS>=3))
    pieces.append(lathe('Exhaust_Recess_'+side,x,.17,[(.087,-.337),(.087,-.345)],dark))
    # Merge only within each thruster; each remains independently animatable.
    bpy.ops.object.select_all(action='DESELECT')
    for o in pieces:o.select_set(True)
    bpy.context.view_layer.objects.active=pieces[0];bpy.ops.object.join();o=pieces[0]
    bpy.context.scene.cursor.location=(x,.17,-.145);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    e=empty('Exhaust_Origin_'+side,(0,0,-.224),o)
    # Empty local +Z is the outward exhaust direction.
    e.rotation_euler=(math.pi,0,0)
box('Indicator_Bezel',(0,depth+.008,.12),(.255,.035,.085),dark,.025)
box('Energy_Indicator',(0,depth+.030,.12),(.191,.016,.034 if PASS<3 else .030),cyan,.012)
box('Attachment_Pad',(0,.012,0),(.36,.024,.33),dark,.045)
empty('Attachment_Origin',(0,0,0),root)
if PASS>=3:
    # Provide UVs for later decals/material edits; no texture dependencies.
    bpy.ops.object.select_all(action='DESELECT')
    for o in assets.objects:
        if o.type=='MESH':o.select_set(True);bpy.context.view_layer.objects.active=o
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(island_margin=.02);bpy.ops.object.mode_set(mode='OBJECT')
scene=bpy.context.scene;scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
scene.render.resolution_x=900;scene.render.resolution_y=900;scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Jetpack Studio');scene.world.color=(.17,.17,.17)
scene.view_settings.view_transform='AgX'
studio=bpy.data.collections.new('STUDIO - excluded from FBX');scene.collection.children.link(studio)
def aim(o,pt):o.rotation_euler=(Vector(pt)-o.location).to_track_quat('-Z','Y').to_euler()
def light(name,loc,power,size):
    d=bpy.data.lights.new(name,'AREA');d.energy=power;d.shape='DISK';d.size=size
    o=bpy.data.objects.new(name,d);studio.objects.link(o);o.location=loc;aim(o,(0,.1,0))
light('Key',(-2,3,3),220,3);light('Fill',(3,2,1),140,3);light('Rim',(-1,-2,2),260,2)
d=bpy.data.cameras.new('Review_Camera');cam=bpy.data.objects.new('Review_Camera',d);studio.objects.link(cam);scene.camera=cam;d.type='ORTHO'
def render(name,loc,target=(0,.16,-.02),scale=1.25):
    cam.location=loc;aim(cam,target);d.ortho_scale=scale
    scene.render.filepath=str(REVIEW/name);bpy.ops.render.render(write_still=True)
render('Pass_%02d_Perspective.png'%PASS,(1.15,2.3,.80))
render('Pass_%02d_Side.png'%PASS,(2.5,.18,.10))
if PASS>=2:
    root.location=mount;reference.hide_render=False
    render('Pass_%02d_Mounted_Rear.png'%PASS,(3,6,2.9),(0,.1,1.20),3.05)
    render('Pass_%02d_Mounted_Side.png'%PASS,(5,0,1.9),(0,.12,1.20),3.05)
    reference.hide_render=True;root.location=(0,0,0)
if PASS>=3:
    render('Final_Rear.png',(0,3,0),scale=1.12)
    render('Final_Front_Attachment.png',(0,-3,0),scale=1.12)
    render('Final_Side.png',(3,.16,0),scale=1.12)
    render('Final_Perspective.png',(1.15,2.3,.80),scale=1.18)
    render('Final_Exhaust.png',(.8,2,-1.4),scale=1.18)
    # Mounted renders use a read-only appended robot and never export it.
    root.location=mount;reference.hide_render=False
    render('Final_Mounted_Rear.png',(3,6,2.9),(0,.1,1.20),3.05)
    render('Final_Mounted_Side.png',(5,0,1.9),(0,.12,1.20),3.05)
    reference.hide_render=True;root.location=(0,0,0)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='DESELECT')
    for o in assets.objects:o.select_set(True)
    bpy.context.view_layer.objects.active=root
    # Dedicated export_jetpack.py writes the final Unity basis after finalization.
    reference.hide_viewport=True
    cam.location=(1.15,2.3,.80);aim(cam,(0,.16,-.02));d.ortho_scale=1.18
    scene.render.filepath=str(REVIEW/'Final_Perspective.png')
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'CouchGuys_Jetpack.blend'))
stats={'pass':PASS,'meshes':len([o for o in assets.objects if o.type=='MESH']),'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in assets.objects if o.type=='MESH'),'vertices':sum(len(o.data.vertices) for o in assets.objects if o.type=='MESH'),'mount_blender':mount}
(REVIEW/('Pass_%02d_stats.json'%PASS)).write_text(json.dumps(stats,indent=2))
print('JETPACK_STATS',stats)
