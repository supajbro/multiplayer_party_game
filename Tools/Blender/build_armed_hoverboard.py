"""Explicit authoring of a separate armed hoverboard; never changes the original."""
from pathlib import Path
import bpy, math, json, hashlib
from mathutils import Vector, Matrix

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / 'ArtSource/Vehicles/ArmedHoverboard'
OUTPUT = ROOT / 'Assets/_Project/Models/Vehicles/ArmedHoverboard'
ORIGINAL = ROOT / 'Assets/_Project/Models/Hoverboard/magnetic_hoverboard.blend'
SOURCE.mkdir(parents=True, exist_ok=True)
OUTPUT.mkdir(parents=True, exist_ok=True)
original_hash = hashlib.sha256(ORIGINAL.read_bytes()).hexdigest()
bpy.ops.wm.open_mainfile(filepath=str(ORIGINAL))
scene = bpy.context.scene
root = bpy.data.objects['Magnetic_Hoverboard']
root.name = 'ArmedHoverboard'
keep = {'Main_Hoverboard_Body', 'Prow_Mask_Emblem'}
for obj in list(scene.objects):
    if obj.type == 'MESH' and obj.name not in keep and not obj.name.startswith('Hover_Pad_'):
        bpy.data.objects.remove(obj, do_unlink=True)

# Copy the palette so the original board's materials remain independent.
palette = {}
for mat in list(bpy.data.materials):
    copy = mat.copy()
    label = mat.name.split(' • ')[-1]
    copy.name = 'AH_' + label.replace(' ', '_')
    palette[label] = copy
for obj in list(scene.objects):
    if obj.type == 'MESH':
        for slot in obj.material_slots:
            slot.material = palette[slot.material.name.split(' • ')[-1]]
white = palette['Porcelain white armour']
metal = palette['Brushed alloy']
dark = palette['Graphite chassis']
rubber = palette['Soft black rubber']
cyan = palette['Cyan emission']
gold = palette['Safety amber']
glass = palette['Display glass']
for mat in palette.values():
    node = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    node.inputs['Roughness'].default_value = .33 if mat == white else .4
    if mat == cyan:
        node.inputs['Base Color'].default_value = (.015, .7, .85, 1)
        node.inputs['Emission Color'].default_value = (.005, .8, 1, 1)
        node.inputs['Emission Strength'].default_value = 3.5
        mat.diffuse_color = (.015, .7, .85, 1)

def empty(name, loc, parent=root):
    obj = bpy.data.objects.new(name, None)
    scene.collection.objects.link(obj)
    obj.parent = parent
    obj.location = loc
    obj.empty_display_size = .13
    return obj

deck = empty('Deck', (0, 0, 0))
yaw = empty('TurretYaw', (0, -1.35, .83))
pitch = empty('GunPitch', (0, 0, .57), yaw)

def finish(obj, name, mat, parent, bevel=0):
    obj.name = name
    obj.data.materials.append(mat)
    if bevel:
        mod = obj.modifiers.new('Manufactured edge radius', 'BEVEL')
        mod.width = bevel
        mod.segments = 3
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    mod = obj.modifiers.new('Weighted surface normals', 'WEIGHTED_NORMAL')
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)
    obj.parent = parent
    return obj

def box(name, pos, size, mat, parent=deck, bevel=.025, rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=pos)
    obj = bpy.context.object
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    finish(obj, name, mat, parent, bevel)
    if rot:
        obj.rotation_euler = rot
    return obj

def cylinder(name, pos, radius, depth, mat, parent=yaw, axis='Z', vertices=32):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=pos)
    obj = bpy.context.object
    finish(obj, name, mat, parent, .012)
    if axis == 'Y': obj.rotation_euler.x = math.pi / 2
    if axis == 'X': obj.rotation_euler.y = math.pi / 2
    return obj

def prism(name, polygon, z, thickness, mat, parent=deck, bevel=.015):
    count = len(polygon)
    verts = [(x, y, height) for height in (z-thickness/2, z+thickness/2) for x,y in polygon]
    faces = [tuple(reversed(range(count))), tuple(range(count,2*count))]
    faces += [(i,(i+1)%count,(i+1)%count+count,i+count) for i in range(count)]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(obj)
    return finish(obj, name, mat, parent, bevel)

def tube(name, points, radius, mat, parent):
    curve = bpy.data.curves.new(name, 'CURVE')
    curve.dimensions = '3D'
    curve.bevel_depth = radius
    curve.bevel_resolution = 3
    spline = curve.splines.new('BEZIER')
    spline.bezier_points.add(len(points)-1)
    for point, co in zip(spline.bezier_points, points):
        point.co = co
        point.handle_left_type = 'AUTO'
        point.handle_right_type = 'AUTO'
    obj = bpy.data.objects.new(name, curve)
    scene.collection.objects.link(obj)
    obj.data.materials.append(mat)
    obj.parent = parent
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.convert(target='MESH')
    return bpy.context.object

# Flat rider deck, with no magnetic cradle, clamps or cargo anchors.
box('Continuous_deck_alloy_edge', (0,.47,.747), (1.27,3.28,.12), metal, bevel=.065)
box('Non_slip_graphite_deck', (0,.47,.807), (1.17,3.20,.075), dark, bevel=.045)
for y in [-.92,-.70,-.48,1.12,1.36,1.60,1.84]:
    box('Raised_traction_rib', (0,y,.863), (1.03,.075,.025), rubber, bevel=.009)
outline = [(-.43,-.15),(.43,-.15),(.53,-.04),(.53,.73),(.38,.90),(-.38,.90),(-.53,.73),(-.53,-.04)]
prism('Service_hatch_outer_frame', outline, .87,.035,metal)
outline2 = [(x*.91,(y-.37)*.90+.37) for x,y in outline]
prism('Cyan_hatch_gasket', outline2,.892,.014,cyan)
outline3 = [(x*.88,(y-.37)*.87+.37) for x,y in outline2]
prism('Sealed_service_hatch', outline3,.904,.018,dark)
# Angular mask emblem in brushed alloy on the hatch.
prism('Deck_mask_emblem', [(-.23,.36),(-.11,.19),(.03,.32),(.18,.24),(.23,.43),(.10,.57),(-.03,.43),(-.16,.50)], .921,.012,metal)
for x in [-.52,.52]:
    for y in [-.20,.98]:
        cylinder('Deck_fastener', (x,y,.865), .036,.015,metal,deck,vertices=12)
        box('Fastener_slot',(x,y,.875),(.035,.008,.004),dark,bevel=.001)
for sign in [-1,1]:
    x=sign*.64
    box('Rear_armour_rail',(x,1.79,.91),(.19,.77,.19),white,bevel=.06)
    box('Rear_lamp_socket',(x,1.79,1.007),(.12,.55,.035),dark,bevel=.025)
    box('Rear_cyan_rail_light',(x,1.79,1.028),(.064,.45,.023),cyan,bevel=.022)
    box('Rear_amber_tab',(sign*.47,1.95,.89),(.13,.12,.035),gold,bevel=.012)
    box('Side_lamp_housing',(sign*.751,.35,.62),(.065,.52,.16),dark,bevel=.026)
    box('Side_cyan_status_light',(sign*.79,.35,.63),(.035,.41,.075),cyan,bevel=.015)

# Low traverse ring and two-sided elevation yoke.
cylinder('Turret_fixed_plinth',(0,-1.35,.86),.43,.14,white,deck,vertices=48)
cylinder('Turret_lower_bearing',(0,0,.115),.365,.11,dark)
cylinder('Turret_cyan_traverse_ring',(0,0,.179),.343,.035,cyan)
cylinder('Turret_top_bearing',(0,0,.215),.32,.05,metal)
for sign in [-1,1]:
    box('Yoke_dark_inset',(sign*.30,.01,.38),(.13,.30,.39),dark,yaw,.035,(-.20,0,0))
    box('Yoke_white_armour',(sign*.367,-.005,.41),(.095,.23,.40),white,yaw,.028,(-.20,0,0))
    cylinder('Elevation_hinge_amber',(sign*.427,-.035,.57),.115,.055,gold,yaw,'X')
    cylinder('Elevation_hinge_hub',(sign*.462,-.035,.57),.065,.032,metal,yaw,'X')
    cylinder('Elevation_hinge_centre',(sign*.482,-.035,.57),.031,.012,dark,yaw,'X')

# Compact energy cannon. All weapon geometry is a child of GunPitch.
box('Gun_receiver',(0,-.02,0),(.53,.83,.37),dark,pitch,.06)
box('Gun_upper_white_shroud',(0,-.10,.205),(.59,.73,.14),white,pitch,.045)
box('Gun_lower_white_shroud',(0,-.11,-.205),(.56,.76,.11),white,pitch,.035)
box('Gun_rear_cap',(0,.405,0),(.50,.16,.36),white,pitch,.05)
cylinder('Barrel_outer_casing',(0,-.57,0),.205,.38,dark,pitch,'Y')
cylinder('Barrel_energy_collar',(0,-.59,0),.174,.29,cyan,pitch,'Y')
for y in [-.49,-.61,-.72]:
    cylinder('Barrel_cooling_band',(0,y,0),.187,.035,metal,pitch,'Y')
cylinder('Muzzle_octagonal_armour',(0,-.815,0),.226,.13,white,pitch,'Y',8)
cylinder('Muzzle_dark_bore_rim',(0,-.892,0),.185,.045,dark,pitch,'Y',8)
cylinder('Muzzle_recess',(0,-.919,0),.145,.018,glass,pitch,'Y',32)
cylinder('Muzzle_energy_aperture',(0,-.931,0),.105,.012,cyan,pitch,'Y',32)
for sign in [-1,1]:
    box('Barrel_side_guard',(sign*.215,-.57,.17),(.10,.38,.085),white,pitch,.025)
    box('Barrel_side_cyan_inlay',(sign*.266,-.57,.17),(.015,.23,.025),cyan,pitch,.005)
    # Black inset and three luminous diagonal vents.
    box('Gun_side_vent_recess',(sign*.274,-.13,.015),(.025,.42,.19),glass,pitch,.02)
    for y in [-.26,-.13,0]:
        box('Gun_luminous_vent',(sign*.292,y,.015),(.016,.054,.12),cyan,pitch,.012,(.3,0,0))
    box('Gun_rear_amber_flash',(sign*.28,.26,.02),(.032,.19,.25),gold,pitch,.018)
    box('Gun_rear_dark_inset',(sign*.300,.26,.025),(.012,.11,.16),dark,pitch,.008)
box('Top_sight_housing',(0,.16,.327),(.38,.30,.19),dark,pitch,.04,(-.20,0,0))
box('Top_sight_bezel',(0,.015,.34),(.31,.045,.11),metal,pitch,.018,(-.20,0,0))
box('Top_sight_cyan_display',(0,-.012,.345),(.25,.018,.065),cyan,pitch,.015,(-.20,0,0))
box('Upper_barrel_rail',(0,-.30,.31),(.14,.32,.065),dark,pitch,.012)
box('Upper_rail_amber_tab',(0,-.47,.315),(.14,.07,.07),gold,pitch,.009)
for sign in [-1,1]:
    tube('Rear_power_conduit',[(sign*.17,.39,.08),(sign*.26,.54,.02),(sign*.24,.52,-.25),(sign*.13,.19,-.37)],.042,rubber,pitch)
    cylinder('Power_conduit_connector',(sign*.17,.39,.08),.065,.075,metal,pitch,'Y')

empty('Muzzle', (0,-.96,0),pitch)
empty('RiderAnchor',(0,.60,.93))
empty('CameraTarget',(0,.2,1.2))
root['description']='Armed hoverboard visual model. No cargo stack or magnetic attachment hardware.'
root['forward']='Blender -Y; Unity +Z'

# Merge static details by material within each functional assembly.
for assembly in [deck,yaw,pitch]:
    groups={}
    for obj in list(assembly.children):
        if obj.type=='MESH' and len(obj.data.materials)==1:
            groups.setdefault(obj.data.materials[0],[]).append(obj)
    for mat,objects in groups.items():
        if len(objects)<2: continue
        bpy.ops.object.select_all(action='DESELECT')
        for obj in objects: obj.select_set(True)
        bpy.context.view_layer.objects.active=objects[0]
        bpy.ops.object.join()
        bpy.context.object.name=assembly.name+'_'+mat.name

# Save the editable Blender master before the Unity export conversion.
scene.render.engine='CYCLES'
scene.cycles.device='CPU'
scene.cycles.samples=48
scene.render.resolution_x=1500
scene.render.resolution_y=1100
scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.camera.location=(6,-7.3,5)
scene.camera.rotation_euler=(Vector((0,0,.65))-scene.camera.location).to_track_quat('-Z','Y').to_euler()
scene.camera.data.type='ORTHO'
scene.camera.data.ortho_scale=6.0
scene.render.filepath=str(SOURCE/'ArmedHoverboardPreview.png')
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'ArmedHoverboard.blend'))
parts=[root]+list(root.children_recursive)
stats={'original_sha256':original_hash,'objects':len(parts),'mesh_objects':0,'triangles':0,'materials':[]}
for obj in parts:
    if obj.type=='MESH':
        obj.data.calc_loop_triangles()
        stats['mesh_objects']+=1
        stats['triangles']+=len(obj.data.loop_triangles)
for mat in sorted({m for o in parts if o.type=='MESH' for m in o.data.materials},key=lambda m:m.name):
    node=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    stats['materials'].append({'name':mat.name,'color':list(node.inputs['Base Color'].default_value),'metallic':node.inputs['Metallic'].default_value,'roughness':node.inputs['Roughness'].default_value,'emission':list(node.inputs['Emission Color'].default_value),'strength':node.inputs['Emission Strength'].default_value})
# Unity FBX axes follow the same conversion used by the project's hover truck.
mirror=Matrix.Diagonal((1,-1,1,1))
transforms={obj:obj.matrix_local.copy() for obj in parts}
for obj in parts:
    obj.matrix_local=mirror@transforms[obj]@mirror
    if obj.type=='MESH':
        obj.data.transform(mirror)
        obj.data.flip_normals()
bpy.ops.object.select_all(action='DESELECT')
for obj in parts: obj.select_set(True)
bpy.context.view_layer.objects.active=root
bpy.ops.export_scene.fbx(filepath=str(OUTPUT/'ArmedHoverboard.fbx'),use_selection=True,object_types={'MESH','EMPTY'},global_scale=1,apply_unit_scale=True,axis_forward='-Z',axis_up='Y',bake_anim=False,add_leaf_bones=False,use_custom_props=True)
for obj in parts:
    obj.matrix_local=transforms[obj]
    if obj.type=='MESH':
        obj.data.transform(mirror)
        obj.data.flip_normals()
assert hashlib.sha256(ORIGINAL.read_bytes()).hexdigest()==original_hash
(SOURCE/'ModelReport.json').write_text(json.dumps(stats,indent=2))
bpy.ops.render.render(write_still=True)
print('ARMED_HOVERBOARD_CREATED',stats['mesh_objects'],stats['triangles'],flush=True)
