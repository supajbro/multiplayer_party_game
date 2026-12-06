"""Offline Blender 5.2 house art pass. Existing source, gameplay prefab and colliders stay intact.
Exports a new editable .blend and four deliberately authored, material-batched mesh LODs.
Front is Blender -Y, matching small_house_01.fbx and its existing Unity access anchors.
"""
from pathlib import Path
import bpy, bmesh, math, random, json, hashlib
import numpy as np
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'ArtSource/Houses/House02Concept'
OUT.mkdir(parents=True,exist_ok=True)
SOURCE=ROOT/'Assets/_Project/Models/Houses/SmallHouses/small_house_01.blend'
source_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
bpy.ops.wm.open_mainfile(filepath=str(SOURCE),load_ui=False)
original_count=len([o for o in bpy.context.scene.objects if o.type=='MESH'])
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
palette={}
specs={
 'WallCream':((.78,.72,.61),.72,0), 'WallSheet':((.78,.72,.61),.72,0),
 'TrimIvory':((.94,.91,.82),.38,0), 'GableTimber':((.28,.20,.155),.65,0),
 'RoofClay':((.47,.225,.135),.56,0), 'RoofClayLight':((.55,.285,.18),.53,0),
 'RoofSheet':((.50,.25,.16),.56,0), 'Stone':((.57,.53,.46),.82,0),
 'StoneLight':((.67,.62,.53),.80,0), 'Concrete':((.62,.59,.52),.75,0),
 'Window':((1,1,1),.18,.15), 'Oak':((.44,.235,.105),.44,0),
 'Hardware':((.10,.12,.14),.34,.5), 'Brass':((.63,.45,.19),.28,.65),
 'Recess':((.075,.10,.115),.84,0), 'Leaf':((.20,.38,.12),.76,0),
 'LeafLight':((.32,.49,.17),.72,0), 'Mulch':((.19,.135,.085),.95,0),
 'Lamp':((1,.67,.27),.25,0),
}
for name,(rgb,rough,metal) in specs.items():
    m=bpy.data.materials.new('H02C_'+name);m.use_nodes=True;m.diffuse_color=(*rgb,1)
    p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=(*rgb,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    if name=='Lamp':p.inputs['Emission Color'].default_value=(*rgb,1);p.inputs['Emission Strength'].default_value=1.2
    palette[name]=m

def image(name,rgb):
    h,w=rgb.shape[:2];im=bpy.data.images.new(name,width=w,height=h,alpha=False)
    rgba=np.ones((h,w,4),dtype=np.float32);rgba[:,:,:3]=np.clip(rgb,0,1)
    im.pixels.foreach_set(rgba.ravel());im.filepath_raw=str(OUT/(name+'.png'));im.file_format='PNG';im.save()
    return im
size=1024
y,x=np.mgrid[0:size,0:size].astype(np.float32)/size
rng=np.random.default_rng(20021)
board=(y*8)%1
tone=.96-.15*np.exp(-(board/.026)**2)+.022*np.exp(-((board-.06)/.035)**2)
tone+=rng.normal(0,.007,(size,size))+.012*np.sin(x*160+np.sin(y*42))
wall_image=image('H02C_Siding',np.repeat(tone[:,:,None],3,axis=2))
row=np.floor(y*8);tile=(x*8+(row%2)*.5)%1;tile_y=(y*8)%1
tone=.94-.15*np.exp(-(tile_y/.045)**2)-.10*np.exp(-(tile/.035)**2)+.055*np.exp(-((tile_y-.12)/.1)**2)
tone+=.022*np.sin(x*271)*np.sin(y*83)+rng.normal(0,.008,(size,size))
roof_image=image('H02C_RoofTiles',np.repeat(tone[:,:,None],3,axis=2))
size=256;y,x=np.mgrid[0:size,0:size].astype(np.float32)/(size-1)
window=np.zeros((size,size,3),np.float32)
low=np.array([.24,.32,.25]);high=np.array([.42,.64,.75]);window[:]=low[None,None,:]*(1-y[:,:,None])+high[None,None,:]*y[:,:,None]
highlight=np.exp(-((x-(.22+y*.26))/.055)**2)*.13
window+=highlight[:,:,None]*np.array([.8,.9,1])[None,None,:]
window[:,:12]*=.73;window[:,-12:]*=.73;window[:10]*=.65
glass_image=image('H02C_WindowReflection',window)
for key,im in [('WallSheet',wall_image),('RoofSheet',roof_image),('Window',glass_image)]:
    m=palette[key];nodes=m.node_tree.nodes;t=nodes.new('ShaderNodeTexImage');t.image=im
    m.node_tree.links.new(t.outputs['Color'],next(n for n in nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'])

root=bpy.data.objects.new('House02_Concept',None);scene.collection.objects.link(root)
root['source_reference']=str(SOURCE.relative_to(ROOT));root['front_axis']='-Y';root['authoring']='Explicit Blender concept-quality exterior pass'
levels=[];stats=[]

def build(level):
    collection=bpy.data.collections.new('House02_DetailLevel_'+str(level));scene.collection.children.link(collection)
    parent=bpy.data.objects.new('House02_Level_'+str(level),None);collection.objects.link(parent);parent.parent=root
    objects=[]
    def raw(name,verts,faces,material,bevel=0):
        mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
        o=bpy.data.objects.new(name,mesh);collection.objects.link(o);o.parent=parent;mesh.materials.append(palette[material]);objects.append(o)
        # Planar UVs maintain siding and roofing motifs on every distant LOD.
        uv=mesh.uv_layers.new(name='UVMap')
        for poly in mesh.polygons:
            normal=poly.normal
            for index in poly.loop_indices:
                v=mesh.vertices[mesh.loops[index].vertex_index].co
                if material=='Window':value=((v.x+1)*.5,(v.z+1)*.5)
                elif abs(normal.z)>.55:value=(v.x*.25,v.y*.25)
                elif abs(normal.y)>.55:value=(v.x*.35,v.z*.5)
                else:value=(v.y*.35,v.z*.5)
                uv.data[index].uv=value
        if bevel>0:
            mod=o.modifiers.new('Soft construction edges','BEVEL');mod.width=bevel;mod.segments=2 if level==0 and '_ClayTile' not in name else 1
            mod.affect='EDGES'
            for poly in mesh.polygons:poly.use_smooth=True
            norm=o.modifiers.new('Weighted architectural normals','WEIGHTED_NORMAL');norm.keep_sharp=True;norm.weight=50
        return o
    def box(name,p,size,material,bevel=.02):
        sx,sy,sz=(v*.5 for v in size)
        verts=[(-sx,-sy,-sz),(-sx,-sy,sz),(-sx,sy,-sz),(-sx,sy,sz),(sx,-sy,-sz),(sx,-sy,sz),(sx,sy,-sz),(sx,sy,sz)]
        faces=[(0,2,6,4),(1,5,7,3),(0,4,5,1),(2,3,7,6),(0,1,3,2),(4,6,7,5)]
        o=raw(name,verts,faces,material,bevel if level<2 else (bevel*.65 if level==2 else 0));o.location=p;return o
    def beam(name,a,b,width,depth,material):
        a,b=Vector(a),Vector(b);o=box(name,(a+b)/2,(width,depth,(b-a).length),material,.018)
        o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return o
    def sphere(name,p,radius,material,segments=12,rings=7):
        segments=segments if level<2 else 8;rings=rings if level<2 else 5
        verts=[];faces=[]
        for row in range(rings+1):
            lat=math.pi*row/rings
            for col in range(segments):
                lon=math.pi*2*col/segments
                verts.append((radius[0]*math.sin(lat)*math.cos(lon),radius[1]*math.sin(lat)*math.sin(lon),radius[2]*math.cos(lat)))
        for row in range(rings):
            for col in range(segments):
                a=row*segments+col;b=row*segments+(col+1)%segments
                faces.append((a,a+segments,b+segments,b))
        o=raw(name,verts,faces,material);o.location=p
        bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()
        for poly in o.data.polygons:poly.use_smooth=True
        return o
    def wall(name,minimum,maximum,ypos,holes=(),reverse=False):
        x0,z0=minimum;x1,z1=maximum;xs=sorted({x0,x1,*[v for hole in holes for v in hole[:2]]})
        zs=sorted({z0,z1,*[v for hole in holes for v in hole[2:]]})
        for a,b in zip(xs,xs[1:]):
            for c,d in zip(zs,zs[1:]):
                if any(h[0]<=(a+b)/2<=h[1] and h[2]<=(c+d)/2<=h[3] for h in holes):continue
                if b-a<.001 or d-c<.001:continue
                box(name,((a+b)/2,ypos,(c+d)/2),(b-a,.19,d-c),'WallCream' if level<2 else 'WallSheet',.012)
        if level<2:
            pitch=.175 if level==0 else .35
            for row in range(int((z1-z0)/pitch)):
                z=z0+(row+.5)*pitch
                spans=[(x0,x1)]
                for h in holes:
                    if h[2]-.025<z<h[3]+.025:
                        spans=[piece for a,b in spans for piece in ((a,min(b,h[0])),(max(a,h[1]),b)) if piece[1]-piece[0]>.005]
                for a,b in spans:
                    box(name+'_Weatherboard',((a+b)/2,ypos+(.12 if reverse else -.12),z),(b-a,.045,pitch-.014),'WallCream',.006)
    def window(name,x,y,z,w=1.8,h=1.35,rotation=0):
        parts=[];before=len(objects)
        # Black gasket and recessed glazing remain real geometry even at the lowest LOD.
        box(name+'_InnerShadow',(x,y+.10,z),(w,.13,h),'Recess',.012)
        pane=box(name+'_Glass',(x,y+.022,z),(w-.19,.035,h-.19),'Window',.008)
        # Glass local cube UVs explicitly fill its reflection map.
        for poly in pane.data.polygons:
            for i in poly.loop_indices:
                v=pane.data.vertices[pane.data.loops[i].vertex_index].co
                pane.data.uv_layers.active.data[i].uv=(v.x/(w-.19)+.5,v.z/(h-.19)+.5)
        for side in (-1,1):box(name+'_Jamb',(x+side*(w/2+.015),y-.06,z),(.13,.24,h+.18),'TrimIvory',.025)
        for side in (-1,1):box(name+'_HeadSill',(x,y-.09,z+side*(h/2+.015)),(w+.25,.30,.13),'TrimIvory',.025)
        box(name+'_Mullion',(x,y-.105,z),(.085,.16,h-.04),'TrimIvory',.012)
        if level<3:box(name+'_ProjectingSill',(x,y-.18,z-h/2-.035),(w+.37,.43,.10),'TrimIvory',.025)
        if level==0:
            box(name+'_GlassTransom',(x,y-.11,z+.20),(w-.04,.13,.045),'TrimIvory',.008)
        if rotation:
            for o in objects[before:]:
                dx,dy=o.location.x-x,o.location.y-y
                o.location.x=x+math.cos(rotation)*dx-math.sin(rotation)*dy
                o.location.y=y+math.sin(rotation)*dx+math.cos(rotation)*dy;o.rotation_euler.z+=rotation
    def roof(name,cx,width,eave,ridge):
        run=width/2;depth=6.60;y0,y1=-3.30,3.30
        # A solid, layered roof edge instead of a filled brown gable block.
        raw(name+'_Gable',[(cx-run,-3.025,eave),(cx+run,-3.025,eave),(cx,-3.025,ridge-.09)],[(0,1,2)],'GableTimber')
        raw(name+'_RearGable',[(cx-run,3.025,eave),(cx+run,3.025,eave),(cx,3.025,ridge-.09)],[(0,2,1)],'GableTimber')
        for side in (-1,1):
            slope=math.atan2(ridge-eave,run)
            length=math.hypot(run,ridge-eave)
            surface=box(name+'_RoofDeck',(cx+side*run/2,0,(eave+ridge)/2),(length,depth,.12),'RoofSheet',.014)
            surface.rotation_euler.y=side*slope
            # Blender's local X follows the roof slope; local Y follows tile columns.
            if level<2:
                rows=11 if level==0 else 6;cols=10 if level==0 else 7
                for row in range(rows):
                    t=(row+.5)/rows
                    for col in range(cols):
                        yy=y0+(col+.5)*depth/cols+(row%2)*depth/cols*.16
                        yy=min(y1-.12,max(y0+.12,yy))
                        tile=box(name+'_ClayTile',(cx+side*t*run,yy,ridge-t*(ridge-eave)+.078),
                            (length/rows*.985,depth/cols*.985,.045 if level==0 else .035),'RoofClayLight' if (row*13+col*7)%11==0 else 'RoofClay',.007)
                        tile.rotation_euler.y=side*slope
            for yy in (y0-.018,y1+.018):
                beam(name+'_Rake',(cx,yy,ridge+.015),(cx+side*run,yy,eave-.015),.15,.17,'TrimIvory')
            box(name+'_EaveSoffit',(cx+side*(run-.07),0,eave-.09),(.21,depth,.15),'TrimIvory',.022)
            box(name+'_Gutter',(cx+side*(run+.035),0,eave-.055),(.13,depth,.13),'TrimIvory',.035)
        box(name+'_RidgeCap',(cx,0,ridge+.09),(.20,depth+.06,.13),'RoofClayLight',.045)
        if level<2:
            for i in range(5):box(name+'_GableBoards',(cx,-3.057,eave+.12+i*.13),(max(.25,width*(1-(.12+i*.13)/(ridge-eave))-.2),.045,.095),'GableTimber',.005)

    box('Foundation',(0,0,.12),(10.6,6,.24),'Concrete',.035)
    front_holes=[(-4.42,-2.38,.96,2.40),(-1.09,.19,.24,2.44)]
    wall('FrontWeatherboards',(-5.3,.24),(1.9,2.94),-2.94,front_holes)
    wall('GarageFront',(1.9,.24),(5.3,2.74),-2.94,[(2.15,5.05,.24,2.48)])
    wall('BackWeatherboards',(-5.3,.24),(5.3,2.74),2.94,[(-3.15,-1.25,.98,2.32)],reverse=True)
    # Side walls retain broad siding rhythm and generous corner caps.
    for xx,top in ((-5.3,2.94),(5.3,2.74)):
        if xx<0:
            start=len(objects)
            wall('LeftSideWeatherboards',(-2.95,.24),(2.95,top),0,[(-1.75,.05,.98,2.30)])
            for o in objects[start:]:
                sx,sy=o.location.x,o.location.y;o.location.x=xx+sy;o.location.y=-sx;o.rotation_euler.z=-math.pi/2
            continue
        side=box('SideWall',(xx,0,(top+.24)/2),(.19,5.9,top-.24),'WallCream' if level<2 else 'WallSheet',.012)
        if level<2:
            pitch=.175 if level==0 else .35
            for i in range(int((top-.24)/pitch)):
                box('SideWeatherboards',(xx+(-.12 if xx<0 else .12),0,.24+(i+.5)*pitch),(.045,5.9,pitch-.014),'WallCream',.006)
    for xx in (-5.31,1.90,5.31):
        for yy in (-3.015,3.015):box('SubstantialCornerTrim',(xx,yy,1.55),(.17,.19,2.64),'TrimIvory',.026)
    for yy in (-3.045,3.045):
        box('MasonryPlinth',(0,yy,.43),(10.6,.17,.37),'Stone',.022)
        box('PlinthCap',(0,yy,.65),(10.66,.23,.09),'TrimIvory',.016)
    if level<2:
        for row in range(2):
            for i in range(16):
                xx=-5.0+i*.65+(row%2)*.16
                if xx<5.2:box('StoneCourse',(xx,-3.14,.34+row*.17),(.62,.07,.15),'StoneLight' if i%4==0 else 'Stone',.012)
    roof('MainGable',-1.7,7.78,2.94,4.12)
    roof('GarageGable',3.6,3.84,2.74,3.35)
    window('FrontWindow',-3.4,-3.03,1.68,1.98,1.38)
    window('SideWindow',-5.44,.85,1.63,1.65,1.25,-math.pi/2)
    window('RearWindow',-2.2,3.04,1.65,1.8,1.25,math.pi)
    # Entry remains centred on the original delivery and path anchors.
    box('EntryRecess',(-.45,-2.81,1.35),(1.23,.13,2.22),'Recess',.015)
    box('OakFrontDoor',(-.45,-2.92,1.32),(1.01,.11,2.15),'Oak',.028)
    for xx in (-1.065,.165):box('EntryFrame',(xx,-3.075,1.35),(.15,.28,2.35),'TrimIvory',.027)
    box('EntryLintel',(-.45,-3.075,2.48),(1.40,.29,.17),'TrimIvory',.027)
    for z,h in ((.78,.63),(1.69,.77)):
        box('DoorPanelInset',(-.45,-2.988,z),(.80,.035,h),'GableTimber',.018)
        box('DoorPanel',(-.45,-3.012,z),(.69,.025,h-.12),'Oak',.018)
    box('BrassDoorHandle',(-.06,-3.06,1.20),(.075,.095,.20),'Brass',.024)
    box('PorchPad',(-.45,-3.48,.12),(1.85,1.05,.24),'Concrete',.035)
    box('PorchNosing',(-.45,-3.99,.215),(1.89,.12,.10),'StoneLight',.025)
    box('PorchCanopy',(-.45,-3.43,2.67),(1.93,1.12,.16),'RoofClay',.035)
    box('PorchSoffit',(-.45,-3.43,2.57),(1.90,1.08,.08),'TrimIvory',.02)
    for xx in (-1.24,.34):beam('PorchBracket',(xx,-3.1,2.28),(xx,-3.78,2.57),.10,.10,'TrimIvory')
    # Broad garage panels and a deep frame survive every LOD.
    box('GarageDoorRecess',(3.6,-2.91,1.35),(2.92,.16,2.28),'Recess',.02)
    box('GarageDoor',(3.6,-3.015,1.33),(2.72,.07,2.19),'TrimIvory',.026)
    for xx in (2.12,5.08):box('GarageJamb',(xx,-3.08,1.37),(.17,.29,2.42),'TrimIvory',.027)
    box('GarageLintel',(3.6,-3.08,2.56),(3.12,.30,.17),'TrimIvory',.027)
    if level<3:
        for row in range(5):
            box('GarageSection',(3.6,-3.065,.46+row*.40),(2.66,.025,.024),'Stone',.003)
            if level<2:
                for xx in (2.92,4.28):box('GarageRaisedPanel',(xx,-3.075,.64+row*.40),(1.15,.034,.29),'TrimIvory',.018)
    box('GarageHandle',(3.6,-3.10,.80),(.40,.06,.055),'Hardware',.014)
    # Vent uses real recessed louvers, not just a bright decal.
    box('GableVentRecess',(-1.7,-3.11,3.43),(.66,.10,.34),'Recess',.015)
    for z in (3.25,3.61):box('GableVentTrim',(-1.7,-3.18,z),(.76,.14,.065),'TrimIvory',.01)
    for xx in (-2.07,-1.33):box('GableVentSide',(xx,-3.18,3.43),(.065,.14,.38),'TrimIvory',.01)
    for row in range(3):box('GableVentLouvre',(-1.7,-3.19,3.33+row*.095),(.63,.08,.035),'TrimIvory',.005)
    # Small warm lantern, with visible housing and restrained emissive glass.
    box('LanternBackplate',(.61,-3.09,2.06),(.18,.10,.40),'Hardware',.018)
    box('LanternLens',(.61,-3.24,2.08),(.20,.20,.28),'Lamp',.025)
    for xx in (.49,.73):box('LanternCage',(xx,-3.27,2.08),(.025,.23,.33),'Hardware',.005)
    for zz in (1.9,2.25):box('LanternCaps',(.61,-3.26,zz),(.32,.30,.065),'Hardware',.014)
    if level<3:
        for xx in (-5.43,5.43):
            box('RainwaterPipe',(xx,-2.78,1.47),(.085,.085,2.74),'TrimIvory',.022)
    # Editable organic planting, leaving the access path and garage clear.
    for cluster,cx in enumerate((-4.55,-2.25)):
        sphere('GardenMulch',(cx,-3.53,.09),(.72,.45,.09),'Mulch')
        count=5 if level<2 else 3 if level==2 else 2
        for leaf in range(count):
            a=leaf*math.pi*2/count;rr=.27
            sphere('RoundedBoxShrub',(cx+math.cos(a)*rr,-3.55+math.sin(a)*rr*.65,.40+(.11 if leaf%2 else 0)),
                   (.40,.33,.37),'LeafLight' if leaf%3==0 else 'Leaf')
        sphere('ShrubCrown',(cx,-3.54,.67),(.40,.30,.29),'LeafLight')
    # Apply construction bevels and normals before material-batching the mesh.
    for o in objects:
        bpy.context.view_layer.objects.active=o
        for mod in list(o.modifiers):bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();joined=bpy.context.object
    joined.name='H02_Concept_L'+str(level);joined.data.name=joined.name
    # Freeze object transforms; all four imported meshes share the original house origin.
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    joined['detail_level']=level
    joined.data.calc_loop_triangles()
    volume=sum(joined.data.vertices[t.vertices[0]].co.dot(joined.data.vertices[t.vertices[1]].co.cross(joined.data.vertices[t.vertices[2]].co))/6 for t in joined.data.loop_triangles)
    assert volume>0,'Architecture normals must face outward'
    result={'level':level,'triangles':len(joined.data.loop_triangles),'vertices':len(joined.data.vertices),'materials':len(joined.data.materials),'signedVolume':volume}
    stats.append(result);levels.append(joined)
    print('HOUSE02_LOD',json.dumps(result),flush=True)

for lod in range(4):build(lod)
bpy.ops.object.select_all(action='SELECT')
scene.render.engine='CYCLES';scene.cycles.samples=32
scene.world=bpy.data.worlds.new('House02 preview world');scene.world.use_nodes=True
background=next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND')
background.inputs['Color'].default_value=(.46,.58,.78,1)
background.inputs['Strength'].default_value=.4
bpy.context.preferences.filepaths.save_version=0
fbx=OUT/'House02_Concept.fbx'
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH','EMPTY'},
    apply_unit_scale=True,axis_forward='-Z',axis_up='Y',use_mesh_modifiers=True,bake_anim=False,
    add_leaf_bones=False,path_mode='STRIP',use_custom_props=True)
for level,o in enumerate(levels):
    if level>0:o.hide_set(True);o.hide_render=True
# Source-file presentation only; these objects are deliberately absent from the game FBX.
camera_data=bpy.data.cameras.new('House02_PresentationCamera');camera=bpy.data.objects.new(camera_data.name,camera_data);scene.collection.objects.link(camera)
camera.location=(-15,-18,11);camera.rotation_euler=(Vector((0,0,1.8))-camera.location).to_track_quat('-Z','Y').to_euler();camera_data.lens=45;scene.camera=camera
for name,power,position,size in [('Warm_Key',1600,(-6,-8,12),7),('Cool_Fill',900,(8,-2,8),9)]:
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size
    data.color=(1,.82,.62) if name=='Warm_Key' else (.65,.80,1)
    lamp=bpy.data.objects.new(name,data);scene.collection.objects.link(lamp);lamp.location=position;lamp.rotation_euler=(Vector((0,0,1))-lamp.location).to_track_quat('-Z','Y').to_euler()
scene.render.resolution_x=1920;scene.render.resolution_y=1440;scene.render.resolution_percentage=100
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'House02_Concept.blend'))
assert hashlib.sha256(SOURCE.read_bytes()).hexdigest()==source_hash,'Original Blender file was modified'
report={'blenderVersion':bpy.app.version_string,'sourceReference':str(SOURCE.relative_to(ROOT)),
        'sourceSha256':source_hash,'originalMeshObjects':original_count,'lods':stats,
        'materialSpecifications':{key:{'color':list(value[0]),'roughness':value[1],'metallic':value[2]} for key,value in specs.items()},
        'sourcePreserved':True,'forwardAxis':'-Y','geometryOriginPreserved':True}
(OUT/'House02_Concept.json').write_text(json.dumps(report,indent=2))
print('HOUSE02_CONCEPT_EXPORTED',fbx,flush=True)
