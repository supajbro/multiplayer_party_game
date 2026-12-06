"""Offline Blender 5.2 house art pass. Existing source, gameplay prefab and colliders stay intact.
Exports a new editable .blend and four deliberately authored, material-batched mesh LODs.
Front is Blender -Y, matching medium_house_01.fbx and its existing Unity access anchors.
"""
from pathlib import Path
import bpy, bmesh, math, random, json, hashlib
import numpy as np
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'ArtSource/Houses/MediumHouse01Concept'
OUT.mkdir(parents=True,exist_ok=True)
SOURCE=ROOT/'Assets/_Project/Models/Houses/MediumHouses/medium_house_01.blend'
source_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
bpy.ops.wm.open_mainfile(filepath=str(SOURCE),load_ui=False)
original_count=len([o for o in bpy.context.scene.objects if o.type=='MESH'])
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
palette={}
specs={
 'WallCream':((.49,.56,.60),.72,0), 'WallSheet':((.49,.56,.60),.72,0),
 'TrimIvory':((.94,.91,.82),.38,0), 'GableTimber':((.28,.20,.155),.65,0),
 'RoofClay':((.29,.225,.19),.56,0), 'RoofClayLight':((.36,.28,.23),.53,0),
 'RoofSheet':((.29,.225,.19),.56,0), 'Stone':((.57,.53,.46),.82,0),
 'StoneLight':((.67,.62,.53),.80,0), 'Concrete':((.62,.59,.52),.75,0),
 'Window':((1,1,1),.18,.15), 'Oak':((.44,.235,.105),.44,0),
 'Hardware':((.10,.12,.14),.34,.5), 'Brass':((.63,.45,.19),.28,.65),
 'Shutter':((.27,.35,.42),.6,0), 'Recess':((.075,.10,.115),.84,0), 'Leaf':((.20,.38,.12),.76,0),
 'LeafLight':((.32,.49,.17),.72,0), 'Mulch':((.19,.135,.085),.95,0),
 'Lamp':((1,.67,.27),.25,0),
}
for name,(rgb,rough,metal) in specs.items():
    m=bpy.data.materials.new('MH1C_'+name);m.use_nodes=True;m.diffuse_color=(*rgb,1)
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
wall_image=image('MH1C_Siding',np.repeat(tone[:,:,None],3,axis=2))
row=np.floor(y*8);tile=(x*8+(row%2)*.5)%1;tile_y=(y*8)%1
tone=.94-.15*np.exp(-(tile_y/.045)**2)-.10*np.exp(-(tile/.035)**2)+.055*np.exp(-((tile_y-.12)/.1)**2)
tone+=.022*np.sin(x*271)*np.sin(y*83)+rng.normal(0,.008,(size,size))
roof_image=image('MH1C_RoofTiles',np.repeat(tone[:,:,None],3,axis=2))
size=256;y,x=np.mgrid[0:size,0:size].astype(np.float32)/(size-1)
window=np.zeros((size,size,3),np.float32)
low=np.array([.24,.32,.25]);high=np.array([.42,.64,.75]);window[:]=low[None,None,:]*(1-y[:,:,None])+high[None,None,:]*y[:,:,None]
highlight=np.exp(-((x-(.22+y*.26))/.055)**2)*.13
window+=highlight[:,:,None]*np.array([.8,.9,1])[None,None,:]
window[:,:12]*=.73;window[:,-12:]*=.73;window[:10]*=.65
glass_image=image('MH1C_WindowReflection',window)
for key,im in [('WallSheet',wall_image),('RoofSheet',roof_image),('Window',glass_image)]:
    m=palette[key];nodes=m.node_tree.nodes;t=nodes.new('ShaderNodeTexImage');t.image=im
    m.node_tree.links.new(t.outputs['Color'],next(n for n in nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'])

root=bpy.data.objects.new('MediumHouse01Concept_Concept',None);scene.collection.objects.link(root)
root['source_reference']=str(SOURCE.relative_to(ROOT));root['front_axis']='-Y';root['authoring']='Explicit Blender concept-quality exterior pass'
levels=[];stats=[]

def build(level):
    collection=bpy.data.collections.new('MediumHouse01Concept_DetailLevel_'+str(level));scene.collection.children.link(collection)
    parent=bpy.data.objects.new('MediumHouse01Concept_Level_'+str(level),None);collection.objects.link(parent);parent.parent=root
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
        o=raw(name,verts,faces,material,bevel if level==0 else 0);o.location=p;return o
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
        for offset in (-w/6,w/6):box(name+'_Mullion',(x+offset,y-.105,z),(.065,.16,h-.04),'TrimIvory',.012)
        if level<3:box(name+'_ProjectingSill',(x,y-.18,z-h/2-.035),(w+.37,.43,.10),'TrimIvory',.025)
        if level==0:
            box(name+'_GlassTransom',(x,y-.11,z+h*.22),(w-.04,.13,.045),'TrimIvory',.008)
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

    box('Foundation',(0,0,.16),(17,6.24,.32),'Stone',.025)
    # Main facade openings line up with the existing delivery door and garage anchors.
    ground=[(-3.60,-1.90,.78,2.66),(1.90,3.60,.78,2.66),(-.68,.68,.27,2.90)]
    wall('MainFront',(-4.4,.32),(4.4,3.10),-3.1,ground)
    wall('LeftWingFront',(-7.93,.32),(-4.4,3.1),-2.9,[(-7.05,-5.35,.78,2.66)])
    wall('GarageFront',(4.4,.32),(8.57,3.1),-2.9,[(4.60,8.10,.27,2.72)])
    upper=[(x-.82,x+.82,3.54,5.32) for x in (-2.65,0,2.65)]
    wall('UpperFront',(-4.0,3.1),(4.0,5.84),-2.75,upper)
    wall('MainRear',(-4.4,.32),(4.4,3.10),3.1,[(-3.6,-1.9,.78,2.66),(1.9,3.6,.78,2.66)],True)
    wall('RearWings',(-7.93,.32),(8.57,3.10),2.95,[],True)
    wall('UpperRear',(-4,3.10),(4,5.84),2.85,upper,True)
    for x,y0,y1,z0,top,opening in [(-7.93,-2.9,2.95,.32,3.1,True),(8.57,-2.9,2.95,.32,3.1,False),(-4,-2.75,2.85,3.1,5.84,True),(4,-2.75,2.85,3.1,5.84,True)]:
        first=len(objects);wall('SideBoards',(y0,z0),(y1,top),0,[(-.85,.85,z0+.50,top-.42)] if opening else [])
        for o in objects[first:]:
            sx,sy=o.location.x,o.location.y;o.location.x=x+sy*(1 if x<0 else -1);o.location.y=sx*(1 if x>0 else -1);o.rotation_euler.z=(-1 if x<0 else 1)*math.pi/2
        if opening:window('SideWindow',x+(-.14 if x<0 else .14),0,(z0+top+.08)/2,1.6,top-z0-1.0,(-1 if x<0 else 1)*math.pi/2)
    for x,y,top,base in [(-7.96,-2.98,3.1,.32),(-4.36,-3.17,3.1,.32),(4.36,-3.17,3.1,.32),(8.60,-2.98,3.1,.32),(-4.04,-2.82,5.84,3.1),(4.04,-2.82,5.84,3.1),(-4.04,2.91,5.84,3.1),(4.04,2.91,5.84,3.1)]:
        box('CornerBoard',(x,y,(base+top)/2),(.19,.21,top-base),'TrimIvory',.02)
    box('StoreyBelt',(0,-2.84,3.16),(8.2,.23,.17),'TrimIvory',.018)
    for x,y in ((-6.2,-3.03),(-2.75,-3.23),(2.75,-3.23)):
        window('GroundWindow',x,y,1.72,1.65,1.80)
    for x in (-2.65,0,2.65):window('UpperWindow',x,-2.89,4.43,1.60,1.74)
    for x in (-2.75,2.75):window('RearGroundWindow',x,3.24,1.72,1.65,1.80,math.pi)
    for x in (-2.65,0,2.65):window('RearUpperWindow',x,2.98,4.43,1.60,1.74,math.pi)
    # Shutters are substantial silhouettes at distance; individual louvers only in near LODs.
    for x in (-2.65,0,2.65):
        for side in (-1,1):
            xx=x+side*1.03;box('Shutter',(xx,-2.91,4.43),(.31,.12,1.87),'Shutter',.012)
            if level<2:
                n=12 if level==0 else 6
                for i in range(n):box('ShutterLouvre',(xx,-3.0,3.55+(i+.5)*1.75/n),(.25,.035,.065),'Shutter',.004)
    # Foundations stop at openings rather than crossing the garage or front door.
    for a,b,y in [(-7.93,-4.4,-3.01),(-4.4,-.72,-3.21),(.72,4.4,-3.21),(4.4,4.60,-3.01),(8.10,8.57,-3.01)]:
        box('LimestonePlinth',((a+b)/2,y,.47),(b-a,.20,.33),'Stone',.012)
        box('StoneCap',((a+b)/2,y,.67),(b-a,.25,.085),'StoneLight',.012)
    box('DoorRecess',(0,-3.25,1.59),(1.48,.15,2.69),'Recess',.01)
    box('OakDoor',(0,-3.43,1.54),(1.20,.14,2.49),'Oak',.02)
    for x in (-.73,.73):box('DoorJamb',(x,-3.54,1.60),(.18,.28,2.80),'TrimIvory',.022)
    box('DoorHeader',(0,-3.54,3.0),(1.68,.30,.18),'TrimIvory',.022)
    for x in (-.29,.29):
        for z in (.76,1.29):
            box('DoorPanelShadow',(x,-3.515,z),(.48,.03,.42),'GableTimber',.008)
            box('DoorPanel',(x,-3.54,z),(.37,.025,.32),'Oak',.012)
    for x in (-.28,0,.28):
        for z in (1.92,2.27):box('DoorGlass',(x,-3.515,z),(.21,.022,.27),'Window',.008)
    box('BrassEscutcheon',(.43,-3.56,1.38),(.09,.045,.27),'Brass',.016)
    box('BrassLever',(.35,-3.63,1.43),(.23,.07,.05),'Brass',.014)
    for name,cx,w,back,front,z,h in [('Porch',0,4.2,-2.9,-4.87,.18,.39),('TopStep',0,3.6,-4.73,-5.08,.14,.28),('LowerStep',0,3.8,-4.95,-5.40,0,.22)]:
        box(name,(cx,(back+front)/2,z+h/2),(w,back-front,h),'StoneLight',.022)
    for x in (-1.42,1.42):
        box('PorchPostStoneBase',(x,-4.47,.89),(.72,.73,1.05),'Stone',.025)
        box('PorchStoneCap',(x,-4.47,1.44),(.86,.85,.14),'StoneLight',.02)
        box('PorchColumn',(x,-4.47,2.26),(.44,.45,1.60),'TrimIvory',.022)
        box('ColumnCapital',(x,-4.47,3.08),(.64,.65,.16),'TrimIvory',.02)
        if level<2:
            for row in range(4):
                for col in range(2):box('LimestoneBlock',(x-.18+col*.36,-4.86,.52+row*.22),(.335,.06,.19),'StoneLight' if (row+col)%3 else 'Stone',.009)
    def roofplane(name,face,rows,cols):
        # A solid deck, then a clean regular tile grid with narrow gaps and no coplanar overlaps.
        n=len(face);offset=Vector((0,0,.10))
        raw(name+'Deck',list(face)+[v-offset for v in face],[tuple(range(n)),tuple(reversed(range(n,n*2)))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],'RoofSheet')
        if level>1:return
        a,b,c=face[:3];d=face[3] if n==4 else c
        rows=rows if level==0 else max(3,rows//2);cols=cols if level==0 else max(4,cols//2)
        for row in range(rows):
            v0=(row+.025)/rows;v1=(row+.975)/rows
            for col in range(cols):
                u0=(col+.02)/cols;u1=(col+.98)/cols
                def p(u,v):return a.lerp(b,u).lerp(d.lerp(c,u),v)+Vector((0,0,.025))
                vs=[p(u0,v0),p(u1,v0),p(u1,v1),p(u0,v1)]
                if (vs[1]-vs[0]).length<.025:continue
                raw(name+'Shingle',vs+[v-Vector((0,0,.025)) for v in vs],[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],'RoofClayLight' if (row*13+col*7)%17==0 else 'RoofClay')
    def gable(name,x0,x1,y0,y1,eave,peak,along_x=True):
        if along_x:
            ridge0=Vector((x0,0,peak));ridge1=Vector((x1,0,peak))
            for y in (y0,y1):
                face=[Vector((x0,y,eave)),Vector((x1,y,eave)),ridge1,ridge0]
                if y>0:face=list(reversed(face))
                roofplane(name,face,9,24)
            for x in (x0+.08,x1-.08):
                raw(name+'Gable',[(x,y0,eave),(x,y1,eave),(x,0,peak)],[(2,1,0) if x<0 else (0,1,2)],'WallSheet')
                for y in (y0,y1):beam('GableRake',(x,y,eave),(x,0,peak),.15,.16,'TrimIvory')
            for y in (y0,y1):
                box('Soffit',((x0+x1)/2,y,eave-.09),(x1-x0,.21,.18),'TrimIvory',.016)
                box('Gutter',((x0+x1)/2,y-.035,eave+.005),(x1-x0,.11,.11),'TrimIvory',.025)
        else:
            cx=(x0+x1)/2;ridge0=Vector((cx,y0,peak));ridge1=Vector((cx,y1,peak))
            for x in (x0,x1):
                face=[Vector((x,y0,eave)),Vector((x,y1,eave)),ridge1,ridge0]
                if x<x0+.01:face=list(reversed(face))
                roofplane(name,face,5,6)
            raw('PorticoPediment',[(x0,y0+.08,eave),(x1,y0+.08,eave),(cx,y0+.08,peak)],[(0,1,2)],'WallSheet')
            for x in (x0,x1):beam('PorticoRake',(x,y0-.02,eave),(cx,y0-.02,peak),.18,.20,'TrimIvory')
            box('PedimentBase',(cx,y0-.02,eave),(x1-x0,.23,.19),'TrimIvory',.02)
        beam('RoofRidge',ridge0+Vector((0,0,.045)),ridge1+Vector((0,0,.045)),.12,.13,'RoofClayLight')
    def hip(name,x0,x1,y0,y1,eave,peak):
        cy=(y0+y1)/2;inset=(x1-x0)*.24
        r0=Vector((x0+inset,cy,peak));r1=Vector((x1-inset,cy,peak))
        cs=[Vector((x0,y0,eave)),Vector((x1,y0,eave)),Vector((x1,y1,eave)),Vector((x0,y1,eave))]
        for face in [(cs[0],cs[1],r1,r0),(cs[1],cs[2],r1),(cs[2],cs[3],r0,r1),(cs[3],cs[0],r0)]:roofplane(name,face,8,12)
        beam('HipRidge',r0,r1,.12,.13,'RoofClayLight')
        for c in cs:beam('HipCap',c,min((r0,r1),key=lambda r:(r-c).length),.09,.10,'RoofClayLight')
        for a,b in zip(cs,cs[1:]+cs[:1]):
            beam('WingFascia',a-Vector((0,0,.07)),b-Vector((0,0,.07)),.16,.19,'TrimIvory')
            beam('WingGutter',a,b,.10,.11,'TrimIvory')
    gable('MainRoof',-4.70,4.70,-3.65,3.65,5.84,7.28)
    hip('LeftWingRoof',-8.18,-4.10,-3.26,3.26,3.14,4.35)
    hip('GarageRoof',3.84,8.87,-3.26,3.26,3.14,4.35)
    gable('PorticoRoof',-1.87,1.87,-5.22,-2.88,3.36,4.23,False)
    box('Chimney',( -2.60,.85,7.12),(.70,.64,1.02),'Stone',.02)
    box('ChimneyCap',(-2.60,.85,7.66),(.86,.80,.15),'StoneLight',.018)
    if level<2:
        for row in range(4):
            for col in range(2):box('ChimneyStone',(-2.78+col*.36,.51,6.80+row*.21),(.33,.045,.18),'StoneLight',.009)
    for x,z,y in ((-7.97,3.10,-2.89),(8.64,3.1,-2.89),(-4.15,5.72,-2.82),(4.15,5.72,-2.82)):
        if level<3:box('Downpipe',(x,y,z/2),(.10,.10,z),'TrimIvory',.02)
    for x,y in ((-1.02,-3.40),(4.03,-3.17),(8.55,-3.01)):
        box('LanternBackplate',(x,y,2.25),(.16,.09,.50),'Hardware',.012)
        box('LanternGlass',(x,y-.17,2.26),(.19,.20,.32),'Lamp',.008)
        for z in (2.06,2.46):box('LanternCap',(x,y-.17,z),(.29,.29,.065),'Hardware',.01)
        for xx in (x-.11,x+.11):box('LanternFrame',(xx,y-.28,2.26),(.028,.025,.36),'Hardware',.003)
    # Single garage: recessed opaque glazing, regular inset panels, finished frame.
    box('GarageRecess',(6.35,-2.95,1.5),(3.58,.16,2.50),'Recess',.012)
    box('GarageDoor',(6.35,-3.065,1.49),(3.42,.10,2.42),'TrimIvory',.02)
    for x in (4.51,8.19):box('GarageJamb',(x,-3.14,1.54),(.19,.28,2.64),'TrimIvory',.022)
    box('GarageHeader',(6.35,-3.14,2.92),(3.94,.31,.20),'TrimIvory',.022)
    for x in (5.07,5.92,6.77,7.62):
        box('GarageGlazingGasket',(x,-3.13,2.35),(.74,.035,.39),'Recess',.008)
        box('GarageUpperGlazing',(x,-3.155,2.35),(.64,.020,.29),'Window',.006)
    if level<3:
        for x in (5.50,7.20):
            for z in (.77,1.53):
                box('GaragePanelShadow',(x,-3.13,z),(1.43,.030,.58),'Stone',.01)
                box('GaragePanel',(x,-3.155,z),(1.30,.025,.45),'TrimIvory',.012)
    for x in (6.24,6.46):box('GarageHandle',(x,-3.21,1.13),(.055,.070,.29),'Hardware',.012)
    # Organic foliage stays opaque and material-batched, avoiding alpha overdraw.
    for cx,cy,r in [(-7.3,-3.75,.62),(-5.10,-3.75,.53),(-3.2,-4.05,.62),(3.12,-4.05,.65),(8.55,-3.60,.45)]:
        sphere('Mulch',(cx,cy,.07),(r+.36,.55,.06),'Mulch',10,4)
        sphere('ShrubCore',(cx,cy,.35+r*.35),(r*.80,r*.69,r*.65),'Leaf',10,6)
        if level==0:
            for i in range(80):
                a=i*2.39996;phi=math.asin((i+.5)/80*1.6-.6)
                outline=[(-.18,0,0),(-.08,-.085,0),(.10,-.075,0),(.20,0,0),(.10,.075,0),(-.08,.085,0),(0,0,.038),(0,0,-.018)]
                faces=[(6,j,(j+1)%6) for j in range(6)]+[(7,(j+1)%6,j) for j in range(6)]
                o=raw('LeafBlade',outline,faces,'LeafLight' if i%3 else 'Leaf')
                o.location=(cx+math.cos(a)*math.cos(phi)*r*.86,cy+math.sin(a)*math.cos(phi)*r*.76,.35+r*.35+math.sin(phi)*r*.70)
                o.rotation_euler=Vector((math.cos(a)*math.cos(phi),math.sin(a)*math.cos(phi),math.sin(phi))).to_track_quat('Z','Y').to_euler()
        elif level<3:
            for i in range(3):sphere('FoliageCluster',(cx+math.cos(i*2.4)*r*.3,cy+math.sin(i*2.4)*r*.2,.50+r*.25),(r*.58,r*.55,r*.54),'LeafLight',8,5)
    if level<2:
        for cx,cy in ((-6.1,-3.85),(-2.3,-4.16),(2.28,-4.13),(7.9,-3.65)):
            for i in range(6):
                a=i*2.4;beam('GrassBlade',(cx,cy,.10),(cx+math.cos(a)*.28,cy+math.sin(a)*.18,.44+(i%2)*.15),.035,.022,'LeafLight')
            if level==0:
                for i in range(3):
                    x=cx+.15*math.cos(i*2.4);y=cy+.13*math.sin(i*2.4);z=.40+i*.04
                    beam('FlowerStem',(x,y,.12),(x,y,z),.018,.018,'Leaf')
                    for j in range(5):sphere('FlowerPetal',(x+math.cos(j*math.tau/5)*.065,y+math.sin(j*math.tau/5)*.065,z),(.055,.035,.025),'TrimIvory',6,3)
                    sphere('FlowerCenter',(x,y,z+.015),(.03,.03,.02),'Lamp',6,3)
    graph=bpy.context.evaluated_depsgraph_get()
    evaluated=[(o,bpy.data.meshes.new_from_object(o.evaluated_get(graph),preserve_all_data_layers=True,depsgraph=graph)) for o in objects if o.modifiers]
    for o,mesh in evaluated:
        o.modifiers.clear();o.data=mesh
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();joined=bpy.context.object
    joined.name='MH1_Concept_L'+str(level);joined.data.name=joined.name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    # One padded shared color/detail atlas replaces all architectural/foliage materials.
    keys=list(specs);uv=joined.data.uv_layers.active
    for poly in joined.data.polygons:
        key=joined.data.materials[poly.material_index].name.removeprefix('MH1C_');idx=keys.index(key);col=idx%5;row=idx//5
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
    levels.append(joined);print('MEDIUM_HOUSE01_LOD',json.dumps(stats[-1]),flush=True)

# 1024px shared atlas: color cells with guard bands, siding and window details in their own cells.
keys=list(specs);pixels=np.ones((1024,1280,3),np.float32)
for i,key in enumerate(keys):
    row,col=divmod(i,5);rgb=np.array(specs[key][0]);tile=np.ones((256,256,3),np.float32)*rgb
    if key=='Window':tile=window.copy()
    if key=='WallSheet':
        yv=np.arange(256)[:,None]/256;shade=1-.13*np.exp(-(((yv*8)%1)/.035)**2);tile*=shade[:,:,None]
    pixels[row*256:(row+1)*256,col*256:(col+1)*256]=tile
atlas=image('MH1C_Atlas',pixels)
emission=np.zeros((512,512,3),np.float32);emission[384:,410:]=1
image('MH1C_Emission',emission)
atlas_material=bpy.data.materials.new('MH1C_Atlas');atlas_material.use_nodes=True
nodes=atlas_material.node_tree.nodes;tex=nodes.new('ShaderNodeTexImage');tex.image=atlas
principled=next(n for n in nodes if n.type=='BSDF_PRINCIPLED');principled.inputs['Roughness'].default_value=.62
atlas_material.node_tree.links.new(tex.outputs['Color'],principled.inputs['Base Color'])
for lod in range(4):build(lod)
assert all(stats[i]['triangles']>stats[i+1]['triangles'] for i in range(3))
bpy.ops.object.select_all(action='SELECT')
fbx=OUT/'MediumHouse01Concept_Concept.fbx'
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,axis_forward='-Z',axis_up='Y',use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
for i,o in enumerate(levels):o.hide_set(i>0);o.hide_render=i>0
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MediumHouse01Concept_Concept.blend'))
assert hashlib.sha256(SOURCE.read_bytes()).hexdigest()==source_hash
(OUT/'MediumHouse01Concept_Concept.json').write_text(json.dumps({'blenderVersion':bpy.app.version_string,'originalSourceHash':source_hash,'sourcePreserved':True,'lods':stats,'materialsPerLod':1,'atlasSize':[1280,1024]},indent=2))
print('MEDIUM_HOUSE01_EXPORTED',fbx,flush=True)

