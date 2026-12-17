"""Non-interactive edit using Capture & Promote sidecars; originals stay untouched."""
import json, subprocess, sys, wave, math, array, random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Artifacts/Marketing/2026-12-16'
OUT.mkdir(parents=True, exist_ok=True)
CFG = json.loads((ROOT/'Tools/gta-shorts-bot/config.json').read_text())
FF = CFG['ffmpeg']
BASE = Path.home()/'AppData/LocalLow/DefaultCompany/multiplayer_game/VideoRecordings'
SOURCES = sorted(BASE.glob('*/Gameplay.mp4'))[-2:]
FONT = ROOT/'Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic.ttf'

def run(args):
    subprocess.run([FF, '-hide_banner', '-loglevel', 'error', '-nostdin', '-y', *map(str,args)], check=True)

def review():
    times = [[148,150,152,154,156,158,255,258,261,280,283,286],
             [123,125,127,138,140,142,152,154,156,247,249,251]]
    for n, (src, stamps) in enumerate(zip(SOURCES,times)):
        sheet = Image.new('RGB',(1280, 4*204),(20,41,54))
        d = ImageDraw.Draw(sheet)
        for k,t in enumerate(stamps):
            p=OUT/f'preview-{n}-{t}.jpg'
            run(['-ss',t,'-i',src,'-frames:v',1,'-vf','scale=426:180:force_original_aspect_ratio=decrease,pad=426:180:(ow-iw)/2:(oh-ih)/2',p])
            x,y=(k%3)*426,(k//3)*204
            sheet.paste(Image.open(p),(x,y))
            d.text((x+8,y+181),f'CLIP {n+1} / {t}s',font=ImageFont.truetype(str(FONT),18),fill='#FFF3D8')
        sheet.save(OUT/f'detail-{n+1}.jpg')
    print(OUT, flush=True)

def overlay(path, headline, sub):
    im=Image.new('RGBA',(1920,1080))
    d=ImageDraw.Draw(im)
    # Quiet backing keeps lettering readable against moving gameplay.
    d.rounded_rectangle((500,48,1420,202),radius=24,fill=(20,41,54,240))
    d.rounded_rectangle((500,48,510,202),radius=5,fill='#FFBF47')
    d.text((960,63),headline,anchor='mt',font=ImageFont.truetype(str(FONT),66),fill='#FFF3D8')
    d.text((960,143),sub,anchor='mt',font=ImageFont.truetype(str(FONT),27),fill='#59DCFF')
    im.save(path)

def score(duration):
    # Original, deterministic electronic rhythm; no third-party music.
    rate=48000
    rng=random.Random(11)
    notes=[55,55,65.406,49]
    data=array.array('h')
    for i in range(int(duration*rate)):
        t=i/rate; beat=t%0.5; eighth=t%0.25
        kick=math.sin(2*math.pi*(48*beat+8*(1-math.exp(-35*beat))))*math.exp(-22*beat)
        snare=(rng.random()*2-1)*math.exp(-38*beat) if int(t*2)%2 else 0
        hat=(rng.random()*2-1)*math.exp(-100*eighth)*0.12
        f=notes[int(t/2)%4]
        bass=(math.sin(2*math.pi*f*t)+0.25*math.sin(2*math.pi*f*2*t))*math.exp(-5*eighth)*0.26
        fade=min(1,t/0.15,max(0,(duration-t)/1.2))
        v=math.tanh((kick*.65+snare*.23+hat+bass)*.8)*fade
        data.append(int(v*19000))
    p=OUT/'original-electro-score.wav'
    with wave.open(str(p),'wb') as w:
        w.setparams((1,2,rate,0,'NONE','not compressed')); w.writeframes(data.tobytes())
    return p

def build():
    # Source windows chosen after visual review, with sidecar markers as anchors.
    cuts=[(1,153.6,3.0,'SHIFT HAPPENS.','ACTUAL COUCH GUYS GAMEPLAY'),
          (0,76.5,4.0,'MEET THE CREW.','SMALL ROBOTS. BIG SHIFT.'),
          (0,257,4.0,'GRAB A RIDE.','TAKE THE SCENIC ROUTE.'),
          (1,119,5.0,'DELIVER THE COUCH.','WHAT COULD POSSIBLY GO WRONG?'),
          (0,150.5,3.5,'EXPECT COMPANY.','PERSONAL SPACE IS OPTIONAL.'),
          (1,124.5,3.0,'BRING THE CHAOS.','ROCKETS INCLUDED.'),
          (1,138.5,3.0,'', ''),
          (0,279,2.5,'', ''),
          (1,152.5,4.0,'', '')]
    manifest=[]
    for k,(src,start,duration,title,sub) in enumerate(cuts):
        dest=OUT/f'cut-{k:02}.mp4'
        ov=OUT/f'title-{k:02}.png'
        overlay(ov,title,sub)
        # Preserve the complete native 16:9 recording, including the HUD.
        vf='[0:v]setsar=1[base]'
        if title:
            vf+=';[base][1:v]overlay=0:0:enable=\'between(t,0.10,2.8)\'[v]'
        else:
            vf+=';[base]null[v]'
        run(['-ss',start,'-t',duration,'-i',SOURCES[src],'-loop',1,'-i',ov,
             '-filter_complex',vf,'-map','[v]','-map','0:a:0','-t',duration,
             '-af','alimiter=limit=0.9','-c:v','libx264','-preset','fast','-crf',19,'-pix_fmt','yuv420p','-r',30,
             '-c:a','aac','-ar',48000,'-ac',2,'-b:a','192k',dest])
        manifest.append(dict(source=str(SOURCES[src]),start=start,duration=duration,title=title,subtitle=sub))
        print(f'Rendered cut {k+1}/{len(cuts)}',flush=True)
    # Use the actual authored logo without reconstructing its lettering.
    end=Image.new('RGB',(1920,1080),'#100807')
    logo=Image.open(ROOT/'Assets/_Project/Concepts/logo.png').convert('RGB')
    logo.thumbnail((1160,774),Image.Resampling.LANCZOS)
    end.paste(logo,((1920-logo.width)//2,50))
    d=ImageDraw.Draw(end)
    d.text((960,875),'CLOCK IN. CAUSE CHAOS.',anchor='mt',font=ImageFont.truetype(str(FONT),70),fill='#FFF3D8')
    d.rounded_rectangle((760,980,1160,986),radius=3,fill='#FFBF47')
    end.save(OUT/'end-card.png')
    run(['-loop',1,'-i',OUT/'end-card.png','-f','lavfi','-i','anullsrc=r=48000:cl=stereo','-t',4,
         '-vf','fade=t=in:st=0:d=0.25,fade=t=out:st=3.5:d=0.5',
         '-c:v','libx264','-preset','fast','-crf',19,'-pix_fmt','yuv420p','-r',30,'-c:a','aac',OUT/'end.mp4'])
    files=[OUT/f'cut-{k:02}.mp4' for k in range(len(cuts))]+[OUT/'end.mp4']
    (OUT/'concat.txt').write_text('\n'.join("file '"+p.name+"'" for p in files))
    duration=sum(c[2] for c in cuts)+4
    music=score(duration)
    output=OUT/'CouchGuys-ShiftHappens-1080p.mp4'
    run(['-f','concat','-safe',1,'-i',OUT/'concat.txt','-i',music,
         '-filter_complex','[0:a]volume=0.9[g];[1:a]volume=0.38[m];[g][m]amix=inputs=2:duration=first:normalize=0,alimiter=limit=0.93,afade=t=out:st='+str(duration-1)+':d=1[a]',
         '-map','0:v','-map','[a]','-c:v','copy','-c:a','aac','-b:a','192k','-movflags','+faststart',output])
    (OUT/'edit-decision-list.json').write_text(json.dumps(dict(name='Shift Happens',plugin='Capture & Promote',cuts=manifest,durationSeconds=duration,music='Original procedural electronic rhythm',sourceTiming='seconds from video start; Capture & Promote sidecars'),indent=2))
    print(output,flush=True)

def check():
    output=OUT/'CouchGuys-ShiftHappens-1080p.mp4'
    info=subprocess.check_output([CFG['ffprobe'],'-v','error','-show_entries','format=duration,size:stream=codec_name,width,height,r_frame_rate','-of','json',str(output)],text=True)
    (OUT/'export-metadata.json').write_text(info)
    run(['-xerror','-i',output,'-f','null','-'])
    sheet=Image.new('RGB',(1440,900),'#142936')
    d=ImageDraw.Draw(sheet)
    for k,t in enumerate([1,4,8,13,18,22,25,30,34]):
        p=OUT/f'final-{t}.jpg'
        run(['-ss',t,'-i',output,'-frames:v',1,'-vf','scale=480:270',p])
        x,y=k%3*480,k//3*300
        sheet.paste(Image.open(p),(x,y))
        d.text((x+8,y+273),f'{t}s',font=ImageFont.truetype(str(FONT),20),fill='#FFF3D8')
    sheet.save(OUT/'final-review.jpg')
    print('Full decode passed. '+info,flush=True)

if __name__=='__main__':
    if '--build' in sys.argv: build()
    elif (OUT/'CouchGuys-ShiftHappens-1080p.mp4').exists(): check()
    else: review()
