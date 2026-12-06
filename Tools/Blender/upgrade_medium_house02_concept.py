"""Offline Blender 5.2 house art pass. Existing source, gameplay prefab and colliders stay intact.
Exports a new editable .blend and four deliberately authored, material-batched mesh LODs.
Front is Blender -Y, matching medium_house_02.fbx and its existing Unity access anchors.
"""
from pathlib import Path
import bpy, bmesh, math, random, json, hashlib
import numpy as np
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'ArtSource/Houses/MediumHouse02Concept'
OUT.mkdir(parents=True,exist_ok=True)
SOURCE=ROOT/'Assets/_Project/Models/Houses/MediumHouses/medium_house_02.blend'
source_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
bpy.ops.wm.open_mainfile(filepath=str(SOURCE),load_ui=False)
original_count=len([o for o in bpy.context.scene.objects if o.type=='MESH'])
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
palette={}
specs={
 'WallCream':((.82,.77,.66),.72,0), 'WallSheet':((.62,.36,.15),.72,0),
 'TrimIvory':((.94,.91,.82),.38,0), 'GableTimber':((.28,.20,.155),.65,0),
 'RoofClay':((.12,.17,.22),.56,0), 'RoofClayLight':((.18,.23,.28),.53,0),
 'RoofSheet':((.12,.17,.22),.56,0), 'Stone':((.65,.58,.47),.82,0),
 'StoneLight':((.76,.69,.57),.80,0), 'Concrete':((.62,.59,.52),.75,0),
 'Window':((1,1,1),.18,.15), 'Oak':((.62,.36,.15),.44,0),
 'Hardware':((.10,.12,.14),.34,.5), 'Brass':((.63,.45,.19),.28,.65),
 'Shutter':((.58,.55,.50),.6,0), 'Recess':((.075,.10,.115),.84,0), 'Leaf':((.20,.38,.12),.76,0),
 'LeafLight':((.32,.49,.17),.72,0), 'Mulch':((.19,.135,.085),.95,0),
 'Lamp':((1,.67,.27),.25,0),
}
for name,(rgb,rough,metal) in specs.items():
    m=bpy.data.materials.new('MH2C_'+name);m.use_nodes=True;m.diffuse_color=(*rgb,1)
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
wall_image=image('MH2C_Siding',np.repeat(tone[:,:,None],3,axis=2))
row=np.floor(y*8);tile=(x*8+(row%2)*.5)%1;tile_y=(y*8)%1
tone=.94-.15*np.exp(-(tile_y/.045)**2)-.10*np.exp(-(tile/.035)**2)+.055*np.exp(-((tile_y-.12)/.1)**2)
tone+=.022*np.sin(x*271)*np.sin(y*83)+rng.normal(0,.008,(size,size))
roof_image=image('MH2C_RoofTiles',np.repeat(tone[:,:,None],3,axis=2))
size=256;y,x=np.mgrid[0:size,0:size].astype(np.float32)/(size-1)
window=np.zeros((size,size,3),np.float32)
low=np.array([.24,.32,.25]);high=np.array([.42,.64,.75]);window[:]=low[None,None,:]*(1-y[:,:,None])+high[None,None,:]*y[:,:,None]
highlight=np.exp(-((x-(.22+y*.26))/.055)**2)*.13
window+=highlight[:,:,None]*np.array([.8,.9,1])[None,None,:]
window[:,:12]*=.73;window[:,-12:]*=.73;window[:10]*=.65
glass_image=image('MH2C_WindowReflection',window)
for key,im in [('WallSheet',wall_image),('RoofSheet',roof_image),('Window',glass_image)]:
    m=palette[key];nodes=m.node_tree.nodes;t=nodes.new('ShaderNodeTexImage');t.image=im
    m.node_tree.links.new(t.outputs['Color'],next(n for n in nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'])

root=bpy.data.objects.new('MediumHouse02Concept_Concept',None);scene.collection.objects.link(root)
root['source_reference']=str(SOURCE.relative_to(ROOT));root['front_axis']='-Y';root['authoring']='Explicit Blender concept-quality exterior pass'
levels=[];stats=[]

def build(level):
    collection=bpy.data.collections.new('MediumHouse02Concept_DetailLevel_'+str(level));scene.collection.children.link(collection)
    parent=bpy.data.objects.new('MediumHouse02Concept_Level_'+str(level),None);collection.objects.link(parent);parent.parent=root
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

    def panel(name,x0,x1,z0,z1,y,holes=(),mat='WallCream'):
        xs=sorted({x0,x1,*[v for h in holes for v in h[:2]]});zs=sorted({z0,z1,*[v for h in holes for v in h[2:]]})
        for a,b in zip(xs,xs[1:]):
            for c,d in zip(zs,zs[1:]):
                if b-a<.002 or d-c<.002 or any(h[0]<(a+b)/2<h[1] and h[2]<(c+d)/2<h[3] for h in holes):continue
                box(name,((a+b)/2,y,(c+d)/2),(b-a,.18,d-c),mat,.01)
    def sidepanel(name,x,y0,y1,z0,z1,holes=(),mat='WallCream'):
        first=len(objects);panel(name,y0,y1,z0,z1,0,holes,mat)
        for o in objects[first:]:
            a,b=o.location.x,o.location.y;o.location.x=x+b*(1 if x<0 else -1);o.location.y=a*(1 if x>0 else -1);o.rotation_euler.z=(-1 if x<0 else 1)*math.pi/2
    def wedge(name,x0,x1,y0,y1,z0,z1,bottom,mat):
        verts=[(x0,y0,z0),(x1,y0,z1),(x1,y1,z1),(x0,y1,z0),(x0,y0,bottom),(x1,y0,bottom),(x1,y1,bottom),(x0,y1,bottom)]
        return raw(name,verts,[(0,1,2,3),(7,6,5,4),(4,5,1,0),(5,6,2,1),(6,7,3,2),(7,4,0,3)],mat)
    def modernwindow(name,x,y,z,w,h,angle=0):
        first=len(objects)
        box(name+'Reveal',(x,y+.07,z),(w+.10,.16,h+.10),'Recess',.015)
        glass=box(name+'Glass',(x,y-.04,z),(w-.15,.035,h-.15),'Window',.008)
        for poly in glass.data.polygons:
            for i in poly.loop_indices:
                v=glass.data.vertices[glass.data.loops[i].vertex_index].co
                glass.data.uv_layers.active.data[i].uv=(v.x/(w-.15)+.5,v.z/(h-.15)+.5)
        for side in (-1,1):
            box(name+'Jamb',(x+side*w/2,y-.08,z),(.085,.22,h+.17),'Hardware',.014)
            box(name+'HeadSill',(x,y-.08,z+side*h/2),(w+.15,.22,.085),'Hardware',.014)
        for offset in ((-w/6,w/6) if w>2.4 else (0,)):
            box(name+'Mullion',(x+offset,y-.115,z),(.055,.09,h-.08),'Hardware',.008)
        if h>3:
            for zz in (1.7,3.3,4.9):box(name+'Transom',(x,y-.13,zz),(w-.08,.10,.065),'Hardware',.008)
        if level<3:box(name+'StoneSill',(x,y-.16,z-h/2-.08),(w+.27,.38,.12),'StoneLight',.018)
        if level<2 and h<3:
            for i in range(3):box(name+'BlindSlat',(x,y-.135,z+h*.29-i*.10),(w-.15,.035,.020),'TrimIvory',0)
        if angle:
            for o in objects[first:]:
                a,b=o.location.x-x,o.location.y-y;o.location.x=x+math.cos(angle)*a-math.sin(angle)*b;o.location.y=y+math.sin(angle)*a+math.cos(angle)*b;o.rotation_euler.z+=angle
    # Separate wall panels preserve real dark reveals rather than burying glazing behind solid walls.
    box('Foundation',(.30,.05,.12),(17.1,6.15,.24),'Concrete',.025)
    panel('LeftFacade',-7.93,-4.38,.24,3.24,-2.9,[(-7.55,-4.75,.76,2.74)])
    panel('TowerFacade',-4.4,-1,.24,6.80,-3.05,[(-3.49,-1.91,.61,6.29)],'Stone')
    wedge('TowerWallCap',-4.4,-1,-3.05,3,7.875,6.89,6.79,'Stone')
    panel('UpperFacade',-1.4,4.4,3.40,6.40,-2.79,[(-.38,3.38,4.49,6.21)],'WallSheet')
    wedge('UpperWallCap',-1.4,4.4,-2.79,2.85,7.40,6.60,6.39,'WallSheet')
    panel('RecessedEntrance',-.8,4,.24,3.50,-3.05,[(.74,2.36,.57,3.20)])
    panel('GarageFacade',4.12,8.57,.24,3.24,-2.9,[(4.32,8.38,.20,3.10)])
    wedge('LeftWingWallCap',-7.93,-4.38,-2.9,3.0,3.42,3.88,3.239,'WallCream')
    wedge('GarageWallCap',4.12,8.57,-2.9,3.0,3.81,3.43,3.239,'WallCream')
    sidepanel('LeftWall',-7.93,-2.9,3,.24,3.24,[(-.2,1.4,1.04,2.56)])
    sidepanel('GarageSide',8.57,-2.9,3,.24,3.24,[(-.1,1.5,1.04,2.56)])
    sidepanel('TowerSide',-4.4,-3.05,3,.24,6.80,[(-.2,1.4,4.54,6.06)],'Stone')
    sidepanel('UpperSide',4.4,-2.79,2.85,3.4,6.4,[(-.2,1.4,4.44,5.96)],'WallSheet')
    panel('RearWall',-7.93,8.57,.24,3.24,3.0,[(-4.15,-1.05,.32,2.97),(.95,4.05,.32,2.97)])
    panel('RearUpper',-1.4,4.4,3.4,6.4,2.85,[(-.9,.9,4.47,6.03),(1.5,3.3,4.47,6.03)],'WallSheet')
    panel('RearTower',-4.4,-1,.24,6.8,3.0,[],'Stone')
    # Cedar weatherboards follow the sloping top line and wrap around the visible side.
    if level<2:
        pitch=.20 if level==0 else .38
        for row in range(int(4.0/pitch)):
            z=3.44+(row+.5)*pitch
            maxx=min(4.4,-1.4+(7.40-z)/.8*5.8)
            if maxx<=-1.4:continue
            spans=[(-1.4,maxx)]
            if 4.43<z<6.27:spans=[(-1.4,-.44),(3.44,maxx)]
            for a,b in spans:
                if b>a:box('CedarWeatherboard',((a+b)/2,-2.915,z),(b-a,.055,pitch-.015),'Oak' if row%5 else 'WallSheet',.008)
        for row in range(int(3.0/pitch)):
            z=3.43+(row+.5)*pitch
            for a,b in ([(-2.79,-.28),(1.48,2.85)] if 4.38<z<6.02 else [(-2.79,2.85)]):
                box('SideCedarBoard',(4.515,(a+b)/2,z),(.055,b-a,pitch-.015),'Oak',.008)
    # Varied limestone courses stop at the feature glazing; coarse LODs keep the broad tower silhouette.
    if level<2:
        random.seed(202);pitch=.31 if level==0 else .59
        for row in range(int(7.9/pitch)):
            z=.24+(row+.5)*pitch
            span=[(-4.4,-1)] if z<.55 or z>6.35 else [(-4.4,-3.55),(-1.85,-1)]
            for a,b in span:
                width=.54 if level==0 else .95;count=max(1,math.ceil((b-a)/width))
                for j in range(count):
                    x=a+(j+.5)*(b-a)/count;top=7.875-(x+4.4)*.985/3.4
                    height=min(pitch-.025,2*(top-z)-.025)
                    if height>.05:box('LimestoneBlock',(x,-3.175,z),((b-a)/count-.022,.075,height),'StoneLight' if random.random()>.5 else 'Stone',.012)
        for row in range(10 if level==0 else 5):
            z=3.4+(row+.5)*(.34 if level==0 else .68)
            for j in range(8 if level==0 else 4):
                yy=-3+(j+.5)*6/(8 if level==0 else 4)
                if -.25<yy<1.45 and 4.45<z<6.12:continue
                box('SideLimestoneBlock',(-4.525,yy,z),(.075,6/(8 if level==0 else 4)-.025,.31 if level==0 else .65),'StoneLight' if (row+j)%3 else 'Stone',.010)
    modernwindow('TallFeature',-2.7,-3.27,3.45,1.55,5.65)
    modernwindow('LeftFront',-6.15,-3.04,1.75,2.8,1.95)
    modernwindow('UpperFront',1.5,-3.01,5.35,3.7,1.65)
    modernwindow('LeftSide',-8.07,.6,1.8,1.6,1.5,-math.pi/2)
    modernwindow('GarageSide',8.71,.7,1.8,1.6,1.5,math.pi/2)
    modernwindow('TowerSide',-4.54,.6,5.3,1.6,1.5,-math.pi/2)
    modernwindow('UpperSide',4.55,.6,5.2,1.6,1.5,math.pi/2)
    for x in (0,2.4):modernwindow('RearUpper',x,2.99,5.25,1.75,1.5,math.pi)
    for x in (-2.6,2.5):modernwindow('RearSliding',x,3.14,1.65,3.1,2.65,math.pi)
    def skillion(name,x0,x1,y0,y1,z0,z1):
        # True solid metal roof and a lighter soffit; standing seams follow the drainage slope.
        verts=[(x0,y0,z0),(x1,y0,z1),(x1,y1,z1),(x0,y1,z0),(x0,y0,z0-.17),(x1,y0,z1-.17),(x1,y1,z1-.17),(x0,y1,z0-.17)]
        raw(name,verts,[(0,1,2,3),(7,6,5,4),(4,5,1,0),(5,6,2,1),(6,7,3,2),(7,4,0,3)],'RoofSheet')
        if level<2:
            count=14 if level==0 else 7
            for j in range(1,count):
                y=y0+j*(y1-y0)/count
                beam('RaisedStandingSeam',(x0,y,z0+.022),(x1,y,z1+.022),.026,.030,'RoofClayLight')
        for y in (y0,y1):
            beam('MetalFascia',(x0,y,z0-.07),(x1,y,z1-.07),.12,.17,'RoofClay')
            beam('LightSoffitEdge',(x0+.03,y,z0-.17),(x1-.03,y,z1-.17),.10,.12,'TrimIvory')
        for x,z in ((x0,z0),(x1,z1)):
            box('RoofEdge',(x,(y0+y1)/2,z-.05),(.11,y1-y0,.14),'RoofClay',.015)
        x,z=(x1,z1) if z1<z0 else (x0,z0)
        box('RainGutter',(x,(y0+y1)/2,z-.055),(.14,y1-y0,.12),'RoofClay',.024)
    skillion('TowerRoof',-4.62,-.85,-3.55,3.3,8.15,7.06)
    skillion('UpperRoof',-1.65,4.85,-3.25,3.25,7.65,6.75)
    skillion('LeftRoof',-8.5,-4.28,-3.4,3.5,3.55,4.10)
    skillion('GarageRoof',4.15,9.195,-3.4,3.5,4.0,3.55)
    box('Canopy',(1.55,-3.77,3.65),(4.8,2.45,.22),'RoofClay',.025)
    box('CanopySoffit',(1.55,-3.77,3.50),(4.62,2.30,.10),'TrimIvory',.018)
    for x in (-.55,3.65):
        box('TimberPorchPost',(x,-4.57,2.02),(.23,.26,2.88),'Oak',.020)
        box('PostFoot',(x,-4.57,.64),(.30,.33,.15),'Hardware',.010)
    box('PorchSlab',(1.55,-3.90,.35),(4.35,2.10,.46),'Concrete',.020)
    for i in range(3):box('EntryStep',(1.55,-5.0-i*.33,.42-i*.13),(2.65,.40,.24),'StoneLight',.018)
    box('RearPatio',(0,4.45,.11),(8.4,2.78,.22),'Concrete',.016)
    box('DoorReveal',(1.55,-3.10,1.88),(1.66,.18,2.69),'Recess',.012)
    box('CedarFrontDoor',(1.55,-3.24,1.85),(1.41,.13,2.50),'Oak',.020)
    for x in (.75,2.35):box('DoorJamb',(x,-3.27,1.88),(.11,.19,2.73),'Oak',.014)
    box('DoorHeader',(1.55,-3.27,3.26),(1.72,.19,.13),'Oak',.014)
    for z in (1.0,1.55,2.1,2.65):
        box('DoorGlassGasket',(1.62,-3.323,z),(.96,.027,.28),'Hardware',.006)
        box('DoorGlass',(1.62,-3.35,z),(.86,.020,.19),'Window',.005)
    box('BrassHandleBackplate',(1.01,-3.35,1.8),(.08,.045,.39),'Brass',.010)
    box('BrassLever',(.95,-3.43,1.87),(.20,.07,.045),'Brass',.010)
    # Garage is a single opaque panelled door with four dark upper glazing panels.
    box('GarageReveal',(6.35,-2.99,1.62),(4.06,.20,2.96),'Recess',.015)
    box('GarageDoor',(6.35,-3.12,1.57),(3.82,.13,2.72),'Shutter',.018)
    for x in (4.30,8.40):box('GarageJamb',(x,-3.11,1.65),(.12,.24,3.0),'Hardware',.014)
    box('GarageHeader',(6.35,-3.11,3.16),(4.22,.24,.12),'Hardware',.014)
    for x in (5.05,5.92,6.79,7.66):
        box('GarageGlazingFrame',(x,-3.20,2.61),(.78,.030,.33),'Hardware',.006)
        box('GarageGlazing',(x,-3.23,2.61),(.68,.020,.23),'Window',.005)
    if level<3:
        for z in (.65,1.13,1.61,2.09):box('GaragePanelJoint',(6.35,-3.202,z),(3.77,.025,.012),'Recess',0)
    box('GarageHandle',(6.35,-3.25,.60),(.38,.07,.06),'Hardware',.012)
    for x in (.15,2.95,8.60):
        box('SconceBack',(x,-3.17,2.26),(.18,.09,.49),'Hardware',.012)
        box('SconceGlass',(x,-3.30,2.26),(.13,.15,.33),'Lamp',.008)
        for z in (2.04,2.48):box('SconceCap',(x,-3.30,z),(.22,.23,.06),'Hardware',.008)
        for xx in (x-.085,x+.085):box('SconceCage',(xx,-3.39,2.26),(.025,.025,.39),'Hardware',.003)
    if level<3:
        for x,y,h in ((-.80,-3.24,7.05),(4.89,-3.05,6.70),(9.0,-3.14,3.5)):
            box('Downpipe',(x,y,h/2),(.095,.095,h),'Hardware',.016)
            box('PipeShoe',(x-.025,y-.07,.13),(.14,.20,.12),'Hardware',.010)
    # A long raised limestone planter keeps the original footprint while varying the planting rhythm.
    box('RaisedPlanter',(-5.90,-3.79,.25),(4.90,1.15,.50),'Stone',.018)
    box('PlanterCap',(-5.90,-3.79,.52),(5.00,1.22,.09),'StoneLight',.016)
    box('PlanterSoil',(-5.90,-3.79,.58),(4.72,1.02,.055),'Mulch',.006)
    if level<2:
        for i in range(9):box('PlanterLimestoneCourse',(-8.06+(i+.5)*.48,-4.41,.28),(.46,.04,.34),'StoneLight' if i%3 else 'Stone',.009)
    def shrub(cx,cy,base,r):
        sphere('OrganicShrub',(cx,cy,base+r*.42),(r*.84,r*.70,r*.67),'Leaf',10,6)
        if level==0:
            for i in range(70):
                a=i*2.39996;phi=math.asin((i+.5)/70*1.6-.6)
                outline=[(-.18,0,0),(-.08,-.085,0),(.10,-.075,0),(.20,0,0),(.10,.075,0),(-.08,.085,0),(0,0,.038),(0,0,-.018)]
                faces=[(6,j,(j+1)%6) for j in range(6)]+[(7,(j+1)%6,j) for j in range(6)]
                leaf=raw('LeafBlade',outline,faces,'LeafLight' if i%3 else 'Leaf')
                leaf.location=(cx+math.cos(a)*math.cos(phi)*r*.90,cy+math.sin(a)*math.cos(phi)*r*.77,base+r*.42+math.sin(phi)*r*.73)
                leaf.rotation_euler=Vector((math.cos(a)*math.cos(phi),math.sin(a)*math.cos(phi),math.sin(phi))).to_track_quat('Z','Y').to_euler()
        elif level<3:
            for i in range(3):sphere('ShrubCluster',(cx+math.cos(i*2.4)*r*.20,cy+math.sin(i*2.4)*r*.14,base+r*.55),(r*.61,r*.53,r*.56),'LeafLight',8,5)
    for x,r in ((-7.72,.75),(-6.1,.50),(-4.35,.68)):shrub(x,-3.79,.58,r)
    for x in (-.18,3.20):
        box('EntryPlanter',(x,-3.90,.93),(.50,.52,.70),'WallCream',.022)
        shrub(x,-3.90,1.20,.34)
    shrub(3.76,-4.44,.06,.36);shrub(8.90,-3.98,.06,.48)
    if level<2:
        for x,y,base in ((-6.90,-3.82,.58),(-5.10,-3.78,.58),(3.55,-4.72,.06),(8.45,-4.10,.06)):
            for i in range(7):
                a=i*2.4;beam('OrnamentalGrass',(x,y,base),(x+math.cos(a)*.24,y+math.sin(a)*.18,base+.37+(i%3)*.07),.030,.021,'LeafLight')
            if level==0:
                for i in range(3):
                    cx=x+.12*math.cos(i*2.4);cy=y+.12*math.sin(i*2.4);z=base+.30+i*.04
                    beam('FlowerStem',(cx,cy,base),(cx,cy,z),.017,.017,'Leaf')
                    for j in range(5):sphere('WhiteFlower',(cx+math.cos(j*math.tau/5)*.055,cy+math.sin(j*math.tau/5)*.055,z),(.05,.03,.022),'TrimIvory',6,3)
    graph=bpy.context.evaluated_depsgraph_get()
    evaluated=[(o,bpy.data.meshes.new_from_object(o.evaluated_get(graph),preserve_all_data_layers=True,depsgraph=graph)) for o in objects if o.modifiers]
    for o,mesh in evaluated:
        o.modifiers.clear();o.data=mesh
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();joined=bpy.context.object
    joined.name='MH2_Concept_L'+str(level);joined.data.name=joined.name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    # One padded shared color/detail atlas replaces all architectural/foliage materials.
    keys=list(specs);uv=joined.data.uv_layers.active
    for poly in joined.data.polygons:
        key=joined.data.materials[poly.material_index].name.removeprefix('MH2C_');idx=keys.index(key);col=idx%5;row=idx//5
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
    levels.append(joined);print('MEDIUM_HOUSE02_LOD',json.dumps(stats[-1]),flush=True)

# 1024px shared atlas: color cells with guard bands, siding and window details in their own cells.
keys=list(specs);pixels=np.ones((1024,1280,3),np.float32)
for i,key in enumerate(keys):
    row,col=divmod(i,5);rgb=np.array(specs[key][0]);tile=np.ones((256,256,3),np.float32)*rgb
    if key=='Window':tile=window.copy()
    if key=='WallSheet':
        yv=np.arange(256)[:,None]/256;shade=1-.13*np.exp(-(((yv*8)%1)/.035)**2);tile*=shade[:,:,None]
    pixels[row*256:(row+1)*256,col*256:(col+1)*256]=tile
atlas=image('MH2C_Atlas',pixels)
emission=np.zeros((512,512,3),np.float32);emission[384:,410:]=1
image('MH2C_Emission',emission)
atlas_material=bpy.data.materials.new('MH2C_Atlas');atlas_material.use_nodes=True
nodes=atlas_material.node_tree.nodes;tex=nodes.new('ShaderNodeTexImage');tex.image=atlas
principled=next(n for n in nodes if n.type=='BSDF_PRINCIPLED');principled.inputs['Roughness'].default_value=.62
atlas_material.node_tree.links.new(tex.outputs['Color'],principled.inputs['Base Color'])
for lod in range(4):build(lod)
assert all(stats[i]['triangles']>stats[i+1]['triangles'] for i in range(3))
bpy.ops.object.select_all(action='SELECT')
fbx=OUT/'MediumHouse02Concept_Concept.fbx'
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,axis_forward='-Z',axis_up='Y',use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
for i,o in enumerate(levels):o.hide_set(i>0);o.hide_render=i>0
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MediumHouse02Concept_Concept.blend'))
assert hashlib.sha256(SOURCE.read_bytes()).hexdigest()==source_hash
(OUT/'MediumHouse02Concept_Concept.json').write_text(json.dumps({'blenderVersion':bpy.app.version_string,'originalSourceHash':source_hash,'sourcePreserved':True,'lods':stats,'materialsPerLod':1,'atlasSize':[1280,1024]},indent=2))
print('MEDIUM_HOUSE02_EXPORTED',fbx,flush=True)

