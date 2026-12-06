"""Blender-authored bevelled station signage, exported as editable meshes for Unity."""
from pathlib import Path
import bpy, bmesh, math, json, sys
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'ArtSource/Depot02/RecyclingSign';OUT.mkdir(parents=True,exist_ok=True)
PASS=int(sys.argv[-1]) if sys.argv[-1].isdigit() else 1
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
materials={}
for name,color in {'D02_Steel':(.12,.18,.21,1),'D02_Silver':(.45,.53,.57,1),'D02_Teal':(.025,.075,.105,1),'D02_Yellow':(1,.65,.025,1),'D02_Rubber':(.015,.024,.03,1),'SignArtwork':(.06,.14,.19,1),'BadgeArtwork':(.06,.14,.19,1),'SignCyan':(.03,.9,1,1),'FloorArtwork':(.04,.1,.14,1)}.items():
    m=bpy.data.materials.new(name);m.diffuse_color=color;materials[name]=m
def finish(o,name,mat,bevel=0):
    o.name=name;o.data.materials.append(materials[mat])
    if bevel:
        b=o.modifiers.new('Manufactured edge radii','BEVEL');b.width=bevel;b.segments=5
        b.affect='EDGES'
        bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=b.name)
        for p in o.data.polygons:p.use_smooth=True
        n=o.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL');n.keep_sharp=True;n.weight=50
        bpy.ops.object.modifier_apply(modifier=n.name)
    return o
def box(name,p,size,mat,bevel=.04):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.dimensions=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);return finish(o,name,mat,bevel)
def plate(name,points,depth,y,z,mat,bevel=.03):
    n=len(points);verts=[(x,y+d,h+z) for d in [-depth/2,depth/2] for x,h in points]
    faces=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    if PASS>=3:
        bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o);return finish(o,name,mat,bevel)
def outline(w,h,c):return [(-w/2+c,-h/2),(w/2-c,-h/2),(w/2,-h/2+c),(w/2,h/2-c),(w/2-c,h/2),(-w/2+c,h/2),(-w/2,h/2-c),(-w/2,-h/2+c)]
def face(name,w,h,y,z,mat):
    v=[(-w/2,y,z-h/2),(w/2,y,z-h/2),(w/2,y,z+h/2),(-w/2,y,z+h/2)]
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(v,[],[(0,1,2,3)]);mesh.uv_layers.new()
    for p in mesh.polygons:
        for loop,uv in zip(p.loop_indices,[(0,0),(1,0),(1,1),(0,1)]):mesh.uv_layers[0].data[loop].uv=uv
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o);finish(o,name,mat)

# Preserve the existing casing footprint: 3.35m wide, 3.55m tall, centre (0,4.05,1.45).
plate('Sign_RearShell',outline(3.35,3.55,.22),.20,1.48,4.05,'D02_Steel',.095 if PASS>=2 else .065)
plate('Sign_SilverReveal',outline(3.25,3.45,.20),.055,1.345,4.05,'D02_Silver',.035)
plate('Sign_RecessedBezel',outline(3.14,3.34,.18),.065,1.30,4.05,'D02_Teal',.035)
face('Sign_Print',2.96,3.15,1.258,4.05,'SignArtwork')
# Protective castings follow the perimeter; they do not float across the face.
for side in [-1,1]:
    for top in [-1,1]:
        pts=[(side*x,top*z) for x,z in [(1.27,1.75),(1.49,1.75),(1.70,1.52),(1.70,1.13),(1.53,1.13),(1.44,1.45)]]
        plate('Sign_IntegratedCorner',pts,.16,1.27,4.05,'D02_Yellow',.055 if PASS>=2 else .035)
        for x,z in [(1.54,1.48),(1.61,1.24)]:
            bpy.ops.mesh.primitive_cylinder_add(vertices=12,radius=.031,depth=.025,location=(side*x,1.174,4.05+top*z),rotation=(math.pi/2,0,0))
            finish(bpy.context.object,'Sign_RecessedFastener','D02_Silver',.004)
# Rounded practical lamp housings, with restrained cyan inserts.
for x in [-1.04,1.04]:
    box('Sign_LightSocket',(x,1.29,5.77),(.61,.22,.23),'D02_Silver',.055)
    box('Sign_CyanLens',(x,1.16,5.77),(.46,.045,.105),'SignCyan',.035)
# Real hexagonal recycling badge and printed face, capped below the existing station bounds.
hexagon=[(math.cos(math.radians(i*60))*.49,math.sin(math.radians(i*60))*.49) for i in range(6)]
plate('Badge_ProtectiveRim',hexagon,.13,1.29,5.94,'D02_Yellow',.035)
plate('Badge_Recess',[(x*.86,z*.86) for x,z in hexagon],.04,1.195,5.94,'D02_Teal',.02)
face('Badge_Print',.61,.61,1.169,5.94,'BadgeArtwork')
# Satin wall-mounting channels and broad stand-off shoes replace the thin poles.
for x in [-1.11,1.11]:
    box('Mount_WallChannel',(x,1.96,4.0),(.24,.12,2.74),'D02_Steel',.045)
    box('Mount_BrushedInset',(x,1.885,4.0),(.13,.035,2.4),'D02_Silver',.022)
    for z in [2.89,5.1]:
        box('Mount_WallShoe',(x,1.98,z),(.42,.15,.34),'D02_Silver',.045)
        box('Mount_StandOff',(x,1.73,z),(.19,.47,.20),'D02_Steel',.04)
# Floor graphic is one textured surface; alpha contains its rounded silhouette.
mesh=bpy.data.meshes.new('Floor_Print');mesh.from_pydata([(-1.875,-4.625,.031),(1.875,-4.625,.031),(1.875,-2.175,.031),(-1.875,-2.175,.031)],[],[(0,1,2,3)]);mesh.uv_layers.new()
for p in mesh.polygons:
    for loop,uv in zip(p.loop_indices,[(0,0),(1,0),(1,1),(0,1)]):mesh.uv_layers[0].data[loop].uv=uv
o=bpy.data.objects.new('Floor_Print',mesh);bpy.context.collection.objects.link(o);finish(o,'Floor_Print','FloorArtwork')

bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'RecyclingSign.blend'))
parts=[]
for o in bpy.context.scene.objects:
    if o.type!='MESH':continue
    mesh=o.data;mesh.calc_loop_triangles();uvlayer=mesh.uv_layers.active
    vertices=[];normals=[];uv=[];indices=[]
    for tri in mesh.loop_triangles:
        for li in reversed(tri.loops):
            loop=mesh.loops[li];p=o.matrix_world@mesh.vertices[loop.vertex_index].co
            n=o.matrix_world.to_3x3()@mesh.corner_normals[li].vector
            vertices.append([p.x,p.z,p.y]);normals.append([n.x,n.z,n.y]);uv.append(list(uvlayer.data[li].uv) if uvlayer else [0,0]);indices.append(len(indices))
    parts.append(dict(name=o.name,material=mesh.materials[0].name,vertices=vertices,normals=normals,uv=uv,indices=indices))
(OUT/'meshes.json').write_text(json.dumps({'parts':parts}))
(OUT/f'BlenderPass{PASS}.json').write_text(json.dumps({'pass':PASS,'parts':len(parts),'triangles':sum(len(p['indices'])//3 for p in parts),'bounds':'Preserved sign casing 3.35 x 3.55; floor 3.75 x 2.45; station placement unchanged'},indent=2))
print('Blender sign authored:',len(parts),'parts')
