"""Re-export the saved source without rebuilding geometry or re-rendering reviews."""
import bpy, json, textwrap
from pathlib import Path
from mathutils import Matrix, Vector
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/_Project/Models/GoldenCouchCatapult'
bpy.ops.wm.open_mainfile(filepath=str(OUT/'GoldenCouchCatapult.blend'))
S=bpy.context.scene;rig=bpy.data.objects['GCC_Rig'];ITER=5
act=bpy.data.actions['GCC_SourceSequence']
bone_names=['Base','Yaw','Couch','Arm_L','Arm_R','Barrel_L','Barrel_R','Rod_L','Rod_R']
clips=[('Idle',1,61),('WindUp',71,106),('Launch',116,134),('Reset',144,189),('LaunchAngle',199,274)]
def set_pose(p=0,yaw=0):
    rig['launch_angle_deg']=p;rig['direction_deg']=yaw;rig.update_tag();bpy.context.view_layer.update()
code=(ROOT/'Tools/Blender/build_golden_couch_catapult.py').read_text().rsplit('\nif ITER>=4:\n',1)[1]
code=code.split("\nprint('ITERATION_COMPLETE'",1)[0]
exec(compile(textwrap.dedent(code),str(__file__)+'::export','exec'))
