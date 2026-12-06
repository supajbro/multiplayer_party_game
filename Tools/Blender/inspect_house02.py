from pathlib import Path
import bpy, json
ROOT=Path(__file__).resolve().parents[2]
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'Assets/_Project/Models/Houses/SmallHouses/small_house_01.blend'),load_ui=False)
objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
report={'blender':bpy.app.version_string,'roots':[o.name for o in bpy.context.scene.objects if not o.parent],
        'objects':[{'name':o.name,'location':list(o.location),'size':list(o.dimensions)} for o in objects],
        'materials':[{'name':m.name,'color':list(m.diffuse_color)} for m in bpy.data.materials]}
out=ROOT/'Artifacts/House02Concept';out.mkdir(parents=True,exist_ok=True)
(out/'OriginalBlenderModel.json').write_text(json.dumps(report,indent=2))
print('BLENDER',bpy.app.version_string,'ROOTS',report['roots'],'MESHES',len(objects))
print(json.dumps(report['objects'][:8]))
