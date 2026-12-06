"""One-time additive art pass. Never edits the original depot model or existing meshes."""
import ast, hashlib, json, math
from pathlib import Path
import bpy
import numpy as np
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT/'ArtSource/Depot02/SurfacePass'
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'Assets/_Project/Models/depot_02/depot_02.blend'), load_ui=False)
s = bpy.context.scene
helpers = ast.parse((ROOT/'Tools/Blender/detail_depot02_exterior.py').read_text().replace('D02_EXT_', 'D02_SURF_'))
exec(compile(ast.Module(body=[n for n in helpers.body if isinstance(n, ast.FunctionDef) and n.name in {'fingerprint','own','box','pipe','cylinder'}], type_ignores=[]), 'helpers', 'exec'))
original = {o.name: fingerprint(o) for o in s.objects}
col = bpy.data.collections.new('Depot02_SurfaceDetails'); s.collection.children.link(col)
palette = {m.name[4:]: m for m in bpy.data.materials if m.name.startswith('D02_')}
groups = {}

# A single mapped concrete finish: no new collision or raised floor geometry.
# sRGB values are encoded explicitly so Blender and Unity read the same albedo.
W,H=2048,1536
x,y=np.meshgrid(np.linspace(-13.78,13.78,W),np.linspace(-9.78,9.78,H))
rng=np.random.default_rng(702)
variation=np.zeros((H,W))
for freq,amp in [(0.7,.009),(2.1,.005),(5.3,.002)]:
    for i in range(4):
        a,b,c=rng.uniform(.4,1.6),rng.uniform(.4,1.6),rng.uniform(0,6.28)
        variation+=amp/4*np.sin(x*freq*a+y*freq*b+c)*np.cos(y*freq*.8-x*freq*.3)
variation+=rng.normal(0,.0015,(H,W))
# 4m slabs, restrained joints with a narrow soft bevel edge.
dx=np.abs((x+12)%4-2); dy=np.abs((y+8)%4-2)
joint=np.minimum(dx,dy)
variation-=.048*np.exp(-(joint/.016)**2)
variation+=.008*np.exp(-((joint-.03)/.016)**2)
# Broad, faint paired wheel arcs entirely inside the existing vehicle lane.
for offset in (-.95,.95):
    centre=-7.5+offset+.25*np.sin((y+8)*.25)
    distance=np.abs(x-centre)
    mask=np.exp(-(distance/.075)**2)*np.clip((y+8.6)*2,0,1)*np.clip((5-y)/3,0,1)
    variation-=.022*mask*(.65+.35*np.sin(y*4.3)**2)
# A few soft trolley rubs near the shelf, without scattered debris.
for cx,cy,angle in [(1.5,-7.9,.4),(2.3,-8,.2),(9.6,-2.7,-.6)]:
    u=(x-cx)*math.cos(angle)+(y-cy)*math.sin(angle)
    v=-(x-cx)*math.sin(angle)+(y-cy)*math.cos(angle)
    variation-=.014*np.exp(-(u/.4)**4-(v/.025)**2)
base=np.array([.36,.44,.55])
linear=np.clip(base[None,None,:]+variation[:,:,None],0,1)
rgb=np.where(linear<=.0031308,linear*12.92,1.055*linear**(1/2.4)-.055)
rgba=np.concatenate([rgb,np.ones((H,W,1))],axis=2).astype(np.float32)
img=bpy.data.images.new('Depot02_ConcreteFinish',width=W,height=H)
img.pixels.foreach_set(rgba.ravel()); img.filepath_raw=str(OUT/'Depot02_ConcreteFinish.png'); img.file_format='PNG'; img.save()
mat=bpy.data.materials.new('D02_ConcreteFinish'); mat.use_nodes=True
bs=mat.node_tree.nodes.get('Principled BSDF'); bs.inputs['Roughness'].default_value=.78
tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=img
mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color']);palette['ConcreteFinish']=mat
me=bpy.data.meshes.new('ConcreteFinish');me.from_pydata([(-13.78,-9.78,.003),(13.78,-9.78,.003),(13.78,9.78,.003),(-13.78,9.78,.003)],[],[(0,1,2,3)])
o=bpy.data.objects.new('ConcreteFinish',me);col.objects.link(o);own(o,'ConcreteFinish','ConcreteFinish')
uv=me.uv_layers.new()
for loop,co in zip(uv.data,[(0,0),(1,0),(1,1),(0,1)]):loop.uv=co

def front_vent(x,w):
    box('FrontKickVents',(x,-9.68,.53),(w,.11,.72),'Steel',.025)
    box('FrontKickVents',(x,-9.61,.53),(w-.14,.045,.57),'Rubber',.012)
    for i in range(5):box('FrontKickVents',(x,-9.57,.31+i*.11),(w-.21,.07,.043),'Teal',.008)
    for dx in (-w/2+.07,w/2-.07):
        for z in (.25,.81):cylinder('FrontKickVents',(x+dx,-9.59,z),.027,.027,'Silver','Y')

# Low wall detail never crosses either door opening or the original furniture.
for x,w in [(-12.45,1.2),(-2.65,.72),(8.9,1.15),(11.1,1.3)]:front_vent(x,w)
for a,b in [(-13.1,-11.7),(-3.1,-2.1),(7.6,9.7),(10.2,12.9)]:
    box('FrontBumperRails',((a+b)/2,-9.60,1.04),(b-a,.13,.13),'Steel',.025)
    for x0 in (a+.12,b-.12):cylinder('FrontBumperRails',(x0,-9.52,1.04),.026,.027,'Silver','Y')

# Side kick panels sit inside the existing teal dado, well below all windows.
for side in (-1,1):
    for a,b in ([(-8.6,-1.0),(4.5,8.5)] if side==1 else [(-8.6,8.5)]):
        y0=a+.65
        while y0+.65<b:
            x0=side*13.67
            box('SideKickVents',(x0,y0,.73),(.09,1.2,.59),'Steel',.02)
            box('SideKickVents',(x0-side*.055,y0,.73),(.03,1.04,.45),'Rubber',.008)
            for i in range(4):box('SideKickVents',(x0-side*.08,y0,.56+i*.11),(.06,1.0,.04),'Teal',.007)
            y0+=2.3
        box('SideBumperRails',(side*13.60,(a+b)/2,1.66),(.13,b-a,.15),'Steel',.025)
        for yy in np.arange(a+.2,b,.9):
            o=cylinder('SideBumperRails',(side*13.52,float(yy),1.66),.028,.024,'Silver');o.rotation_euler[1]=math.pi/2

# Two new compact service stations in genuinely blank wall areas.
for x0,z,w,h in [(8.8,3.05,.82,1.03),(-1.75,5.85,.64,.76)]:
    box('UtilityStations',(x0,-9.64,z),(w,.23,h),'Steel',.035)
    box('UtilityStations',(x0,-9.49,z),(w-.10,.07,h-.10),'Teal',.02)
    for dz in (-.18,-.07,.04):box('UtilityStations',(x0,-9.444,z+dz),(w*.55,.025,.025),'Rubber',.004)
    box('UtilityStations',(x0+w*.3,-9.43,z+.18),(.055,.03,.10),'Yellow',.009)
    for dx in (-w/2+.10,w/2-.10):
        cylinder('UtilityStations',(x0+dx,-9.44,z+h/2-.11),.024,.024,'Silver','Y')
    top=z+h/2
    pipe('ServiceConduits',[(x0-.18,-9.58,top),(x0-.18,-9.58,top+.38),(x0+.28,-9.58,top+.38),(x0+.28,-9.58,7.30)],.033,'Silver')
    for zz in np.arange(top+.65,7.2,.8):box('ConduitClamps',(x0+.28,-9.58,float(zz)),(.15,.10,.045),'Steel',.008)

# Back wall: sparse bolted access panels and a single tidy service run.
for x0 in (-6.5,0,12):
    box('RearAccessPanels',(x0,9.72,3.0),(1.1,.10,1.4),'Silver',.022)
    box('RearAccessPanels',(x0,9.65,3.0),(.97,.045,1.27),'Ivory',.016)
    box('RearAccessPanels',(x0+.32,9.61,3),(.045,.05,.21),'Steel',.008)
pipe('RearServiceRun',[(-9.0,9.60,4.8),(10.5,9.60,4.8),(10.5,9.60,2.7)],.042,'Silver')
for x0 in range(-8,11,2):box('RearServiceClamps',(x0,9.60,4.8),(.07,.13,.19),'Steel',.01)

# Thin perimeter service plates; no colliders and only 12mm above the original floor.
for x0,y0 in [(11.8,-8.8),(-12.3,-6.0),(12.1,6.6)]:
    box('FloorServicePlates',(x0,y0,.008),(.76,.48,.008),'Steel',.005)
    box('FloorServicePlates',(x0,y0,.013),(.66,.38,.005),'Silver',.003)
    for dx in (-.27,.27):
        for dy0 in (-.13,.13):cylinder('FloorServicePlates',(x0+dx,y0+dy0,.018),.018,.004,'Steel')
    for dx in (-.06,.06):box('FloorServicePlates',(x0+dx,y0,.017),(.025,.11,.003),'Rubber',0)

# Bake only new modifiers; all original geometry and transforms remain untouched.
for name,parts in groups.items():
    bpy.ops.object.select_all(action='DESELECT')
    for ob in parts:
        ob.select_set(True);bpy.context.view_layer.objects.active=ob
        if ob.type=='CURVE':bpy.ops.object.convert(target='MESH')
        for mod in list(ob.modifiers):bpy.ops.object.modifier_apply(modifier=mod.name)
        ob.select_set(False)
    for ob in parts:ob.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    if len(parts)>1:bpy.ops.object.join()
    parts[0].name='D02_SURF_'+name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
assert all(fingerprint(bpy.data.objects[n])==v for n,v in original.items()),'Original depot changed'
meshes=[]
for ob in col.objects:
    me=ob.data;me.calc_loop_triangles()
    # Split loops to retain face normals and UV seams in the Unity mesh.
    vertices=[];normals=[];uvs=[];indices=[[] for _ in me.materials]
    for tri in me.loop_triangles:
        start=len(vertices)
        for li in tri.loops:
            v=me.vertices[me.loops[li].vertex_index].co;n=tri.normal
            vertices.append(dict(x=-v.x,y=v.z,z=-v.y));normals.append(dict(x=-n.x,y=n.z,z=-n.y))
            uv0=me.uv_layers.active.data[li].uv if me.uv_layers.active else (0,0)
            uvs.append(dict(x=float(uv0[0]),y=float(uv0[1])))
        indices[tri.material_index].extend([start+2,start+1,start])
    meshes.append(dict(name=ob.name,vertices=vertices,normals=normals,uv=uvs,materials=[m.name for m in me.materials],submeshes=[dict(indices=i) for i in indices]))
(OUT/'meshes.json').write_text(json.dumps(dict(meshes=meshes)))
(OUT/'source-validation.json').write_text(json.dumps(dict(preservedOriginalObjects=len(original),assemblies=len(meshes),triangles=sum(len(sm['indices'])//3 for m in meshes for sm in m['submeshes']),originalFingerprints=original),indent=2))
img.pack()
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'depot_02_surface_details.blend'))
c=s.camera;c.location=(8,5.8,4.7);c.rotation_euler=(Vector((1,-9.5,4.1))-c.location).to_track_quat('-Z','Y').to_euler();c.data.type='PERSP';c.data.lens=20
s.render.resolution_x=1500;s.render.resolution_y=900;s.render.resolution_percentage=100;s.cycles.samples=32
s.render.filepath=str(OUT/'Depot02_SurfacePass_Interior.png');bpy.ops.render.render(write_still=True)
print('SURFACE_PASS_COMPLETE',len(meshes),flush=True)
