from pathlib import Path
import re, shutil, json
root=Path(__file__).resolve().parents[1]
stage=root/'Temp/RailgunGameplay'
review=root/'Artifacts/BatTelegraph'
animation=(review/'AnimationValidation.txt').read_text()
gameplay=(stage/'Logs/BaseballBatRobotValidation.txt').read_text()
assert 'FAIL' not in animation and 'FAIL' not in gameplay
assert 'damage-free escape warning' in gameplay and 'Authored strike arc hits at contact' in gameplay
assert not json.loads((review/'HandClearance.json').read_text())['violations'], 'Animated hands must clear the body before installation'
paths=['Assets/_Project/Animations/BaseballBat/Bat_Swing.anim','Assets/_Project/Animations/BaseballBat/Bat_SweepProfile.asset',
       'Assets/_Project/Animations/BaseballBat/Bat_Ready.anim','Assets/_Project/Prefabs/Enemies/BaseballBat_Robot.prefab']
for path in (stage/'Assets/_Project/Animations').rglob('Bat_Swing.anim'):
    relative=path.relative_to(stage).as_posix()
    if relative not in paths and relative in animation and 'm_StopTime: 1.15' in path.read_text():paths.append(relative)
def guid(path):return re.search(r'^guid: (\w+)',path.read_text(),re.M)[1]
for relative in paths:
    src=stage/relative;dst=root/relative
    source_meta=Path(str(src)+'.meta');dest_meta=Path(str(dst)+'.meta')
    if dest_meta.exists():assert guid(source_meta)==guid(dest_meta),relative
    shutil.copy2(src,dst)
    if not dest_meta.exists():shutil.copy2(source_meta,dest_meta)
# Change only the new reference; preserve Inspector damage/knockback/reach tuning.
assets=root/'Assets/_Project/Resources/Weapons/BaseballBatAssets.asset'
text=assets.read_text()
reference=f'  m_sweepProfile: {{fileID: 11400000, guid: {guid(root/(paths[1]+".meta"))}, type: 2}}'
if re.search(r'^  m_sweepProfile:.*$',text,re.M):text=re.sub(r'^  m_sweepProfile:.*$',reference,text,flags=re.M)
else:text=re.sub(r'(^  m_pickupPrefab:.*$)',r'\1\n'+reference,text,count=1,flags=re.M)
assets.write_text(text,newline='\n')
shutil.copy2(stage/'Logs/BaseballBatRobotValidation.txt',review/'GameplayValidation.txt')
print('Installed animation-only assets with original GUIDs:',*paths,sep='\n')
