"""Offline Blender 5.2 house art pass. Existing source, gameplay prefab and colliders stay intact.
Exports a new editable .blend and four deliberately authored, material-batched mesh LODs.
Front is Blender -Y, matching small_house_02.fbx and its existing Unity access anchors.
"""
from pathlib import Path
import bpy, bmesh, math, random, json, hashlib
import numpy as np
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'ArtSource/Houses/QueenslanderConcept'
OUT.mkdir(parents=True,exist_ok=True)
SOURCE=ROOT/'Assets/_Project/Models/Houses/SmallHouses/small_house_02.blend'
source_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
bpy.ops.wm.open_mainfile(filepath=str(SOURCE),load_ui=False)
original_count=len([o for o in bpy.context.scene.objects if o.type=='MESH'])
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
palette={}
specs={
 'WallCream':((.62,.59,.53),.72,0), 'WallSheet':((.62,.59,.53),.72,0),
 'TrimIvory':((.94,.91,.82),.38,0), 'GableTimber':((.28,.20,.155),.65,0),
 'RoofClay':((.22,.29,.37),.56,0), 'RoofClayLight':((.29,.37,.45),.53,0),
 'RoofSheet':((.22,.29,.37),.56,0), 'Stone':((.57,.53,.46),.82,0),
 'StoneLight':((.67,.62,.53),.80,0), 'Concrete':((.62,.59,.52),.75,0),
 'Window':((1,1,1),.18,.15), 'Oak':((.44,.235,.105),.44,0),
 'Hardware':((.10,.12,.14),.34,.5), 'Brass':((.63,.45,.19),.28,.65),
 'Shutter':((.27,.35,.42),.6,0), 'Recess':((.075,.10,.115),.84,0), 'Leaf':((.20,.38,.12),.76,0),
 'LeafLight':((.32,.49,.17),.72,0), 'Mulch':((.19,.135,.085),.95,0),
 'Lamp':((1,.67,.27),.25,0),
}
for name,(rgb,rough,metal) in specs.items():
    m=bpy.data.materials.new('QLC_'+name);m.use_nodes=True;m.diffuse_color=(*rgb,1)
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
wall_image=image('QLC_Siding',np.repeat(tone[:,:,None],3,axis=2))
row=np.floor(y*8);tile=(x*8+(row%2)*.5)%1;tile_y=(y*8)%1
tone=.94-.15*np.exp(-(tile_y/.045)**2)-.10*np.exp(-(tile/.035)**2)+.055*np.exp(-((tile_y-.12)/.1)**2)
tone+=.022*np.sin(x*271)*np.sin(y*83)+rng.normal(0,.008,(size,size))
roof_image=image('QLC_RoofTiles',np.repeat(tone[:,:,None],3,axis=2))
size=256;y,x=np.mgrid[0:size,0:size].astype(np.float32)/(size-1)
window=np.zeros((size,size,3),np.float32)
low=np.array([.24,.32,.25]);high=np.array([.42,.64,.75]);window[:]=low[None,None,:]*(1-y[:,:,None])+high[None,None,:]*y[:,:,None]
highlight=np.exp(-((x-(.22+y*.26))/.055)**2)*.13
window+=highlight[:,:,None]*np.array([.8,.9,1])[None,None,:]
window[:,:12]*=.73;window[:,-12:]*=.73;window[:10]*=.65
glass_image=image('QLC_WindowReflection',window)
for key,im in [('WallSheet',wall_image),('RoofSheet',roof_image),('Window',glass_image)]:
    m=palette[key];nodes=m.node_tree.nodes;t=nodes.new('ShaderNodeTexImage');t.image=im
    m.node_tree.links.new(t.outputs['Color'],next(n for n in nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'])

root=bpy.data.objects.new('QueenslanderConcept_Concept',None);scene.collection.objects.link(root)
root['source_reference']=str(SOURCE.relative_to(ROOT));root['front_axis']='-Y';root['authoring']='Explicit Blender concept-quality exterior pass'
levels=[];stats=[]

def build(level):
    collection=bpy.data.collections.new('QueenslanderConcept_DetailLevel_'+str(level));scene.collection.children.link(collection)
    parent=bpy.data.objects.new('QueenslanderConcept_Level_'+str(level),None);collection.objects.link(parent);parent.parent=root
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
            mod=o.modifiers.new('Soft construction edges','BEVEL');mod.width=bevel;mod.segments=1
            mod.affect='EDGES'
            for poly in mesh.polygons:poly.use_smooth=True
            norm=o.modifiers.new('Weighted architectural normals','WEIGHTED_NORMAL');norm.keep_sharp=True;norm.weight=50
        return o
    def box(name,p,size,material,bevel=.02):
        sx,sy,sz=(v*.5 for v in size)
        verts=[(-sx,-sy,-sz),(-sx,-sy,sz),(-sx,sy,-sz),(-sx,sy,sz),(sx,-sy,-sz),(sx,-sy,sz),(sx,sy,-sz),(sx,sy,sz)]
        faces=[(0,2,6,4),(1,5,7,3),(0,4,5,1),(2,3,7,6),(0,1,3,2),(4,6,7,5)]
        o=raw(name,verts,faces,material,bevel if level<2 else 0);o.location=p;return o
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

    # Original footprint and openings retained. Broad verandah establishes this variant's identity.
    box('Foundation',(0,0,.12),(10.6,5.9,.24),'Stone',.025)
    wall('Front',(-5.3,.24),(1.9,2.94),-2.94,[(-4.32,-2.48,.98,2.38),(-1.08,.18,.24,2.44)])
    wall('GarageFront',(1.9,.24),(5.3,2.74),-2.94,[(2.14,5.06,.24,2.48)])
    wall('Rear',(-5.3,.24),(5.3,2.74),2.94,[(-3.15,-1.25,.98,2.32)],reverse=True)
    for xx,top in ((-5.3,2.94),(5.3,2.74)):
        start=len(objects)
        wall('Side',(-2.95,.24),(2.95,top),0,[(-1.75,.05,.98,2.30)] if xx<0 else [])
        for o in objects[start:]:
            sx,sy=o.location.x,o.location.y;o.location.x=xx+sy*(1 if xx<0 else -1);o.location.y=sx*(1 if xx>0 else -1);o.rotation_euler.z=(-1 if xx<0 else 1)*math.pi/2
    for xx in (-5.3,1.9,5.3):
        for yy in (-3.015,3.015):box('CornerBoard',(xx,yy,1.5),(.17,.20,2.55),'TrimIvory',.018)
    for yy in (-3.04,3.04):
        for a,b in ([(-5.3,-1.08),(.18,2.14),(5.06,5.3)] if yy<0 else [(-5.3,5.3)]):
            box('StonePlinth',((a+b)/2,yy,.42),(b-a,.18,.36),'Stone',.018)
            box('PlinthCap',((a+b)/2,yy,.63),(b-a,.23,.08),'StoneLight',.012)
    window('FrontWindow',-3.4,-3.035,1.68,1.8,1.38)
    window('SideWindow',-5.44,.85,1.63,1.65,1.25,-math.pi/2)
    window('RearWindow',-2.2,3.04,1.65,1.8,1.25,math.pi)
    for xx in (-4.63,-2.17):
        box('BlueGreyShutter',(xx,-3.125,1.68),(.43,.15,1.53),'Shutter',.018)
        if level<2:
            for i in range(9 if level==0 else 5):
                n=9 if level==0 else 5
                box('ShutterLouvre',(xx,-3.23,1.03+(i+.5)*1.3/n),(.33,.045,.065),'Shutter',.007)
        for side in (-1,1):box('ShutterStile',(xx+side*.19,-3.22,1.68),(.045,.06,1.5),'Shutter',.007)
    box('DoorShadow',(-.45,-2.82,1.34),(1.25,.12,2.22),'Recess',.01)
    box('TimberDoor',(-.45,-2.97,1.32),(1.02,.12,2.15),'Oak',.022)
    for xx in (-1.065,.165):box('DoorFrame',(xx,-3.09,1.37),(.16,.28,2.32),'TrimIvory',.02)
    box('DoorLintel',(-.45,-3.10,2.52),(1.48,.30,.18),'TrimIvory',.02)
    for xx in (-.68,-.22):
        for zz,h in ((.8,.66),(1.77,.80)):
            box('DoorPanelShadow',(xx,-3.045,zz),(.38,.025,h),'GableTimber',.008)
            box('DoorPanel',(xx,-3.067,zz),(.29,.025,h-.1),'Oak',.012)
    box('HandlePlate',(-.055,-3.09,1.24),(.08,.04,.22),'Brass',.016)
    box('DoorHandle',(-.13,-3.14,1.25),(.20,.055,.045),'Brass',.012)
    box('PorchStone',(-1.7,-3.65,.12),(7.2,1.40,.24),'Stone',.02)
    box('TimberDeck',(-1.7,-3.65,.28),(7.2,1.43,.09),'Oak',.015)
    box('EntryStep',(-.45,-4.55,.105),(1.55,.55,.21),'StoneLight',.018)
    if level==0:
        for i in range(7):box('DeckPlankJoint',(-1.7,-4.26+i*.20,.332),(7.12,.012,.005),'GableTimber',0)
        for i in range(14):box('PorchStoneCourse',(-5.04+i*.50,-4.38,.15),(.48,.04,.20),'StoneLight',.009)
    for xx in (-5.15,-1.72,1.72):
        box('VerandahPost',(xx,-4.23,1.61),(.19,.20,2.63),'TrimIvory',.018)
        for zz in (.47,2.65):box('PostCapital',(xx,-4.23,zz),(.30,.30,.15),'TrimIvory',.018)
        if level<2:
            for side in (-1,1):
                # Curved bracket silhouette, expressed with a handful of solid segments.
                pts=[(xx+side*.12,-4.23,2.45),(xx+side*.20,-4.23,2.59),(xx+side*.34,-4.23,2.68),(xx+side*.49,-4.23,2.73)]
                for a,b in zip(pts,pts[1:]):beam('TimberBracket',a,b,.09,.11,'TrimIvory')
    box('VerandahFascia',(-1.7,-4.23,2.82),(7.36,.22,.20),'TrimIvory',.02)
    box('FretworkLowerRail',(-1.7,-4.24,2.61),(7.18,.12,.07),'TrimIvory',.008)
    if level<3:
        for i in range(34 if level==0 else 18):
            n=34 if level==0 else 18
            box('Fretwork',(-5.10+(i+.5)*6.8/n,-4.24,2.70),(.065,.09,.19),'TrimIvory',.008)
    for a,b in ((-5.10,-1.75),(.44,1.70)):
        for z in (.53,1.12):box('VerandahRail',((a+b)/2,-4.24,z),(b-a,.14,.10),'TrimIvory',.015)
        if level<3:
            n=int((b-a)/(.22 if level==0 else .40))
            for i in range(n):box('Baluster',(a+(i+.5)*(b-a)/n,-4.24,.82),(.07,.09,.53),'TrimIvory',.009)
        box('EntryRailPost',(b if b<0 else a,-4.24,.78),(.17,.17,1.0),'TrimIvory',.014)
    def hiproof(name,x0,x1,y0,y1,eave,peak):
        # Pitched, solid roof with no coplanar overlaps. Ridge follows the longer axis.
        cx=(x0+x1)/2;cy=(y0+y1)/2;w=x1-x0;d=y1-y0
        inset=min(w,d)*.45
        if w>d:r0=Vector((x0+inset,cy,peak));r1=Vector((x1-inset,cy,peak))
        else:r0=Vector((cx,y0+inset,peak));r1=Vector((cx,y1-inset,peak))
        corners=[Vector((x0,y0,eave)),Vector((x1,y0,eave)),Vector((x1,y1,eave)),Vector((x0,y1,eave))]
        faces=([(corners[0],corners[1],r1,r0),(corners[1],corners[2],r1),(corners[2],corners[3],r0,r1),(corners[3],corners[0],r0)] if w>d else
               [(corners[0],corners[1],r0),(corners[1],corners[2],r1,r0),(corners[2],corners[3],r1),(corners[3],corners[0],r0,r1)])
        for face in faces:
            n=len(face);verts=list(face)+[v-Vector((0,0,.10)) for v in face]
            indices=[tuple(range(n)),tuple(reversed(range(n,n*2)))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
            raw(name+'RoofPlane',verts,indices,'RoofSheet')
            if level<2:
                # Project standing seams up the plane; raised narrow seams, no tile stacks.
                a,b=face[0],face[1];c=face[2];dpt=face[3] if n==4 else c
                for j in range(1,15 if level==0 else 8):
                    t=j/(15 if level==0 else 8)
                    start=a.lerp(b,t);end=dpt.lerp(c,t)
                    beam('StandingRoofSeam',start+Vector((0,0,.018)),end+Vector((0,0,.018)),.024,.026,'RoofClayLight')
        beam('RoofRidge',r0+Vector((0,0,.035)),r1+Vector((0,0,.035)),.09,.09,'RoofClayLight')
        for c in corners:
            closest=min((r0,r1),key=lambda r:(r-c).length)
            beam('HipCap',c+Vector((0,0,.025)),closest+Vector((0,0,.025)),.065,.065,'RoofClayLight')
        for a,b in zip(corners,corners[1:]+corners[:1]):
            beam('RoofFascia',a-Vector((0,0,.065)),b-Vector((0,0,.065)),.15,.15,'TrimIvory')
            beam('Gutter',a+Vector((0,0,.012)),b+Vector((0,0,.012)),.10,.12,'RoofClay')
    hiproof('MainHip',-5.60,2.18,-4.49,3.25,2.96,4.12)
    hiproof('GarageHip',1.78,5.53,-3.25,3.25,2.76,3.35)
    box('GarageRecess',(3.6,-2.94,1.35),(2.92,.14,2.28),'Recess',.012)
    box('GarageDoor',(3.6,-3.035,1.33),(2.73,.07,2.20),'TrimIvory',.018)
    for xx in (2.13,5.07):box('GarageJamb',(xx,-3.10,1.38),(.18,.25,2.43),'TrimIvory',.02)
    box('GarageHeader',(3.6,-3.10,2.58),(3.13,.29,.18),'TrimIvory',.02)
    if level<3:
        for z in (.56,1.07,1.58,2.09):
            for x in (2.92,4.28):
                box('GaragePanelShadow',(x,-3.082,z),(1.19,.022,.39),'Stone',.009)
                box('GaragePanel',(x,-3.105,z),(1.09,.023,.29),'TrimIvory',.012)
    # Porch lantern housing, warm amber glass in the same atlas (no realtime light).
    box('LanternBack',(-1.29,-3.10,2.08),(.14,.09,.35),'Hardware',.014)
    box('LanternGlass',(-1.29,-3.26,2.10),(.19,.20,.27),'Lamp',.012)
    for z in (1.93,2.27):box('LanternCap',(-1.29,-3.26,z),(.28,.28,.06),'Hardware',.014)
    for xx in (-1.4,-1.18):box('LanternCage',(xx,-3.36,2.10),(.025,.025,.29),'Hardware',.003)
    if level<3:
        for xx in (-5.43,5.41):
            box('Downpipe',(xx,-2.86,1.42),(.09,.09,2.76),'RoofClay',.016)
    # Fuller layered shrubs, with sparse individual leaf silhouettes only in LOD0.
    random.seed(288)
    for cx,radius in ((-4.75,.61),(-3.2,.36),(-2.35,.48),(.85,.54)):
        sphere('MulchBed',(cx,-4.82,.06),(radius+.12,.42,.055),'Mulch',10,5)
        count=5 if level<2 else 3 if level==2 else 1
        for i in range(count):
            ang=i*math.tau/count
            sphere('ShrubMass',(cx+math.cos(ang)*radius*.32,-4.82+math.sin(ang)*.18,.22+radius*.4),(radius*.65,.31,radius*.6),'Leaf' if i%2 else 'LeafLight',10,6)
        if level==0:
            for i in range(90):
                a=i*2.39996;phi=math.asin((i+.5)/90*1.4-.4)
                rr=math.cos(phi)*radius*.94
                z=.22+radius*.4+math.sin(phi)*radius*.66
                outline=[(-.18,0,0),(-.08,-.085,0),(.10,-.075,0),(.20,0,0),(.10,.075,0),(-.08,.085,0),(0,0,.038),(0,0,-.018)]
                faces=[(6,j,(j+1)%6) for j in range(6)]+[(7,(j+1)%6,j) for j in range(6)]
                leaf=raw('LeafBlade',outline,faces,'LeafLight' if i%3 else 'Leaf')
                leaf.location=(cx+math.cos(a)*rr,-4.82+math.sin(a)*rr*.99,z)
                leaf.rotation_euler=Vector((math.cos(a)*math.cos(phi),math.sin(a)*math.cos(phi),math.sin(phi))).to_track_quat('Z','Y').to_euler()
    if level<2:
        for cx in (-3.93,1.62):
            for i in range(7 if level==0 else 3):
                a=i*2.4;beam('OrnamentalGrass',(cx,-4.81,.08),(cx+math.cos(a)*.22,-4.81+math.sin(a)*.16,.30+(i%3)*.10),.035,.024,'LeafLight')
    for o in objects:
        bpy.context.view_layer.objects.active=o
        for mod in list(o.modifiers):bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();joined=bpy.context.object
    joined.name='QL_Concept_L'+str(level);joined.data.name=joined.name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    # One padded shared color/detail atlas replaces all architectural/foliage materials.
    keys=list(specs);uv=joined.data.uv_layers.active
    for poly in joined.data.polygons:
        key=joined.data.materials[poly.material_index].name.removeprefix('QLC_');idx=keys.index(key);col=idx%5;row=idx//5
        for loop in poly.loop_indices:
            old=uv.data[loop].uv.copy()
            if key=='Window':u,v=max(0,min(1,old.x)),max(0,min(1,old.y))
            elif key=='WallSheet':u,v=old.x%1,old.y%1
            else:u,v=.5,.5
            uv.data[loop].uv=((col+.08+u*.84)/5,(row+.08+v*.84)/4)
        poly.material_index=0
    joined.data.materials.clear();joined.data.materials.append(atlas_material)
    joined.data.calc_loop_triangles()
    stats.append({'level':level,'triangles':len(joined.data.loop_triangles),'vertices':len(joined.data.vertices),'materials':1,'submeshes':1})
    levels.append(joined);print('QUEENSLANDER_LOD',json.dumps(stats[-1]),flush=True)

# 1024px shared atlas: color cells with guard bands, siding and window details in their own cells.
keys=list(specs);pixels=np.ones((1024,1280,3),np.float32)
for i,key in enumerate(keys):
    row,col=divmod(i,5);rgb=np.array(specs[key][0]);tile=np.ones((256,256,3),np.float32)*rgb
    if key=='Window':tile=window.copy()
    if key=='WallSheet':
        yv=np.arange(256)[:,None]/256;shade=1-.13*np.exp(-(((yv*8)%1)/.035)**2);tile*=shade[:,:,None]
    pixels[row*256:(row+1)*256,col*256:(col+1)*256]=tile
atlas=image('QLC_Atlas',pixels)
atlas_material=bpy.data.materials.new('QLC_Atlas');atlas_material.use_nodes=True
nodes=atlas_material.node_tree.nodes;tex=nodes.new('ShaderNodeTexImage');tex.image=atlas
principled=next(n for n in nodes if n.type=='BSDF_PRINCIPLED');principled.inputs['Roughness'].default_value=.62
atlas_material.node_tree.links.new(tex.outputs['Color'],principled.inputs['Base Color'])
for lod in range(4):build(lod)
assert all(stats[i]['triangles']>stats[i+1]['triangles'] for i in range(3))
bpy.ops.object.select_all(action='SELECT')
fbx=OUT/'QueenslanderConcept_Concept.fbx'
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,axis_forward='-Z',axis_up='Y',use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
for i,o in enumerate(levels):o.hide_set(i>0);o.hide_render=i>0
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'QueenslanderConcept_Concept.blend'))
assert hashlib.sha256(SOURCE.read_bytes()).hexdigest()==source_hash
(OUT/'QueenslanderConcept_Concept.json').write_text(json.dumps({'blenderVersion':bpy.app.version_string,'originalSourceHash':source_hash,'sourcePreserved':True,'lods':stats,'materialsPerLod':1,'atlasSize':[1280,1024]},indent=2))
print('QUEENSLANDER_EXPORTED',fbx,flush=True)

