"""Explicit Character03 authoring using the established Character02 export workflow.

Creates new assets only. Original Hodaart mesh positions and skin weights are
asserted unchanged by the shared workflow before joining fitted accessories.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from character03_mask_fit import fit_mask
ROOT = Path(__file__).resolve().parents[2]
workflow = Path(__file__).with_name('create_character02_thief.py').read_text()
workflow = workflow.replace('Character02', 'Character03').replace('CHARACTER02', 'CHARACTER03').replace('Character 02', 'Character 03')
start = workflow.index("colors={n:nearest_swatch")
end = workflow.index('\nold_objects=', start)
workflow = workflow[:start] + """original_image=bpy.data.images.load(str(PACK/'Textures/Characters Color Pallet.png'),check_existing=True)
original_pixels=list(original_image.pixels)
original_width,original_height=original_image.size[:]
def original_swatch(uv):
    x=min(original_width-1,int(uv.x*original_width));y=min(original_height-1,int(uv.y*original_height))
    offset=(y*original_width+x)*4
    return nearest_swatch(original_pixels[offset:offset+3])
def swatch(slot): return ((slot%16+.5)/16,(slot//16+.5)/16)
colors={n:swatch(i) for n,i in {'jacket':128,'pants':129,'trim':130,'gold':131,'white':132}.items()}
""" + workflow[end:]
start = workflow.index('    color=\'skin\'')
end = workflow.index('\nbefore=set(bpy.data.objects)', start)
workflow = workflow[:start] + """    old_uv=uv.data[poly.loop_start].uv
    old=int(old_uv.x*16)+16*int(old_uv.y*16)
    color=None
    # Sizes refer to disconnected pieces in Character03's supplied source mesh.
    if size==708: color='jacket' if old==133 else 'trim'
    elif size==442:
        color='pants' if old==105 else 'trim' if old in (121,89) else None
    elif size==155 and 'Hand' in dominant: color='trim'
    elif size==295: color='gold' if old in (42,43) else 'white' if old==7 else 'trim'
    elif size in (42,68): color='gold' if old==84 else 'trim'
    target_uv=colors[color] if color else original_swatch(old_uv)
    for i in poly.loop_indices: uv.data[i].uv=target_uv
""" + workflow[end:]
start = workflow.index("        if bone=='mixamorig:Head':")
end = workflow.index('\n    mesh.materials.clear()', start)
workflow = workflow[:start] + """        if bone=='mixamorig:Head':
            if 'Mask' in name:
                v.co.x*=1.30;v.co.y*=1.16;v.co.z-=.015
                v.co=fit_mask(v.co,v.index<462)
            else:
                v.co.x*=1.45;v.co.y*=1.06;v.co.z-=.025
        else:
            v.co.x*=1.35;v.co.y*=1.42;v.co.z+=.015
""" + workflow[end:]
# Execute with this file's location so the shared relative project paths resolve.
exec(compile(workflow, str(__file__), 'exec'))
