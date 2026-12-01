"""Explicit, offline authoring only. Blender --background --python this_file -- 1|2|3|4|5.
Writes only the new BalloonGun assets; never runs from Unity import callbacks.
Blender axes: -Y forward, Z up. FBX: Unity +Z forward, +Y up, metres.
"""
import bpy, bmesh, math, sys, json
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'ArtSource/Weapons/BalloonGun'
MODEL = ROOT / 'Assets/_Project/Models/Weapons/BalloonGun'
OUT.mkdir(parents=True, exist_ok=True)
MODEL.mkdir(parents=True, exist_ok=True)
PASS = int(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else 1
EXPORT_ONLY = '--export-only' in sys.argv
BLEND = OUT / 'BalloonGun.blend'

def material(name, color, rough=.3, metal=0):
    m=bpy.data.materials.new(name); m.diffuse_color=(*color,1); m.use_nodes=True
    p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=(*color,1)
    p.inputs['Roughness'].default_value=rough; p.inputs['Metallic'].default_value=metal
    return m

def finish(o,name,mat,bevel=0):
    o.name=name; o.data.materials.append(mat)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        mod=o.modifiers.new('Soft molded edges','BEVEL'); mod.width=bevel; mod.segments=3
        bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier=mod.name)
    for p in o.data.polygons: p.use_smooth=True
    if bevel:
        mod=o.modifiers.new('Panel normals','WEIGHTED_NORMAL'); mod.keep_sharp=True; mod.weight=50
        bpy.ops.object.modifier_apply(modifier=mod.name)
    o.parent=gun
    return o

def box(name,pos,size,mat,bevel=.009):
    bpy.ops.mesh.primitive_cube_add(size=1,location=pos); o=bpy.context.object; o.scale=size
    return finish(o,name,mat,bevel)

def profile(name,pts,width,mat,bevel=.006):
    verts=[(x,y,z) for x in (-width/2,width/2) for y,z in pts]; n=len(pts)
    faces=[tuple(reversed(range(n))),tuple(range(n,n*2))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    mesh=bpy.data.meshes.new(name); mesh.from_pydata(verts,[],faces);mesh.update()
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o)
    bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
    bpy.context.view_layer.objects.active=o;o.select_set(True)
    return finish(o,name,mat,bevel)

def tube(name,y,z,radius,depth,bore,mat,sides=32):
    verts=[]
    for r,yy in ((radius,y-depth/2),(radius,y+depth/2),(bore,y-depth/2),(bore,y+depth/2)):
        verts += [(r*math.cos(math.tau*i/sides),yy,z+r*math.sin(math.tau*i/sides)) for i in range(sides)]
    faces=[]
    for i in range(sides):
        j=(i+1)%sides
        faces += [(i,j,sides+j,sides+i),(2*sides+i,3*sides+i,3*sides+j,2*sides+j),
                  (i,2*sides+i,2*sides+j,j),(sides+i,sides+j,3*sides+j,3*sides+i)]
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o)
    bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
    bpy.context.view_layer.objects.active=o
    return finish(o,name,mat,.003 if mat.name!='BG_Clear' else 0)

def cord(name,pts,radius,mat,parent=None):
    cu=bpy.data.curves.new(name,'CURVE');cu.dimensions='3D';cu.resolution_u=8
    cu.bevel_depth=radius;cu.bevel_resolution=1;cu.resolution_u=8
    sp=cu.splines.new('BEZIER');sp.bezier_points.add(len(pts)-1)
    for b,co in zip(sp.bezier_points,pts): b.co=co;b.handle_left_type='AUTO';b.handle_right_type='AUTO'
    o=bpy.data.objects.new(name,cu);bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active=o;o.select_set(True)
    bpy.ops.object.convert(target='MESH');o=bpy.context.object;o.data.materials.append(mat);o.parent=parent or gun
    for p in o.data.polygons:p.use_smooth=True
    o.select_set(False)
    return o

def balloon(name,pos,r,mat,parent,segments=16,rings=10):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments,ring_count=rings,radius=1,location=pos)
    o=bpy.context.object
    for v in o.data.vertices:
        h=v.co.z; taper=.88+.20*h
        v.co.x*=r*taper;v.co.y*=r*taper;v.co.z*=r*1.27
    finish(o,name,mat);o.parent=parent
    # Closed tied neck, separate editable geometry grouped with its balloon later.
    bpy.ops.mesh.primitive_cone_add(vertices=8,radius1=r*.14,radius2=r*.055,depth=r*.22,
        location=(pos[0],pos[1],pos[2]-r*1.28))
    knot=finish(bpy.context.object,name+'_Knot',mat);knot.parent=parent
    return o

def point(o,target): o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()

def render(name,loc=(.95,-1.15,.68),target=(0,-.10,.10),scale=.83):
    scene=bpy.context.scene;cam=bpy.data.objects['PresentationCamera'];cam.location=loc;point(cam,target);cam.data.ortho_scale=scale
    scene.render.filepath=str(OUT/(name+'.png'));bpy.ops.render.render(write_still=True)

if PASS==1:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene;scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
    gun=bpy.data.objects.new('BalloonGun_GripPivot',None);bpy.context.collection.objects.link(gun)
    gun['Unity_axes']='+Z forward, +Y up';gun['Units']='metres';gun['Pivot']='Palm centre, inside grip'
    teal=material('BG_Teal',(.015,.40,.46));dark=material('BG_DeepTeal',(.018,.095,.11),.38)
    rubber=material('CG_Grapple_Rubber',(.025,.035,.05),.6)
    yellow=material('CG_Grapple_Yellow',(1,.76,.035));orange=material('CG_Grapple_Orange',(1,.52,.025))
    white=material('BG_Ivory',(.89,.97,.97));pink=material('BG_Pink',(1,.025,.38),.2)
    blue=material('BG_Blue',(.015,.30,1),.2);cyan=material('BG_Cyan',(.01,.76,.83),.2)
    glass=material('BG_Clear',(.72,.94,1),.10)
    p=next(n for n in glass.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Transmission Weight'].default_value=1;p.inputs['IOR'].default_value=1.12
    box('Receiver',(0,.057,.157),(.174,.193,.17),teal,.028)
    box('RearCap',(0,.168,.153),(.155,.065,.145),rubber,.026)
    for i in range(4):box('RearRib_%02d'%i,(0,.145+i*.014,.154),(.165,.007,.119),rubber,.003)
    profile('Grip',[(.024,.094),(.105,.088),(.157,-.123),(.065,-.123)],.083,rubber,.014)
    profile('GripInset',[(.070,.037),(.100,.029),(.139,-.105),(.089,-.105)],.087,dark,.006)
    profile('Guard',[(-.034,.09),(-.141,.078),(-.113,-.057),(.064,-.073),(.064,-.048),(-.086,-.032),(-.109,.06),(-.034,.065)],.035,rubber,.009)
    profile('Trigger',[(-.025,.079),(-.061,.071),(-.071,.01),(-.056,-.017),(-.038,-.013),(-.048,.014)],.025,orange,.006)
    tube('Chamber',-.148,.173,.097,.238,.095,glass)
    tube('ChamberRearRim',-.041,.173,.101,.023,.088,dark)
    tube('ChamberFrontRim',-.261,.173,.101,.023,.088,dark)
    box('ChamberCradle',(0,-.151,.077),(.106,.264,.023),dark,.010)
    tube('MuzzleNeck',-.296,.173,.072,.053,.049,rubber)
    tube('Muzzle',-.341,.173,.104,.067,.058,yellow)
    tube('MuzzleBore',-.336,.173,.059,.060,.048,rubber)
    minis=[(-.035,-.105,.204,.034,pink),(.029,-.180,.215,.037,pink),
           (.035,-.095,.144,.034,yellow),(-.026,-.211,.153,.032,cyan),
           (-.025,-.158,.131,.028,blue),(.028,-.223,.192,.030,blue)]
    for i,(x,y,z,r,m) in enumerate(minis):balloon('MiniBalloon_%02d'%i,(x,y,z),r,m,gun)
    # White balloon pictogram on both side panels, built as geometry rather than a decal texture.
    for s in (-1,1):
        x=s*.088
        cord('BalloonEmblem',[(x,.060+.022*math.cos(t),.165+.030*math.sin(t)) for t in [math.tau*i/16 for i in range(17)]],.0023,white)
        cord('EmblemTail',[(x,.060,.135),(x,.052,.122),(x,.061,.112)],.002,white)
        for yy in (.003,.115):
            box('PanelFastener',(s*.088,yy,.11),(.003,.009,.009),dark,.002)
    # Separate prop, tied neck at z=.69 and string-end pivot at zero.
    prop=bpy.data.objects.new('InflatedBalloon_StringPivot',None);bpy.context.collection.objects.link(prop)
    prop['Pivot']='String attachment endpoint at origin';prop['Units']='metres'
    balloon('InflatedBalloon',(0,0,.92),.177,pink,prop,24,16)
    cord('BalloonString',[(0,0,.69),(.018,0,.49),(-.015,.008,.28),(.01,0,.12),(0,0,0)],.0018,white,prop)
    # Prop is hidden for gun-only reviews, never exported with the gun.
    for o in [prop]+list(prop.children_recursive):o.hide_render=True
    scene.render.engine='CYCLES';scene.cycles.samples=32
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1200;scene.render.resolution_y=900;scene.render.resolution_percentage=100
    scene.world=bpy.data.worlds.new('StudioWorld');scene.world.color=(.25,.25,.25)
    scene.view_settings.view_transform='AgX'
    bpy.ops.object.camera_add();cam=bpy.context.object;cam.name='PresentationCamera';cam.data.type='ORTHO';scene.camera=cam
    for name,loc,power,size in [('Key',(.3,-.45,1),55,.65),('Fill',(-.6,-.1,.35),32,.55),('Rim',(.15,.6,.6),65,.45)]:
        bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;o.name=name;o.data.energy=power;o.data.shape='DISK';o.data.size=size;point(o,(0,-.1,.1))
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.15));floor=bpy.context.object;floor.name='StudioFloor';floor.data.materials.append(material('Studio',(.065,.087,.12),.85))
else:
    bpy.ops.wm.open_mainfile(filepath=str(BLEND));gun=bpy.data.objects['BalloonGun_GripPivot'];prop=bpy.data.objects['InflatedBalloon_StringPivot']

# Refinement edits are deliberately applied only after inspecting the previous saved render.
if PASS==2:
    # Pass 1: chamber refraction hid the miniature balloons; studio light washed
    # out teal/yellow, and the receiver needed a molded side-panel seam.
    glass=bpy.data.materials['BG_Clear'];nodes=glass.node_tree.nodes;links=glass.node_tree.links
    p=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Transmission Weight'].default_value=0;p.inputs['Base Color'].default_value=(.5,.8,.9,1)
    transparent=nodes.new('ShaderNodeBsdfTransparent');mix=nodes.new('ShaderNodeMixShader');mix.inputs[0].default_value=.12
    output=next(n for n in nodes if n.type=='OUTPUT_MATERIAL')
    links.new(transparent.outputs[0],mix.inputs[1]);links.new(p.outputs[0],mix.inputs[2]);links.new(mix.outputs[0],output.inputs[0])
    for name in ('Key','Fill','Rim'):bpy.data.objects[name].data.energy*=.43
    teal=bpy.data.materials['BG_Teal'];dark=bpy.data.materials['BG_DeepTeal']
    p=next(n for n in teal.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Base Color'].default_value=(.008,.26,.31,1);p.inputs['Roughness'].default_value=.38
    for s in (-1,1):
        box('PanelSeam',(s*.087,.055,.157),(.009,.158,.137),dark,.020)
        box('SidePanel',(s*.092,.055,.157),(.008,.146,.125),teal,.018)
    for o in gun.children:
        if o.name.startswith(('BalloonEmblem','EmblemTail','PanelFastener')):
            for v in o.data.vertices:v.co.x+=.011 if v.co.x>0 else -.011
    p=next(n for n in bpy.data.materials['CG_Grapple_Orange'].node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Base Color'].default_value=(1,.23,.006,1)
if PASS==3:
    glass=bpy.data.materials['BG_Clear'];mix=next(n for n in glass.node_tree.nodes if n.type=='MIX_SHADER');mix.inputs[0].default_value=.028
    # Stagger the near-side display balloons so each colour survives at game size.
    for o in gun.children:
        if o.name.startswith('MiniBalloon_'):
            i=int(o.name.split('_')[1]);o.location.x += [.006,.009,.017,-.004,.055,.025][i]
    rubber=bpy.data.materials['CG_Grapple_Rubber'];dark=bpy.data.materials['BG_DeepTeal'];yellow=bpy.data.materials['CG_Grapple_Yellow']
    for s in (-1,1):
        for i in range(3):
            o=box('GripRib',(s*.045,.104+i*.009,-.040-i*.024),(.007,.051,.009),rubber,.003)
            o.rotation_euler.x=math.radians(18)
    tube('MuzzleLip',-.372,.173,.106,.014,.059,yellow,40)
    bpy.context.scene.view_settings.exposure=-.25
    bpy.data.objects['StudioFloor'].location.z=-.137
if PASS==4 and not EXPORT_ONLY:
    # Pass 3: clearer chamber exposed two adjacent blue miniatures; alternate the
    # front one to cyan, soften the grip ribs, and give the emblem a tied neck.
    cyan=bpy.data.materials['BG_Cyan'];white=bpy.data.materials['BG_Ivory']
    for o in gun.children:
        if o.name.startswith('MiniBalloon_05'):
            o.data.materials.clear();o.data.materials.append(cyan)
        if o.name.startswith('GripRib'):
            o.scale.x=.6;o.scale.y=.82
    for s in (-1,1):
        x=s*.101
        cord('EmblemKnot',[(x,.055,.133),(x,.065,.133),(x,.060,.139),(x,.055,.133)],.0016,white)

if PASS==5 and not EXPORT_ONLY:
    # The tiny white icon curves were oversampled for the gameplay camera.
    # Reduce them before export and inspect the resulting silhouette again.
    for o in gun.children:
        if o.name.startswith(('BalloonEmblem','EmblemTail','EmblemKnot')):
            bpy.context.view_layer.objects.active=o
            mod=o.modifiers.new('Small icon optimisation','DECIMATE');mod.ratio=.35
            bpy.ops.object.modifier_apply(modifier=mod.name)

if not EXPORT_ONLY:
    render('Pass_%02d'%PASS)
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND))
    print('SAVED_PASS',PASS)

if PASS in (4,5):
    # Render both sides and the independent balloon before packaging geometry.
    if not EXPORT_ONLY:
        render('Final_Hero',(-1.05,-.72,.58),(0,-.09,.10),.79)
        render('Final_Side',(1.2,0,.23),(0,-.09,.075),.76)
        for o in [gun]+list(gun.children_recursive):o.hide_render=True
        for o in [prop]+list(prop.children_recursive):o.hide_render=False
        bpy.data.objects['StudioFloor'].location.z=-.008
        render('InflatedBalloon',(.9,-1.5,1.05),(0,0,.56),1.8)
        for o in [gun]+list(gun.children_recursive):o.hide_render=False
        for o in [prop]+list(prop.children_recursive):o.hide_render=True
        bpy.data.objects['StudioFloor'].location.z=-.137
        bpy.ops.wm.save_as_mainfile(filepath=str(BLEND))

    def join_group(objects,name,parent,pivot=(0,0,0)):
        bpy.ops.object.select_all(action='DESELECT')
        for o in objects:o.hide_set(False);o.select_set(True)
        bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();o=bpy.context.object;o.name=name
        # Set origin explicitly without changing world-space vertices.
        bpy.context.scene.cursor.location=pivot;bpy.ops.object.origin_set(type='ORIGIN_CURSOR');o.parent=parent
        bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
        bm=bmesh.new();bm.from_mesh(o.data)
        boundary=[e for e in bm.edges if e.is_boundary]
        if boundary:bmesh.ops.holes_fill(bm,edges=boundary,sides=0)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()
        bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=.015);bpy.ops.object.mode_set(mode='OBJECT')
        return o

    meshes=[o for o in gun.children if o.type=='MESH']
    chamber=[o for o in meshes if o.name=='Chamber']
    trigger=[o for o in meshes if o.name=='Trigger']
    muzzle=[o for o in meshes if o.name in ('Muzzle','MuzzleLip','MuzzleBore')]
    minis=[o for o in meshes if o.name.startswith('MiniBalloon_')]
    rest=[o for o in meshes if o not in chamber+trigger+muzzle+minis]
    groups=[join_group(rest,'Body_LOD0',gun),join_group(chamber,'Chamber_LOD0',gun,(0,-.148,.173)),
        join_group(trigger,'Trigger_LOD0',gun,(0,-.04,.078)),join_group(muzzle,'Muzzle_LOD0',gun,(0,-.341,.173)),
        join_group(minis,'MiniBalloons_LOD0',gun)]
    pmeshes=[o for o in prop.children if o.type=='MESH']
    strings=[o for o in pmeshes if o.name=='BalloonString']
    shells=[o for o in pmeshes if o.name!='BalloonString']
    groups += [join_group(shells,'Balloon_LOD0',prop,(0,0,.92)),join_group(strings,'String_LOD0',prop)]
    for o in list(groups):
        dup=o.copy();dup.data=o.data.copy();dup.name=o.name.replace('LOD0','LOD1');bpy.context.collection.objects.link(dup)
        bpy.context.view_layer.objects.active=dup;mod=dup.modifiers.new('Distance reduction','DECIMATE');mod.ratio=.45
        bpy.ops.object.modifier_apply(modifier=mod.name)
        # Rebuild normals after reduction instead of interpolating the authored
        # high-detail normals across the now larger muzzle face triangles.
        dup.data.normals_split_custom_set([(0,0,0)]*len(dup.data.loops))
        mod=dup.modifiers.new('Reduced mesh panel normals','WEIGHTED_NORMAL');mod.keep_sharp=True;mod.weight=50
        bpy.ops.object.modifier_apply(modifier=mod.name)
        dup.hide_render=True;groups.append(dup)
    for name,pos in [('GripSocket',(0,0,0)),('MuzzleSocket',(0,-.381,.173))]:
        o=bpy.data.objects.new(name,None);bpy.context.collection.objects.link(o);o.parent=gun;o.location=pos
    stats={}
    for o in groups:
        bm=bmesh.new();bm.from_mesh(o.data)
        stats[o.name]={'triangles':sum(len(p.vertices)-2 for p in o.data.polygons),'vertices':len(o.data.vertices),
            'nonmanifold_edges':sum(not e.is_manifold for e in bm.edges),'uv_layers':len(o.data.uv_layers)};bm.free()
    (OUT/'MeshValidation.json').write_text(json.dumps(stats,indent=2))
    for root,name in [(gun,'BalloonGun'),(prop,'InflatedBalloon')]:
        bpy.ops.object.select_all(action='DESELECT')
        for o in [root]+list(root.children_recursive):o.hide_set(False);o.select_set(True)
        bpy.context.view_layer.objects.active=root
        bpy.ops.export_scene.fbx(filepath=str(MODEL/(name+'.fbx')),use_selection=True,object_types={'MESH','EMPTY'},
            axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
            bake_space_transform=True,bake_anim=False,add_leaf_bones=False,use_mesh_modifiers=True,path_mode='AUTO')
    # Keep the editable unjoined authoring file; exports alone contain the packed LODs.
    print('EXPORT_STATS',json.dumps(stats))
