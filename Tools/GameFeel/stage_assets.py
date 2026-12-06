from pathlib import Path
import uuid,json,shutil,random,math,wave,struct
ROOT=Path.cwd();STAGE=ROOT/'Temp/GameFeelAuthoring'
for d in ['Assets/Editor','Packages','ProjectSettings']:(STAGE/d).mkdir(parents=True,exist_ok=True)
packages={}
for manifest in (ROOT/'Library/PackageCache').glob('*/package.json'):
 info=json.loads(manifest.read_text(encoding='utf-8-sig'));packages[info['name']]=(manifest.parent,info)
deps={};pending=['com.unity.ugui','com.unity.render-pipelines.universal','com.unity.modules.audio','com.unity.modules.particlesystem','com.unity.modules.imageconversion','com.unity.modules.physics','com.unity.modules.ui','com.unity.modules.imgui']
while pending:
 name=pending.pop()
 if name in deps:continue
 if name in packages:
  folder,info=packages[name];deps[name]='file:'+folder.as_posix();pending.extend(info.get('dependencies',{}))
 else:deps[name]='1.0.0'
(STAGE/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
shutil.copy2(ROOT/'ProjectSettings/ProjectVersion.txt',STAGE/'ProjectSettings/ProjectVersion.txt')
for p in (ROOT/'Assets/_Project/Scripts/Feedback').glob('*.cs'):
 meta=Path(str(p)+'.meta')
 if not meta.exists():meta.write_text(f'fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n')
 if p.stem=='PlayerGameFeel':continue
 target=STAGE/p.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,target);shutil.copy2(meta,Path(str(target)+'.meta'))
# Reproducible original sound assets. No runtime synthesis or external audio dependencies.
audio=STAGE/'Assets/_Project/Audio/GameFeel';audio.mkdir(parents=True,exist_ok=True)
rng=random.Random(7301);rate=44100
for name,duration in [('DamageImpact',.18),('Landing',.22),('MetalCrash',.6),('CashTick',.065),('CashComplete',.45),('DrivingWind',4)]:
 values=[];filtered=0
 for i in range(int(rate*duration)):
  t=i/rate;noise=rng.uniform(-1,1);filtered+=.035*(noise-filtered)
  if name=='DrivingWind':
   # Zero value and slope at the seam, with a broad plateau to avoid obvious pumping.
   env=min(1,t/.15,(duration-t)/.15);env=env*env*(3-2*env)
   v=(filtered*2.8+noise*.035)*env*.65
  elif name=='CashTick':v=math.sin(2*math.pi*1450*t)*math.exp(-t*85)*.28
  elif name=='CashComplete':
   v=sum(math.sin(2*math.pi*f*t)*math.exp(-max(0,t-k*.055)*12)*(t>=k*.055) for k,f in enumerate([880,1108.73,1318.51]))*.15*min(1,t/.006)
  elif name=='MetalCrash':
   v=(noise*.38+sum(math.sin(2*math.pi*f*t)*.13 for f in [93,231,487,793]))*math.exp(-t*8)*min(1,t/.002)
  else:
   v=(math.sin(2*math.pi*(105*t-75*t*t))*.6+noise*.22)*math.exp(-t*(24 if name=='DamageImpact' else 20))*min(1,t/.003)
  values.append(max(-1,min(1,v)))
 with wave.open(str(audio/(name+'.wav')),'wb') as w:
  w.setnchannels(1);w.setsampwidth(2);w.setframerate(rate);w.writeframes(struct.pack('<'+'h'*len(values),*(round(v*32767) for v in values)))
shutil.copy2(ROOT/'Tools/Unity/AuthorGameFeel.cs',STAGE/'Assets/Editor/AuthorGameFeel.cs')
print(STAGE)
