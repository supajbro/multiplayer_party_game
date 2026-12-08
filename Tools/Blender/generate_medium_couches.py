"""Explicit offline authoring: Blender --background --python this_file.

Three concept-led Couch Guys sofas. Metres, X width, -Y front, Z up.
Editable, named parts in individual .blend sources outside Unity's import tree;
material-batched FBX LODs and ordinary PBR texture maps beside Easy, in Medium.
Does not touch prefabs, gameplay, existing models, or the interactive Blender scene.
"""
from pathlib import Path
import bpy, bmesh, math, json, sys
import numpy as np
from mathutils import Vector, Matrix

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/_Project/Models/Couch/Medium'
SOURCE = ROOT / 'ArtSource/Couches/Medium'
REVIEW = ROOT / 'Tools/Blender/Exports/MediumCouches'
for p in (OUT / 'Textures', SOURCE, REVIEW): p.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1
scene.render.engine = 'CYCLES'
scene.cycles.samples = 40
scene.cycles.use_denoising = True
scene.render.resolution_x = 1400
scene.render.resolution_y = 1050
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.view_settings.view_transform = 'AgX'
scene.world = bpy.data.worlds.new('Warm studio')
scene.world.use_nodes = True
bg = next(n for n in scene.world.node_tree.nodes if n.type == 'BACKGROUND')
bg.inputs[0].default_value = (.70, .78, .89, 1)
bg.inputs[1].default_value = .42

# Shared atlas: one material per LOD. Microtexture is baked into images, rather
# than depending on Blender shader nodes in the exported FBX.
SPECS = [
    ('EmeraldLeather', (.075,.245,.115), .43, 0, 'leather'),
    ('LeatherWelt', (.055,.15,.065), .48, 0, 'leather'),
    ('OceanWeave', (.055,.255,.39), .84, 0, 'weave'),
    ('CreamWelt', (.92,.78,.51), .72, 0, 'weave'),
    ('SunsetVelvet', (.73,.19,.095), .67, 0, 'velvet'),
    ('SunsetWelt', (.48,.09,.035), .72, 0, 'velvet'),
    ('Walnut', (.23,.095,.035), .40, 0, 'wood'),
    ('HoneyOak', (.58,.30,.095), .44, 0, 'wood'),
    ('AgedBrass', (.67,.43,.13), .30, .75, 'metal'),
    ('OchrePillow', (.92,.52,.08), .83, 0, 'herringbone'),
    ('CreamKnit', (.91,.82,.64), .9, 0, 'herringbone'),
    ('Terracotta', (.73,.205,.09), .85, 0, 'weave'),
    ('TealPillow', (.055,.34,.31), .82, 0, 'weave'),
    ('Underside', (.055,.07,.075), .95, 0, 'weave'),
    ('DeepSeam', (.04,.075,.045), .72, 0, 'leather'),
    ('IvoryEmbroidery', (.99,.90,.67), .76, 0, 'weave'),
]
TILE = 512
N = TILE*4
base = np.ones((N,N,4),np.float32)
rough = np.ones_like(base)
metal = np.ones_like(base)
height = np.ones_like(base)
y,x = np.mgrid[0:TILE,0:TILE].astype(np.float32)/(TILE-1)
rng = np.random.default_rng(120603)
for index,(name,rgb,r,m,kind) in enumerate(SPECS):
    noise = rng.normal(0,.006,(TILE,TILE))
    if kind == 'leather':
        tone = 1 + .055*np.sin(x*31 + .7*np.sin(y*27))*np.sin(y*39) + noise
        relief = .5+.10*np.sin(x*310 + np.sin(y*110))*np.sin(y*280)
    elif kind == 'wood':
        grain = np.sin(x*105 + 4*np.sin(y*8)+.8*np.sin(y*27))
        tone = 1+.12*grain+.035*np.sin(x*240+3*np.sin(y*11))+noise
        relief = .5+.13*grain
    elif kind == 'herringbone':
        xx = x + np.abs((y*7)%1-.5)*.15
        weave = np.sin(xx*460)*np.sin(y*460)
        tone = 1 + .055*weave + .025*np.sin(xx*100)+noise
        relief = .5+.2*weave
    elif kind == 'velvet':
        tone = 1+.025*np.sin(x*390)+.025*np.sin(y*21)*np.sin(x*29)+noise
        relief = .5+.12*np.sin(x*380)*np.sin(y*410)
    elif kind == 'metal':
        tone = 1+.02*np.sin(y*420)+noise
        relief = np.full_like(x,.5)
    else:
        weave = np.sin(x*410)*np.sin(y*410)
        tone = 1+.055*weave+.012*np.sin(x*37)+noise
        relief = .5+.24*weave
    row,col = divmod(index,4)
    sl = np.s_[row*TILE:(row+1)*TILE,col*TILE:(col+1)*TILE]
    base[sl][:,:,:3] = np.clip(np.array(rgb)[None,None,:]*tone[:,:,None],0,1)
    rough[sl][:,:,:3] = np.clip(r+(tone[:,:,None]-1)*.14,0,1)
    metal[sl][:,:,:3] = m
    height[sl][:,:,:3] = relief[:,:,None]

def save_image(name, array, noncolor=False):
    im = bpy.data.images.new(name,width=N,height=N,alpha=True)
    if noncolor: im.colorspace_settings.name = 'Non-Color'
    im.pixels.foreach_set(array.ravel())
    im.filepath_raw = str(OUT/'Textures'/f'{name}.png')
    im.file_format = 'PNG'; im.save()
    return im

images = {
    'BaseColor': save_image('MC_Atlas_BaseColor',base),
    'Roughness': save_image('MC_Atlas_Roughness',rough,True),
    'Metallic': save_image('MC_Atlas_Metallic',metal,True),
    'Height': save_image('MC_Atlas_Height',height,True),
}
atlas = bpy.data.materials.new('MC_SharedUpholsteryAtlas')
atlas.use_nodes = True
bs = next(n for n in atlas.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
for label,input_name in [('BaseColor','Base Color'),('Roughness','Roughness'),('Metallic','Metallic')]:
    node = atlas.node_tree.nodes.new('ShaderNodeTexImage'); node.image = images[label]
    atlas.node_tree.links.new(node.outputs['Color'],bs.inputs[input_name])
node = atlas.node_tree.nodes.new('ShaderNodeTexImage'); node.image = images['Height']
bump = atlas.node_tree.nodes.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = .13
bump.inputs['Distance'].default_value = .003
atlas.node_tree.links.new(node.outputs['Color'],bump.inputs['Height'])
atlas.node_tree.links.new(bump.outputs['Normal'],bs.inputs['Normal'])
bs.inputs['Coat Weight'].default_value = 0
bs.inputs['Sheen Weight'].default_value = .12

parts = []
def finish(o,name,tile):
    o.name = name
    o.data.materials.clear(); o.data.materials.append(atlas)
    for f in o.data.polygons: f.use_smooth = True
    # Cubic face projection preserves resolution across seams and keeps all
    # UVs in a padded atlas cell. Every exported face has valid UVs.
    uv = o.data.uv_layers.active or o.data.uv_layers.new(name='UVMap')
    coords = np.array([v.co[:] for v in o.data.vertices])
    low = coords.min(axis=0); span = np.maximum(coords.max(axis=0)-low,.001)
    col,row = tile%4,tile//4
    for face in o.data.polygons:
        axis = max(range(3),key=lambda a: abs(face.normal[a]))
        a,b = ((1,2),(0,2),(0,1))[axis]
        for li in face.loop_indices:
            co = o.data.vertices[o.data.loops[li].vertex_index].co
            u = (co[a]-low[a])/span[a]; v = (co[b]-low[b])/span[b]
            uv.data[li].uv = ((col+.025+.95*u)/4,(row+.025+.95*v)/4)
    o['surface'] = SPECS[tile][0]
    parts.append(o)
    return o

def mesh(name,verts,faces,tile):
    me = bpy.data.meshes.new(name); me.from_pydata(verts,[],faces); me.update()
    # Consistent outward normals for closed shells and exported back faces.
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces)); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name,me); scene.collection.objects.link(o)
    return finish(o,name,tile)

def box(name,loc,dims,tile,r=.04):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc)
    o = bpy.context.object; o.dimensions=dims
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    be = o.modifiers.new('Crafted round edges','BEVEL'); be.width=min(r,min(dims)*.45); be.segments=4
    bpy.ops.object.modifier_apply(modifier=be.name)
    wn=o.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL'); wn.keep_sharp=True
    bpy.ops.object.modifier_apply(modifier=wn.name)
    return finish(o,name,tile)

def sp(x,e): return math.copysign(abs(x)**e,x)
def cushion(name,loc,dims,tile,e=.42,rot=(0,0,0),nu=40,nv=20):
    verts=[]; faces=[]
    # Superellipsoid upholstery: puffed faces, rounded corners, no flat box top.
    for j in range(nv+1):
        lat = -math.pi/2 + math.pi*j/nv
        for i in range(nu):
            a=2*math.pi*i/nu
            verts.append((dims[0]/2*sp(math.cos(lat),e)*sp(math.cos(a),e),
                          dims[1]/2*sp(math.cos(lat),e)*sp(math.sin(a),e),
                          dims[2]/2*sp(math.sin(lat),e)))
    for j in range(nv):
        for i in range(nu):
            a=j*nu+i; b=j*nu+(i+1)%nu
            faces.append((a,b,b+nu,a+nu))
    o=mesh(name,verts,faces,tile)
    # Weld duplicated pole vertices so surfaces are closed and clean.
    bm=bmesh.new();bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()
    o.location=loc;o.rotation_euler=rot
    o['upholstery_dimensions']=dims;o['upholstery_exponent']=e
    return o

def cord(name,points,tile,r=.006,closed=False):
    cu=bpy.data.curves.new(name,'CURVE');cu.dimensions='3D';cu.bevel_depth=r;cu.bevel_resolution=1
    cu.use_fill_caps=True
    spline=cu.splines.new('POLY');spline.points.add(len(points)-1)
    for v,p in zip(spline.points,points):v.co=(*p,1)
    spline.use_cyclic_u=closed
    o=bpy.data.objects.new(name,cu);scene.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    bpy.ops.object.convert(target='MESH')
    return finish(bpy.context.object,name,tile)

def welt(name,loc,w,d,tile,plane='XY',rot=(0,0,0),e=.42,r=.006):
    pts=[]
    for i in range(96):
        a=2*math.pi*i/96
        u=w/2*sp(math.cos(a),e);v=d/2*sp(math.sin(a),e)
        pts.append((u,v,0) if plane=='XY' else (u,0,v))
    o=cord(name,pts,tile,r,True);o.location=loc;o.rotation_euler=rot
    return o

def ball(name,loc,dims,tile):
    return cushion(name,loc,dims,tile,1,nu=12,nv=6)

def sewn_welt(o,tile,plane='XY',fraction=.25,r=.006):
    """Exact seam on the implicit superellipsoid, including curved front faces."""
    dims=o['upholstery_dimensions'];e=o['upholstery_exponent'];p=2/e
    half=[d/2 for d in dims]
    matrix=Matrix.Translation(o.location) @ o.rotation_euler.to_matrix().to_4x4()
    points=[]
    for i in range(96):
        a=2*math.pi*i/96
        if plane=='XY':
            z=half[2]*fraction
            fac=(1-abs(fraction)**p)**(1/p)
            v=Vector((half[0]*fac*sp(math.cos(a),e),half[1]*fac*sp(math.sin(a),e),z))
        else:
            x=half[0]*.93*sp(math.cos(a),e);z=half[2]*.93*sp(math.sin(a),e)
            y=-half[1]*max(0,1-abs(x/half[0])**p-abs(z/half[2])**p)**(1/p)
            v=Vector((x,y,z))
        normal=Vector([math.copysign(abs(v[k]/half[k])**(p-1),v[k])/half[k] for k in range(3)])
        normal.normalize();points.append(matrix @ (v+normal*.003))
    return cord(o.name+'_SewnWelt',points,tile,r,True)

def leg(name,loc,r1,r2,depth,tile,rot=(0,0,0)):
    bpy.ops.mesh.primitive_cone_add(vertices=20,radius1=r1,radius2=r2,depth=depth,location=loc)
    o=bpy.context.object;o.rotation_euler=rot
    be=o.modifiers.new('Rounded foot edge','BEVEL');be.width=.012;be.segments=3
    bpy.ops.object.modifier_apply(modifier=be.name)
    return finish(o,name,tile)

def pillow(name,loc,dims,tile,angle=0,border=3,embroider=False):
    rot=(math.radians(-12),0,math.radians(angle))
    o=cushion(name,loc,dims,tile,.52,rot)
    # Matching orientation on welt and applique so nothing floats off the fabric.
    transform=Matrix.Translation(Vector(loc)) @ o.rotation_euler.to_matrix().to_4x4()
    sewn_welt(o,border,'XZ',r=.005)
    if embroider:
        # Inlaid stepped geometric embroidery on the front of the pillow.
        for scale in (.73,.84):
            w,h=dims[0]*scale/2,dims[2]*scale/2
            local=[(-w,-h*.62),(-w,h*.62),(-w*.62,h*.62),(-w*.62,h),(w*.62,h),(w*.62,h*.62),(w,h*.62),(w,-h*.62),(w*.62,-h*.62),(w*.62,-h),(-w*.62,-h),(-w*.62,-h*.62)]
            points=[]
            for x,z in local:
                p=2/.52
                y=-dims[1]/2*max(0,1-abs(x/(dims[0]/2))**p-abs(z/(dims[2]/2))**p)**(1/p)-.003
                points.append(transform @ Vector((x,y,z)))
            cord(name+'_SteppedEmbroidery',points,15,.0035,True)

def sweep(name,path,ry,rz,tile):
    verts=[];faces=[];ns=24
    for x,y,z in path:
        for j in range(ns):
            a=j*2*math.pi/ns
            verts.append((x,y+ry*math.cos(a),z+rz*math.sin(a)))
    for i in range(len(path)-1):
        for j in range(ns):
            a=i*ns+j;b=i*ns+(j+1)%ns;faces.append((a,b,b+ns,a+ns))
    faces.append(tuple(range(ns-1,-1,-1)))
    faces.append(tuple((len(path)-1)*ns+j for j in range(ns)))
    return mesh(name,verts,faces,tile)

def chesterfield():
    box('Walnut lower frame',(0,0,.245),(2.53,.98,.16),6,.055)
    box('Leather upholstered apron',(0,-.005,.39),(2.58,1.04,.24),0,.07)
    box('Dust cover',(0,0,.18),(2.32,.84,.025),13,.01)
    for x in (-1.08,1.08):
        for y in (-.33,.33):
            ball('Turned walnut bun foot',(x,y,.105),(.22,.22,.21),6)
            leg('Bun foot collar',(x,y,.20),.075,.075,.06,6)
    # Continuous hand-shaped diamond-tufted back shell, supported by rear panel.
    box('Tailored leather outer back',(0,.40,.82),(2.45,.25,.72),0,.10)
    verts=[];faces=[];nx=128;nz=36
    for j in range(nz+1):
        z=.56+.51*j/nz
        for i in range(nx+1):
            x=-1.13+2.26*i/nx
            u=x/.29+(z-.56)/.24;v=x/.29-(z-.56)/.24
            puff=(abs(math.sin(math.pi*u)*math.sin(math.pi*v)))**.55
            yy=.269-.078*puff + .07*((z-.85)/.58)
            verts.append((x,yy,z))
    for j in range(nz):
        for i in range(nx):
            a=j*(nx+1)+i;faces.append((a,a+1,a+nx+2,a+nx+1))
    o=mesh('Deep sculpted diamond tufting',verts,faces,0)
    sol=o.modifiers.new('Tufted leather shell thickness','SOLIDIFY');sol.thickness=.025
    bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=sol.name)
    for row in range(4):
        z=.60+row*.16
        for k in range(8):
            x=-1.015+k*.29+(row%2)*.145
            if x>1.08:continue
            # Button placement follows intersections of the diamond field.
            z=.56+(row+1)*.12
            x=-1.015+k*.29+(row%2)*.145
            yy=.269+.07*((z-.85)/.58)
            ball('Recessed leather tuft button',(x,yy-.012,z),(.032,.018,.032),1)
    # Rolled crest and rolled arm caps are full volumes rather than cylinders.
    crest=cushion('Continuous rolled back crest',(0,.335,1.145),(2.50,.38,.29),0,.60)
    sewn_welt(crest,1,'XZ',r=.004)
    for sign in (-1,1):
        x=sign*1.17
        box('Rolled arm supporting panel',(x,-.005,.67),(.31,1.05,.53),0,.12)
        cushion('Generous leather rolled arm',(x,-.015,.94),(.42,1.12,.43),0,.48)
        cap=cushion('Upholstered scroll arm end cap',(x,-.51,.855),(.345,.18,.53),0,.50)
        sewn_welt(cap,1,'XZ',r=.007)
        for j in range(17):
            a=2*math.pi*j/17
            xx=x+.145*sp(math.cos(a),.5);zz=.855+.225*sp(math.sin(a),.5)
            yy=-.51-.09*(1-(.145/.1725)**4)**.25-.008
            ball('Brass hand set nailhead',(xx,yy,zz),(.024,.014,.024),8)
        # Longitudinal arm seams emphasize the rolled leather form.
        cord('Arm roll seam',[(x+sign*.13,y,1.095) for y in np.linspace(-.43,.37,25)],1,.004)
    for k in range(3):
        x=(k-1)*.703
        seat=cushion('Plump leather seat '+str(k+1),(x,-.125,.61),(.698,.79,.25),0,.40)
        sewn_welt(seat,1,fraction=-.35,r=.005)
        sewn_welt(seat,0,fraction=.35,r=.005)
    for x in np.linspace(-1.09,1.09,36):ball('Brass apron nailhead',(x,-.532,.355),(.022,.014,.022),8)
    for x in (-.79,.79):pillow('Ochre herringbone scatter pillow',(x,.025,.85),(.40,.18,.39),9,-10 if x<0 else 10,9)

def throw_blanket():
    path=[(-.08,.86),(-.055,1.02),(.015,1.17),(.15,1.25),(.30,1.23),(.43,1.16),(.49,.99),(.51,.81)]
    verts=[];faces=[];nx=36
    for j,(y,z) in enumerate(path):
        for i in range(nx+1):
            u=i/nx;x=.62+(u-.5)*.47
            wave=.012*math.cos(u*math.pi*12)
            verts.append((x,y+wave,z+wave*.8+.008*math.sin(u*8+j)))
    for j in range(len(path)-1):
        for i in range(nx):
            a=j*(nx+1)+i;faces.append((a,a+1,a+nx+2,a+nx+1))
    o=mesh('Herringbone throw with draped folds',verts,faces,10)
    sub=o.modifiers.new('Soft cloth folds','SUBSURF');sub.levels=1
    bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=sub.name)
    so=o.modifiers.new('Woven cloth thickness','SOLIDIFY');so.thickness=.008
    bpy.ops.object.modifier_apply(modifier=so.name)
    # Retile new UVs after subdivision to avoid unassigned areas.
    for end in (0,-1):
        y,z=path[end]
        for x in np.linspace(.41,.83,9):
            ball('Tassel knot',(x,y,z-.015),(.026,.026,.035),10)
            for dx in (-.008,0,.008):cord('Cream throw tassel',[(x+dx,y,z-.02),(x+dx*.7,y-.008,z-.085)],10,.004)

def harbour():
    # Same jointed construction as the concept: two standard seats, right chaise.
    for cx,cy,w,d in ((-.43,0,1.88,1.04),(.91,-.30,.88,1.64)):
        box('Honey oak floating plinth',(cx,cy,.24),(w,d,.14),7,.045)
        box('Blue upholstered base',(cx,cy,.39),(w,d,.23),2,.075)
        box('Charcoal underside',(cx,cy,.16),(w-.13,d-.14,.025),13,.01)
    for x,y in ((-1.14,-.38),(-1.14,.36),(1.12,-.96),(1.12,.36),(.30,-.37)):
        tilt=(math.radians(7 if y>0 else -7),math.radians(8 if x>0 else -8),0)
        leg('Splayed solid oak foot',(x,y,.125),.065,.085,.25,7,tilt)
        leg('Brass foot ferrule',(x,y,.035),.068,.072,.07,8,tilt)
    for x in (-1.23,1.23):
        arm=cushion('Soft square tailored arm',(x,-.015,.72),(.30,1.08,.66),2,.34)
        sewn_welt(arm,3,'XZ',r=.006)
    box('Upholstered back support',(0,.395,.80),(2.43,.25,.73),2,.09)
    for i,x in enumerate((-.805,0,.805)):
        rot=(math.radians(-7),0,0)
        back=cushion('Fitted back cushion '+str(i+1),(x,.245,.95),(.79,.31,.65),2,.38,rot)
        sewn_welt(back,3,'XZ',r=.005)
    for i,x in enumerate((-.805,0,.805)):
        d=1.36 if i==2 else .83;y=-.385 if i==2 else -.12
        seat=cushion('Continuous chaise cushion' if i==2 else 'Standard seat cushion '+str(i+1),(x,y,.60),(.79,d,.24),2,.37)
        sewn_welt(seat,3,fraction=.25,r=.006)
        sewn_welt(seat,2,fraction=-.35,r=.004)
    pillow('Rust lumbar pillow',(-.29,-.045,.80),(.48,.18,.26),11,4,11)
    pillow('Geometric cream pillow',(.47,.01,.88),(.36,.18,.37),10,-7,3,True)
    throw_blanket()

def curved_slab(name,z,depth,tile,back=.48,front=-.50):
    # Bowed front edge matching the kidney-shaped upholstered silhouette.
    outline=[]
    for t in np.linspace(0,1,65):
        x=-1.30+2.60*t;y=front+.16*(1-(x/1.30)**2)
        outline.append((x,y))
    for t in np.linspace(0,1,65):
        x=1.30-2.60*t;y=-.06+(back+.06)*math.sqrt(max(0,1-(x/1.36)**2))
        outline.append((x,y))
    n=len(outline);vs=[(x,y,zz) for zz in (z-depth/2,z+depth/2) for x,y in outline]
    fs=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]
    fs.extend((i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n))
    o=mesh(name,vs,fs,tile)
    be=o.modifiers.new('Soft curved joinery','BEVEL');be.width=min(.028,depth*.4);be.segments=3
    bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=be.name)
    wn=o.modifiers.new('Joinery normals','WEIGHTED_NORMAL');wn.keep_sharp=True;bpy.ops.object.modifier_apply(modifier=wn.name)
    return o

def sunset():
    curved_slab('Stepped walnut plinth lower',.215,.13,6)
    curved_slab('Inset brass ribbon',.278,.025,8,back=.482,front=-.502)
    curved_slab('Stepped walnut plinth upper',.317,.07,6)
    curved_slab('Curved upholstered foundation',.425,.19,4,back=.49,front=-.51)
    curved_slab('Curved dust cover',.145,.02,13,back=.43,front=-.43)
    for x,y in ((-1.08,-.33),(1.08,-.33),(-1.08,.35),(1.08,.35)):
        leg('Tapered walnut club foot',(x,y,.095),.065,.085,.19,6)
        leg('Brass club foot ferrule',(x,y,.025),.068,.073,.05,8)
    # Nine full-height radial padded segments form a continuous scalloped back
    # and wrap down into the arms. Outer shell is upholstered as well.
    angles=np.linspace(-math.pi/2,math.pi/2,10)
    verts=[];faces=[];ns=144;nh=18
    for j in range(nh+1):
        v=j/nh
        for i in range(ns+1):
            a=-math.pi/2+math.pi*i/ns
            x=1.19*math.sin(a);y=.45*math.cos(a)-.04
            top= .89+.40*math.cos(a)
            verts.append((x,y+.105,.48+v*(top-.48)))
    for j in range(nh):
        for i in range(ns):
            a=j*(ns+1)+i;faces.append((a,a+1,a+ns+2,a+ns+1))
    o=mesh('Continuous velvet outer shell',verts,faces,4)
    so=o.modifiers.new('Upholstered shell thickness','SOLIDIFY');so.thickness=.11
    bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=so.name)
    # Each broad padded channel has an arched cap and deeply recessed borders.
    for k in range(9):
        a0,a1=angles[k],angles[k+1]
        verts=[];faces=[];nu=14;nv=24
        for j in range(nv+1):
            v=j/nv
            for i in range(nu+1):
                u=i/nu;a=a0+(a1-a0)*u
                top=.89+.40*math.cos(a)+.045*math.sin(math.pi*u)
                puff=.088*(math.sin(math.pi*u)**.65)*(math.sin(math.pi*v)**.3)
                x=(1.19-puff*.4)*math.sin(a)
                y=.45*math.cos(a)-.04-puff
                z=.49+(top-.49)*v
                verts.append((x,y,z))
        for j in range(nv):
            for i in range(nu):
                a=j*(nu+1)+i;faces.append((a,a+1,a+nu+2,a+nu+1))
        o=mesh('Sculpted velvet fan channel '+str(k+1),verts,faces,4)
        so=o.modifiers.new('Padded channel depth','SOLIDIFY');so.thickness=.065
        bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=so.name)
        # Tailored welt follows the scalloped top outline and panel divisions.
        toppts=[verts[nv*(nu+1)+i] for i in range(nu+1)]
        cord('Scalloped crest welt',toppts,5,.006)
        pts=[verts[j*(nu+1)] for j in range(nv+1)]
        cord('Vertical channel seam',pts,5,.0035)
    # Low, rounded arm pads connect the ends of the fan back to seat level.
    for sign in (-1,1):
        arm=cushion('Integrated wraparound velvet arm',(sign*1.185,-.235,.74),(.30,.66,.35),4,.55,rot=(0,math.radians(-sign*13),0))
        sewn_welt(arm,5,'XZ',r=.005)
    for k,x in enumerate((-.77,0,.77)):
        y=-.125+.07*(1-(x/1.3)**2)
        rot=(0,0,math.radians(8 if x<0 else -8 if x>0 else 0))
        seat=cushion('Curved club seat '+str(k+1),(x,y,.605),(.78,.82,.245),4,.41,rot)
        sewn_welt(seat,5,fraction=.25,r=.006)
    pillow('Ivory Deco scatter pillow',(-.79,.04,.855),(.36,.17,.36),10,-10,5,True)
    pillow('Teal Deco scatter pillow',(.79,.04,.855),(.36,.17,.36),12,10,3,True)

def area(name,loc,power,size,target=(0,0,.6)):
    d=bpy.data.lights.new(name,'AREA');d.energy=power;d.shape='DISK';d.size=size
    o=bpy.data.objects.new(name,d);scene.collection.objects.link(o);o.location=loc
    o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
    return o

studio=bpy.data.collections.new('STUDIO | excluded from model export');scene.collection.children.link(studio)
def to_studio(o):
    for col in list(o.users_collection):col.objects.unlink(o)
    studio.objects.link(o)
floor_mat=bpy.data.materials.new('Studio ivory');floor_mat.use_nodes=True
p=next(n for n in floor_mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Base Color'].default_value=(.75,.71,.64,1);p.inputs['Roughness'].default_value=.85
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.012));floor=bpy.context.object;floor.name='Studio floor';floor.data.materials.append(floor_mat);to_studio(floor)
for o in (area('Large softbox',(-3,-4,6),650,5),area('Cool fill',(4,-1,3.7),390,4),area('Warm rim',(-.4,4,4),700,3)):to_studio(o)
cd=bpy.data.cameras.new('Review Camera');camera=bpy.data.objects.new('Review Camera',cd);scene.collection.objects.link(camera);scene.camera=camera;to_studio(camera)
cd.type='ORTHO';cd.ortho_scale=3.85
def camera_view(pos,target=(0,-.05,.65),scale=3.85):
    camera.location=pos;cd.ortho_scale=scale
    camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()

stats_path=REVIEW/'mesh_statistics.json'
report=json.loads(stats_path.read_text()) if '--only' in sys.argv and stats_path.exists() else []
models=[('medium_couch_01_chesterfield',chesterfield),('medium_couch_02_harbour_chaise',harbour),('medium_couch_03_sunset_club',sunset)]
for index,(name,build) in enumerate(models,1):
    if '--only' in sys.argv and name!=sys.argv[sys.argv.index('--only')+1]:continue
    # Prior authored model is hidden, not deleted, until its source is saved.
    for col in list(bpy.data.collections):
        if col.name.startswith('MODEL '):
            for o in col.objects:o.hide_render=True;o.hide_set(True)
    parts=[];build()
    bpy.context.view_layer.update()
    floor_z=min((o.matrix_world @ v.co).z for o in parts for v in o.data.vertices)
    if abs(floor_z)>.00001:
        for o in parts:o.location.z-=floor_z
    collection=bpy.data.collections.new('MODEL '+name);scene.collection.children.link(collection)
    for o in parts:
        for col in list(o.users_collection):col.objects.unlink(o)
        collection.objects.link(o)
    root=bpy.data.objects.new(name,None);collection.objects.link(root)
    for o in parts:o.parent=root
    root['concept_reference']='Assets/_Project/Concepts/Couches/Medium/'+['Medium_Couch_01_Chesterfield.png','Medium_Couch_02_Harbour_Chaise.png','Medium_Couch_03_Sunset_Club.png'][index-1]
    root['units']='metres; X width, -Y front, Z up; floor-centre origin'
    root['notes']='Couch Guys medium delivery art only. No prefab or gameplay changes.'
    # Save the editable source with all semantic pieces intact. Reference art is
    # packed into the .blend without introducing geometry into the export.
    reference=bpy.data.images.load(str(ROOT/root['concept_reference']),check_existing=True);reference.pack()
    camera_view((3.3,-5.5,3.1))
    bpy.ops.object.select_all(action='DESELECT');root.select_set(True);bpy.context.view_layer.objects.active=root
    for im in images.values():im.pack()
    # Keep each source self-contained: remove previous model collections before save.
    for col in list(bpy.data.collections):
        if col.name.startswith('MODEL ') and col!=collection:
            for o in list(col.objects):bpy.data.objects.remove(o,do_unlink=True)
            bpy.data.collections.remove(col)
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/f'{name}.blend'))
    for label,pos in ([] if '--skip-renders' in sys.argv else [('Front',(3.3,-5.5,3.1)),('Rear',(-3.3,5.5,2.9)),('Side',(5,-.05,2.0))]):
        camera_view(pos)
        scene.render.filepath=str(REVIEW/f'{name}_{label}.png');bpy.ops.render.render(write_still=True)
    # Duplicate editable parts, apply transforms, and join for one draw call.
    bpy.ops.object.select_all(action='DESELECT');dupes=[]
    for original in parts:
        o=original.copy();o.data=original.data.copy();scene.collection.objects.link(o)
        o.parent=None;o.matrix_world=original.matrix_world.copy();o.hide_render=False;o.hide_set(False);dupes.append(o);o.select_set(True)
    bpy.context.view_layer.objects.active=dupes[0];bpy.ops.object.join();lod0=bpy.context.object;lod0.name=f'MC{index:02}_LOD0'
    scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    # One atlas, one material slot. Join leaves duplicate slots on some versions.
    lod0.data.materials.clear();lod0.data.materials.append(atlas)
    for face in lod0.data.polygons:face.material_index=0
    lod0.data.calc_loop_triangles()
    if len(lod0.data.loop_triangles)>36000:
        bpy.context.view_layer.objects.active=lod0
        mod=lod0.modifiers.new('Export topology budget','DECIMATE')
        mod.ratio=36000/len(lod0.data.loop_triangles);mod.use_collapse_triangulate=True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    exportroot=bpy.data.objects.new(name+'_Export',None);scene.collection.objects.link(exportroot);lod0.parent=exportroot
    lods=[lod0]
    for level,ratio in ((1,.48),(2,.20)):
        o=lod0.copy();o.data=lod0.data.copy();scene.collection.objects.link(o);o.name=f'MC{index:02}_LOD{level}';o.parent=exportroot
        bpy.context.view_layer.objects.active=o
        mod=o.modifiers.new('Simplified upholstery','DECIMATE');mod.ratio=ratio;mod.use_collapse_triangulate=True
        bpy.ops.object.modifier_apply(modifier=mod.name);lods.append(o)
    counts=[]
    for o in lods:
        # Collapse interpolation can slightly extrapolate UV coordinates. Keep
        # each face in its own padded material cell at every LOD.
        uv=o.data.uv_layers.active.data
        for face in o.data.polygons:
            centre=[sum(uv[li].uv[k] for li in face.loop_indices)/len(face.loop_indices) for k in range(2)]
            cell=[max(0,min(3,int(c*4))) for c in centre]
            for li in face.loop_indices:
                for k in range(2):uv[li].uv[k]=max((cell[k]+.025)/4,min((cell[k]+.975)/4,uv[li].uv[k]))
        o.data.calc_loop_triangles();counts.append(len(o.data.loop_triangles))
    bounds=[lod0.matrix_world@Vector(c) for c in lod0.bound_box]
    dims=[max(v[i] for v in bounds)-min(v[i] for v in bounds) for i in range(3)]
    entry={'model':name,'triangles':counts,'dimensions_blender_xyz_m':dims,'parts':len(parts),'material_slots_per_lod':1,'floor_z':min(v.z for v in bounds),'lod_names':[o.name for o in lods]}
    report=[r for r in report if r['model']!=name]+[entry]
    bpy.ops.object.select_all(action='DESELECT');exportroot.select_set(True)
    for o in lods:o.select_set(True)
    bpy.context.view_layer.objects.active=exportroot
    bpy.ops.export_scene.fbx(filepath=str(OUT/f'{name}.fbx'),use_selection=True,object_types={'EMPTY','MESH'},
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_space_transform=True,
        add_leaf_bones=False,bake_anim=False,path_mode='RELATIVE',mesh_smooth_type='FACE',use_custom_props=True)
    for o in lods+[exportroot]:bpy.data.objects.remove(o,do_unlink=True)
    print('MODEL_COMPLETE',json.dumps(entry),flush=True)

(REVIEW/'mesh_statistics.json').write_text(json.dumps(sorted(report,key=lambda r:r['model']),indent=2))
(SOURCE/'materials.json').write_text(json.dumps({'material':'MC_SharedUpholsteryAtlas','tiles':[{'name':s[0],'base_color_linear':s[1],'roughness':s[2],'metallic':s[3],'pattern':s[4]} for s in SPECS],'tile_size':TILE,'atlas_size':N},indent=2))
print('MEDIUM_COUCHES_COMPLETE',flush=True)
