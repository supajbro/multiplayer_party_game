"""Offline railgun authoring: seven art passes, then validation/finalization pass eight."""
import bpy, bmesh, math, random, sys, json
import numpy as np
from pathlib import Path
from mathutils import Vector, Matrix
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/_Project/Models/Weapons/Railgun'
REV=ROOT/'Artifacts/Railgun'
PASS=int(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else 1
for p in (OUT,OUT/'Textures',OUT/'Materials',REV/f'Pass{PASS:02d}'):p.mkdir(parents=True,exist_ok=True)
random.seed(44)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
sc=bpy.context.scene;sc.unit_settings.system='METRIC';sc.render.engine='CYCLES';sc.cycles.samples=24;sc.cycles.use_denoising=True
sc.render.resolution_x=960;sc.render.resolution_y=760;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.view_settings.view_transform='AgX'
if PASS>=3:
    sc.view_settings.view_transform='Standard';sc.view_settings.exposure=-.7
sc.world=bpy.data.worlds.new('Soft lavender studio');sc.world.use_nodes=True
sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.38,.42,.55,1)
sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.45

# A reusable atlas with painted fissures, glaze pits and packed URP metal/smoothness.
S=2048;T=512;rng=np.random.default_rng(814)
base=np.ones((S//2,S,4),np.float32);packed=np.ones_like(base);height=np.ones_like(base)*.5;height[:,:,3]=1
colors=[(.64,.009,.02),(.84,.79,.71),(.025,.115,.40),(.90,.55,.065),(.036,.043,.065),(.95,.90,.80),(.17,.26,.025),(.29,.33,.42)]
if PASS>=5:colors[6]=(.28,.42,.025)
if PASS>=7:colors[5]=(.66,.63,.58)
smooth=[.83,.58,.55,.68,.28,.70,.15,.61]
for k,col in enumerate(colors):
    yy,xx=np.mgrid[0:T,0:T];u=xx/T;v=yy/T
    noise=rng.random((T,T));pat=(np.sin(xx*.079)*np.sin(yy*.111)+1)*.5
    tile=np.asarray(col)[None,None,:]*(.94+.10*noise[:,:,None])
    h=np.ones((T,T))*.5;sm=np.full((T,T),smooth[k]);metal=np.full((T,T),.78 if k in (3,7) else .0)
    if k in (0,1) and PASS>=3:
        count=22 if k==0 else 15
        seeds=rng.random((count,2))*1.35-.175
        uu=u+.018*np.sin(v*31)+.007*np.sin(v*91)
        vv=v+.015*np.sin(u*34)+.006*np.cos(u*101)
        ds=np.sort(np.stack([(uu-a)**2+(vv-b)**2 for a,b in seeds]),axis=0)
        gap=(ds[1]-ds[0])/(2*np.sqrt(ds[0]+.001))
        edge=gap<.008;crack=gap<.0032
        tile[edge]=np.asarray((.84,.28,.19) if k==0 else (.49,.39,.27))
        tile[crack]=(.055,.014,.014) if k==0 else (.20,.14,.095)
        h[edge]=.40;h[crack]=.12;sm[crack]=.12
        pits=(noise>.997);tile[pits]*=.62;h[pits]=.34
    if k==2 and PASS>=4:
        scar=(np.abs(np.sin(u*55+np.sin(v*24)))<.025)&(noise>.7)
        tile[scar]=(.44,.38,.22);sm[scar]=.29
    y,x=divmod(k,4);base[y*T:(y+1)*T,x*T:(x+1)*T,:3]=tile
    packed[y*T:(y+1)*T,x*T:(x+1)*T,:3]=metal[:,:,None];packed[y*T:(y+1)*T,x*T:(x+1)*T,3]=sm
    height[y*T:(y+1)*T,x*T:(x+1)*T,:3]=h[:,:,None]
def img(name,arr,noncolor=False):
    im=bpy.data.images.new(name,width=arr.shape[1],height=arr.shape[0],alpha=True)
    if noncolor:im.colorspace_settings.name='Non-Color'
    im.alpha_mode='CHANNEL_PACKED';im.pixels.foreach_set(arr.ravel());im.filepath_raw=str(OUT/'Textures'/f'{name}.png');im.file_format='PNG';im.save();return im
alb=img('GR_Atlas_BaseColor',base);met=img('GR_Atlas_MetallicSmoothness',packed,True);hei=img('GR_Atlas_Height',height,True)
# Tangent normal from texture height; Unity texture importer marks this a normal map.
h=height[:,:,0];dy,dx=np.gradient(h);n=np.stack((-dx*3,-dy*3,np.ones_like(h)),2);n/=np.linalg.norm(n,axis=2)[:,:,None]
norm=np.ones_like(base);norm[:,:,:3]=n*.5+.5
nor=img('GR_Atlas_Normal',norm,True)
materials=[]
for i,name in enumerate(['RedGlaze','CrackedIvory','CobaltEnamel','Brass','Graphite','BeardPorcelain','Moss','MuzzleSteel']):
    m=bpy.data.materials.new('GR_'+name);m.use_nodes=True;nodes=m.node_tree.nodes;links=m.node_tree.links
    bs=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    tx=nodes.new('ShaderNodeTexImage');tx.image=alb;links.new(tx.outputs['Color'],bs.inputs['Base Color'])
    tx=nodes.new('ShaderNodeTexImage');tx.image=met;sep=nodes.new('ShaderNodeSeparateColor');links.new(tx.outputs['Color'],sep.inputs[0]);links.new(sep.outputs[0],bs.inputs['Metallic'])
    inv=nodes.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1;links.new(tx.outputs['Alpha'],inv.inputs[1]);links.new(inv.outputs[0],bs.inputs['Roughness'])
    tx=nodes.new('ShaderNodeTexImage');tx.image=nor;nm=nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.55;links.new(tx.outputs['Color'],nm.inputs['Color']);links.new(nm.outputs[0],bs.inputs['Normal'])
    bs.inputs['Coat Weight'].default_value=.36 if i in (0,1,2,5) else .05
    bs.inputs['Coat Roughness'].default_value=.13
    materials.append(m)
def glow(name,c,strength):
    m=bpy.data.materials.new(name);m.use_nodes=True;b=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');b.inputs['Base Color'].default_value=(*c,1);b.inputs['Emission Color'].default_value=(*c,1);b.inputs['Emission Strength'].default_value=strength;b.inputs['Roughness'].default_value=.25
    if PASS>=3:
        em=m.node_tree.nodes.new('ShaderNodeEmission');em.inputs[0].default_value=(1,.16,.001,1) if 'Core' in name else (1,.55,.002,1);em.inputs[1].default_value=1.6 if 'Core' in name else 4
        if PASS>=5 and 'Core' in name:
            lw=m.node_tree.nodes.new('ShaderNodeLayerWeight');ramp=m.node_tree.nodes.new('ShaderNodeValToRGB')
            ramp.color_ramp.elements[0].position=.05;ramp.color_ramp.elements[0].color=(1,.32,.001,1)
            ramp.color_ramp.elements[1].position=.9;ramp.color_ramp.elements[1].color=(.52,.035,0,1)
            m.node_tree.links.new(lw.outputs['Facing'],ramp.inputs[0]);m.node_tree.links.new(ramp.outputs[0],em.inputs[0])
        out=next(n for n in m.node_tree.nodes if n.type=='OUTPUT_MATERIAL');m.node_tree.links.new(em.outputs[0],out.inputs[0])
    return m
coremat=glow('GR_EnergyCore',(1,.105,.001),2.8)
ringmat=glow('GR_EnergyRings',(1,.40,.008),7 if PASS<5 else 4)
nosemat=bpy.data.materials.new('GR_NoseCeramic');nosemat.use_nodes=True
nb=next(n for n in nosemat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');nb.inputs['Base Color'].default_value=(.70,.36,.16,1);nb.inputs['Roughness'].default_value=.29;nb.inputs['Coat Weight'].default_value=.15
if PASS>=6:materials.append(nosemat)
parts=[];energy=[]
def finish(ob,name,mat,bevel=0,smooth=False,uv=True):
    ob.name=name;ob.data.materials.append(materials[mat] if isinstance(mat,int) else mat)
    bpy.context.view_layer.objects.active=ob;ob.select_set(True)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        mod=ob.modifiers.new('Ceramic edge radii','BEVEL');mod.width=bevel;mod.segments=2 if PASS>=7 else 3;mod.affect='EDGES'
        bpy.ops.object.modifier_apply(modifier=mod.name)
    if smooth:
        for p in ob.data.polygons:p.use_smooth=True
    elif bevel:
        mod=ob.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL');mod.keep_sharp=True;mod.weight=40;bpy.ops.object.modifier_apply(modifier=mod.name)
    if uv:
        bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.0,island_margin=.025);bpy.ops.object.mode_set(mode='OBJECT')
    if isinstance(mat,int):
        if mat==1 and PASS>=4:
            # Planar face projection keeps ceramic fissures isotropic on long panels.
            coords=[v.co for v in ob.data.vertices];center=sum(coords,Vector())/len(coords)
            for p in ob.data.polygons:
                axis=max(range(3),key=lambda a:abs(p.normal[a]));axes=[a for a in range(3) if a!=axis]
                for li in p.loop_indices:
                    v=ob.data.vertices[ob.data.loops[li].vertex_index].co-center
                    ob.data.uv_layers.active.data[li].uv=(.5+v[axes[0]]*.64,.5+v[axes[1]]*.64)
        for l in ob.data.uv_layers.active.data:
            l.uv.x=(mat%4+.025+l.uv.x*.95)/4;l.uv.y=(mat//4+.025+l.uv.y*.95)/2
    ob.select_set(False);parts.append(ob)
    if not isinstance(mat,int):energy.append(ob)
    return ob
def mesh(name,verts,faces,mat,bevel=0,smooth=False,uvs=None):
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();ob=bpy.data.objects.new(name,me);sc.collection.objects.link(ob)
    if uvs:
        me.uv_layers.new()
        for p in me.polygons:
            for li in p.loop_indices:me.uv_layers.active.data[li].uv=uvs[me.loops[li].vertex_index]
    return finish(ob,name,mat,bevel,smooth,uvs is None)
def box(name,loc,scale,mat,bev=.06,rot=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);ob=bpy.context.object;ob.dimensions=scale;ob.rotation_euler.y=rot;return finish(ob,name,mat,bev)
def plate(name,poly,y,depth,mat,bev=.04):
    verts=[(x,y-d/2,z) for d in [depth,-depth] for x,z in poly];n=len(poly)
    faces=[tuple(range(n-1,-1,-1)),tuple(range(n,n*2))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return mesh(name,verts,faces,mat,bev)
def ell(name,loc,scale,mat,segments=24,rings=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments,ring_count=rings,location=loc);ob=bpy.context.object;ob.scale=scale;return finish(ob,name,mat,0,True)
def cyl(name,loc,r,length,mat,vertices=32):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=r,depth=length,location=loc,rotation=(0,math.pi/2,0));return finish(bpy.context.object,name,mat,.015,True)
def tube(name,coords,radii,mat,sides=8):
    if PASS>=7 and name.startswith('Beard'):
        # Catmull-Rom centres turn the low-sided tubes into readable ceramic scrolls.
        points=[Vector(p) for p in coords];new=[];rr=[]
        for i in range(len(points)-1):
            a=points[max(i-1,0)];b=points[i];c=points[i+1];d=points[min(i+2,len(points)-1)]
            for j in range(3):
                t=j/3;new.append(.5*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t));rr.append(radii[i]*(1-t)+radii[i+1]*t)
        new.append(points[-1]);rr.append(radii[-1]);coords=new;radii=rr
    verts=[];faces=[]
    for i,c in enumerate(coords):
        if (Vector(coords[0])-Vector(coords[-1])).length<1e-5:
            n=len(coords)-1;tangent=Vector(coords[(i+1)%n])-Vector(coords[(i-1)%n])
        else:tangent=Vector(coords[min(i+1,len(coords)-1)])-Vector(coords[max(i-1,0)])
        tangent.normalize();a=tangent.cross(Vector((0,1,0)))
        if a.length<.01:a=tangent.cross(Vector((0,0,1)))
        a.normalize();b=tangent.cross(a).normalized()
        for j in range(sides):verts.append(Vector(c)+radii[i]*(a*math.cos(j*math.tau/sides)+b*math.sin(j*math.tau/sides)))
    for i in range(len(coords)-1):
        for j in range(sides):a=i*sides+j;b=i*sides+(j+1)%sides;faces.append((a,b,b+sides,a+sides))
    if (Vector(coords[0])-Vector(coords[-1])).length>1e-5:
        faces.extend([tuple(range(sides-1,-1,-1)),tuple((len(coords)-1)*sides+j for j in range(sides))])
    return mesh(name,verts,faces,mat,0,True)
def ring(name,x,z,outer,inner,depth,mat,n=8):
    verts=[]
    for xx,rr in [(x-depth/2,outer),(x+depth/2,outer),(x-depth/2,inner),(x+depth/2,inner)]:
        verts.extend([(xx,math.sin((j+.5)*math.tau/n)*rr,z+math.cos((j+.5)*math.tau/n)*rr) for j in range(n)])
    faces=[]
    for j in range(n):
        k=(j+1)%n;faces.extend([(j,k,n+k,n+j),(2*n+j,3*n+j,3*n+k,2*n+k),(j,2*n+j,2*n+k,k),(n+j,n+k,3*n+k,3*n+j)])
    return mesh(name,verts,faces,mat,.025 if n==8 else .006,True if n>8 else False)

# Compact dark receiver, stepped ceramic panels, faceted stock and a swept pistol grip.
box('Receiver',(-.48,0,.13),(2.55,.64,.76),4,.11) if PASS==1 else box('Receiver',(-1.0,0,.13),(1.50,.64,.76),4,.11)
box('Rear blue stock',(-1.40,0,.20),(.47,.83,.82),2,.11,rot=-.10)
plate('Gold butt heel',[(-1.91,-.36),(-1.64,-.42),(-1.49,.50),(-1.68,.62),(-1.91,.37)],0,.75,3,.06)
box('Butt rubber insert',(-1.89,0,.10),(.10,.64,.63),4,.03)
grip=plate('Pistol grip',[(-1.04,.02),(-.61,-.05),(-.84,-.91),(-1.28,-.80)],0,.45,2,.08)
plate('Grip rubber',[(-.90,-.21),(-.69,-.26),(-.85,-.80),(-1.08,-.73)],0,.48,4,.035)
plate('Grip ivory shoe',[(-1.26,-.69),(-.84,-.82),(-.89,-.95),(-1.36,-.83)],0,.50,1,.035)
plate('Grip brass shoe edge',[(-1.36,-.81),(-.89,-.94),(-.92,-1.01),(-1.40,-.87)],0,.51,3,.025)
for sign in [-1,1]:
    y=sign*.38
    plate('Rear ceramic scale', [(-1.46,.10),(-1.44,.51),(-1.08,.57),(-.94,.42),(-1.06,.12)],y,.15,1,.035)
    plate('Upper ceramic bridge',[(-1.06,.48),(-.88,.77),(-.18,.77),(-.05,.53),(-.42,.39)],y,.18,1,.045)
    plate('Upper forward ceramic',[(-.12,.54),(-.22,.77),(.55,.79),(.72,.59),(.43,.43)],y,.18,1,.04)
    box('Blue waist',(-.46,y,.12),(.49,.18,.65),2,.04)
    box('Blue lower rail',(.63,y,-.26),(1.75,.15,.22),2,.045)
    plate('Ceramic lower muzzle jaw',[(.47,-.26),(1.48,-.21),(1.68,-.39),(1.41,-.71),(.98,-.81),(.49,-.63),(.31,-.43)],sign*.32,.30,1,.06)
box('Upper brass rail',(.72,0,.44),(1.77,.76,.095),3,.025)
box('Lower brass rail',(.76,0,-.15),(1.71,.76,.08),3,.02)
# Octagonal muzzle with real through aperture and a recessed orange face.
cyl('EnergyCore',(.78,0,.15),.185,1.82,coremat)
for i in range(5):ring('EnergyRing_%02d'%i,.06+i*.34,.15,.233,.192,.047,ringmat,32)
ring('Muzzle octagonal steel',1.64,.15,.47,.303,.27,7)
ring('Muzzle graphite liner',1.80,.15,.355,.261,.075,4)
ring('Muzzle brass lip',1.85,.15,.290,.245,.025,3)
cyl('Recessed energy aperture',(1.81,0,.15),.242,.026,coremat)
ring('Muzzle energy halo',1.835,.15,.222,.171,.015,ringmat,32)
# Side buckle is a hollow forged rectangular frame, never a solid square.
for sign in [-1,1]:
    y=sign*.515
    box('Buckle inset',(-.12,y,-.24),(.49,.12,.43),4,.035)
    for x in [-.40,.16]:box('Buckle upright',(x,y+sign*.045,-.24),(.115 if PASS<5 else .15,.13,.56),3,.025 if PASS<5 else .035)
    for z in [-.49,.01]:box('Buckle crossbar',(-.12,y+sign*.045,z),(.54,.13,.105 if PASS<5 else .14),3,.025 if PASS<5 else .035)
# Gold carry handle and trigger guard, both visibly open.
tube('Gold carry handle',[(-1.15,0,.68),(-.99,0,1.00),(-.58,0,1.06),(-.40,0,.80)],[.10]*4,3,8)
tube('Trigger guard',[(-.65,0,-.19),(-.26,0,-.24),(-.25,0,-.62),(-.65,0,-.66),(-.82,0,-.49)],[.066]*5,4,8)
tube('Gold trigger',[(-.56,0,-.23),(-.57,0,-.43),(-.48,0,-.48)],[.055,.048,.022],3,8)
# The hat is a swept, hooked ceramic cone. Quads and a continuous cylindrical UV seam.
hat_sections=[(.57,.94,.79,.43),(.67,.93,.81,.44),(.84,.87,.68,.39),(1.04,.75,.52,.32),(1.24,.56,.36,.23),(1.42,.34,.22,.145),(1.52,.15,.13,.09),(1.54,.035,.045,.04)]
if PASS>=2:
    hat_sections=[(.57,.94,.79,.43),(.67,.93,.81,.44),(.84,.84,.68,.40),(1.04,.67,.50,.32),(1.24,.42,.34,.23),(1.42,.16,.25,.18),(1.51,-.03,.17,.13),(1.50,-.15,.065,.065)]
if PASS>=3:
    hat_sections=[(.57,.94,.79,.43),(.67,.93,.81,.44),(.84,.84,.68,.40),(1.04,.67,.50,.32),(1.22,.40,.36,.25),(1.35,.15,.29,.21),(1.43,-.04,.23,.17),(1.46,-.18,.13,.11),(1.44,-.27,.035,.04)]
if PASS>=4:hat_sections=[(.57+(z-.57)*.84,cx,rx,ry) for z,cx,rx,ry in hat_sections]
if PASS>=6:hat_sections=[(.57+(z-.57)/.84*.99,1.68+(cx-1.68)*.76,rx*.76,ry*1.07) for z,cx,rx,ry in hat_sections]
verts=[];uv=[];N=48
for i,(z,cx,rx,ry) in enumerate(hat_sections):
    for j in range(N+1):
        t=j*math.tau/N;verts.append((cx+rx*math.cos(t),ry*math.sin(t),z+.027*math.cos(t)));uv.append((j/N,i/(len(hat_sections)-1)))
faces=[]
for i in range(len(hat_sections)-1):
    for j in range(N):a=i*(N+1)+j;faces.append((a,a+1,a+N+2,a+N+1))
faces+=[tuple(range(N-1,-1,-1)),tuple((len(hat_sections)-1)*(N+1)+j for j in range(N))]
hat=mesh('Gnome hat glazed shroud',verts,faces,0,0,True,uv)
# Soft rolled rim, following the oval base of the hat.
coords=[(.94+.79*math.cos(j*math.tau/48),.43*math.sin(j*math.tau/48),.595+.027*math.cos(j*math.tau/48)) for j in range(49)]
if PASS>=6:coords=[(1.68+(x-1.68)*.76,y*1.07,z) for x,y,z in coords]
tube('Hat rolled ceramic brim',coords,[.052]*49,0,8)
# Sculpted gnome relief on both sides: curled flowing white locks and a warm ceramic nose.
for sign in [-1,1]:
    y=sign*.53
    ell('Beard porcelain foundation',(-.79,y,.22),(.30,.09,.29),5)
    for i in range(5):
        x=-1.02+i*.105
        coords=[(x,y,.39),(x-.045,y+sign*.042,.28),(x-.035,y+sign*.065,.10),(x+.02,y+sign*.07,-.005),(x+.11,y+sign*.06,-.025),(x+.16,y+sign*.04,.035)]
        if PASS>=2:coords=[(x,y,.41),(x-.055,y+sign*.045,.28),(x-.04,y+sign*.075,.10),(x+.025,y+sign*.08,-.035),(x+.13,y+sign*.065,-.06),(x+.18,y+sign*.04,.025)]
        tube('Beard flowing curl',coords,[.065,.075,.075,.064,.043,.012],5,8)
    ell('Gnome ceramic nose',(-.78,y+sign*.12,.45),(.139,.115,.139),nosemat if PASS>=6 else 3)
    if PASS>=6:
        for side in [-1,1]:
            pts=[(-.78+side*x,y+sign*.105,z) for x,z in [(.17,.36),(.29,.25),(.32,.10),(.26,-.005),(.16,-.025),(.115,.04),(.15,.10),(.205,.09)]]
            tube('Beard scroll volute',pts,[.065,.075,.074,.069,.057,.046,.034,.008],5,10)
if PASS>=4:
    # Sparse moss islands: grounded pads with low-poly leafy tips, no floating particles.
    for sign in [-1,1]:
        for center in [(-.27,sign*.39,.80),(.64,sign*.49,-.59),(1.01,sign*.48,-.73)]:
            for j in range(15):
                x,y,z=center;x+=random.uniform(-.16,.16);z+=random.uniform(-.055,.065);y+=sign*random.uniform(-.015,.025)
                ell('Moss tuft',(x,y,z),(random.uniform(.035,.075),.025,random.uniform(.025,.053)),6,8,4)
                if PASS>=5:
                    for k in range(2):
                        ell('Moss fine rosette',(x+random.uniform(-.045,.045),y+sign*.02,z+random.uniform(-.025,.04)),(.022,.014,.021),6,6,4)
                if j%3==0:
                    tube('Moss leaf',[(x,y,z),(x+.012,y+sign*.02,z+.065),(x+.04,y+sign*.025,z+.085)],[.017,.020,.001],6,5)
    # Recessed grip ribs and brass fasteners make rear and underside authored too.
    for sign in [-1,1]:
        for j in range(4):box('Grip rib',(-.87-j*.04,sign*.247,-.34-j*.10),(.22,.017,.025),7,.008,rot=-.20)
        for x,z in [(-1.38,.32),(-.34,.30),(.39,-.27)]:ell('Brass rivet',(x,sign*.483,z),(.035,.018,.035),3,12,6)
if PASS>=5:
    # Front jaw was too broad: lift lower points and taper its forward corners.
    for ob in parts:
        if ob.name.startswith('Ceramic lower muzzle jaw'):
            for v in ob.data.vertices:
                if v.co.z<-.57:v.co.z+=.07
    # A small ceramic collar closes the visible gap beneath the shroud.
    for sign in [-1,1]:plate('Hat ivory collar',[(.58,.47),(1.51,.46),(1.55,.59),(.60,.65)],sign*.30,.20,1,.035)
if PASS>=7:
    for ob in parts:
        if ob.data.materials[0]==materials[6]:
            bpy.context.view_layer.objects.active=ob;mod=ob.modifiers.new('Moss silhouette reduction','DECIMATE');mod.ratio=.42;bpy.ops.object.modifier_apply(modifier=mod.name)

# Final axes: Blender -Y forward -> Unity +Z, origin matches existing GripSocket.
root=bpy.data.objects.new('GnomeRailgun',None);sc.collection.objects.link(root)
xf=Matrix(((0,1,0,0),(-1,0,0,0),(0,0,1,0),(0,0,0,1)))
scale=.18;offset=Vector((.99,0,.53))
for ob in parts:
    ob.matrix_world=xf@Matrix.Translation(offset)@ob.matrix_world
    ob.location*=scale;ob.scale*=scale
    bpy.context.view_layer.objects.active=ob;ob.select_set(True);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);ob.select_set(False)
    ob.parent=root
def socket(name,xyz):
    ob=bpy.data.objects.new(name,None);sc.collection.objects.link(ob);ob.parent=root;ob.location=(xf.to_3x3()@(Vector(xyz)+offset))*scale;ob.empty_display_size=.04;return ob
socket('GripSocket',( -.99,0,-.53));socket('RightHandSocket',(-.99,0,-.53));socket('LeftHandSocket',(.65,0,-.55));socket('MuzzleSocket',(1.88,0,.15))
root['Unity forward']='+Z';root['units']='metres';root['scope']='Model and materials only; no gameplay';root['art_pass']=PASS

# Render-only studio stays out of FBX.
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.09));floor=bpy.context.object;floor.name='STUDIO_floor'
fm=bpy.data.materials.new('STUDIO lavender');fm.diffuse_color=(.25,.285,.39,1);floor.data.materials.append(fm)
def light(name,loc,power,size):
    bpy.ops.object.light_add(type='AREA',location=loc);ob=bpy.context.object;ob.name=name;ob.data.energy=power;ob.data.shape='DISK';ob.data.size=size;ob.rotation_euler=(Vector((0,-.16,.13))-ob.location).to_track_quat('-Z','Y').to_euler()
light('STUDIO key',(.0,-.6,1.8),110 if PASS<3 else 55,1.1 if PASS<3 else .65);light('STUDIO fill',(-1.1,.0,.8),65 if PASS<3 else 28,1.1);light('STUDIO rim',(.8,.6,1.3),135 if PASS<3 else 60,.8)
bpy.ops.object.camera_add();cam=bpy.context.object;cam.name='STUDIO_camera';sc.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=.87
target=Vector((0,-.17,.145))
views={'Side':(-1.5,0,.12),'ThreeQuarter':(-1.35,-1.6,.75),'Front':(.0,-2,.26),'Rear':(-.65,2,.40)}
# Moderate bloom is a presentation treatment; all emissive meshes remain separate.
if hasattr(sc,'node_tree'):
    sc.use_nodes=True;nd=sc.node_tree.nodes;nd.clear();rl=nd.new('CompositorNodeRLayers');gl=nd.new('CompositorNodeGlare');gl.glare_type='FOG_GLOW';gl.quality='HIGH';gl.threshold=1.5;gl.mix=-.88;co=nd.new('CompositorNodeComposite');sc.node_tree.links.new(rl.outputs['Image'],gl.inputs[0]);sc.node_tree.links.new(gl.outputs[0],co.inputs[0])
for name,direction in views.items():
    cam.location=target+Vector(direction);cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();sc.render.filepath=str(REV/f'Pass{PASS:02d}'/f'{name}.png');bpy.ops.render.render(write_still=True)
cam.location=target+Vector(views['ThreeQuarter']);cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
if PASS>=5:
    # Consolidate static meshes by material for a small renderer/submesh count.
    for i,m in enumerate(materials):
        objs=[o for o in root.children if o.type=='MESH' and o.data.materials[0]==m]
        if not objs:continue
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs:o.select_set(True)
        bpy.context.view_layer.objects.active=objs[0];bpy.ops.object.join();objs[0].name=m.name
    for m,name in [(coremat,'EnergyCore'),(ringmat,'EnergyRings')]:
        objs=[o for o in root.children if o.type=='MESH' and o.data.materials[0]==m]
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs:o.select_set(True)
        bpy.context.view_layer.objects.active=objs[0];bpy.ops.object.join();objs[0].name=name
    meshes=[o for o in root.children if o.type=='MESH']
    for ob in meshes:
        bm=bmesh.new();bm.from_mesh(ob.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000001);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(ob.data);bm.free()
        bpy.context.view_layer.objects.active=ob;mod=ob.modifiers.new('Export triangulation','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name)
    report={'pass':PASS,'triangles':sum(len(o.data.polygons) for o in meshes),'vertices':sum(len(o.data.vertices) for o in meshes),'mesh_objects':len(meshes),'materials':[m.name for m in materials]+[coremat.name,ringmat.name], 'sockets_blender_m':{o.name:list(o.location) for o in root.children if o.type=='EMPTY'},'uv_missing':[o.name for o in meshes if not o.data.uv_layers]}
    allv=[o.matrix_world@v.co for o in meshes for v in o.data.vertices];report['bounds_m']={a:[min(v[i] for v in allv),max(v[i] for v in allv)] for i,a in enumerate('xyz')}
    (REV/'GeometryReport.json').write_text(json.dumps(report,indent=2))
    bpy.ops.object.select_all(action='DESELECT');root.select_set(True)
    for o in root.children:o.select_set(True)
    bpy.context.view_layer.objects.active=root
    bpy.ops.export_scene.fbx(filepath=str(OUT/'GnomeRailgun.fbx'),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_mesh_modifiers=True,add_leaf_bones=False,bake_anim=False,path_mode='RELATIVE')
    (OUT/'Sources~').mkdir(exist_ok=True)
    for im in [alb,met,hei,nor]:im.filepath='//../Textures/'+Path(im.filepath).name
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Sources~/GnomeRailgun.blend'))
else:bpy.ops.wm.save_as_mainfile(filepath=str(REV/f'Pass{PASS:02d}'/'Review.blend'))
print('RAILGUN_PASS_COMPLETE',PASS,flush=True)
