from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
(ROOT/'Artifacts/Character03Shotgun').mkdir(parents=True,exist_ok=True)
code=Path(__file__).with_name('preview_character03_thief.py').read_text()
code=code.replace('Character03Thief/Character03_Thief.blend','Character03Thief/Armed/Character03_Thief_Shotgun.blend')
code=code.replace('scene=bpy.context.scene;',"rig=bpy.data.objects['Character03_Thief_Rig'];rig.animation_data.action=bpy.data.actions['Thief_Idle'];rig.animation_data.action_slot=bpy.data.actions['Thief_Idle'].slots[0];bpy.context.scene.frame_set(12)\nscene=bpy.context.scene;")
code=code.replace('Artifacts/Character03Thief/', 'Artifacts/Character03Shotgun/Source_')
code=code[:code.index("for name,pos,target,scale in")] + """for name,pos,target,scale in [('Ready',(3,-5,2.3),(0,0,1.1),2.7),('Grip',(-3,-4,1.9),(0,-.25,1.2),1.2)]:
 cam.data.ortho_scale=scale
 cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
 scene.render.filepath=str(ROOT/f'Artifacts/Character03Shotgun/Source_{name}.png');bpy.ops.render.render(write_still=True)
"""
exec(compile(code,str(__file__),'exec'))
