from pathlib import Path
from PIL import Image,ImageOps,ImageDraw,ImageFont
ROOT=Path(__file__).resolve().parents[1];REV=ROOT/'Artifacts/Railgun'
ref=ROOT/'.codex-attachments/2cab04f2-3c85-4a89-ac1b-9b986d69c443/b1c1f333-811d-45e5-9474-b52d07daaa79/1000015824.png'
try:font=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',25);small=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',19)
except:font=small=ImageFont.load_default()
def tile(im,size):return ImageOps.contain(im.convert('RGB'),size,Image.Resampling.LANCZOS)
for p in range(1,9):
    board=Image.new('RGB',(1600,1330),'#171e31');d=ImageDraw.Draw(board);d.text((28,18),f'GNOME RAILGUN / VARIANT 1     |     PASS {p:02d}',font=font,fill='white')
    for i,name in enumerate(['Front','Side','Rear','ThreeQuarter']):
        x=(i%2)*800;y=65+(i//2)*630
        im=tile(Image.open(REV/f'Pass{p:02d}'/(name+'.png')),(790,585));board.paste(im,(x+(800-im.width)//2,y))
        d.text((x+25,y+590),name.replace('ThreeQuarter','THREE-QUARTER').upper(),font=small,fill='#ffcc66')
    board.save(REV/f'Pass{p:02d}'/'FourViews.jpg',quality=94)
board=Image.new('RGB',(1800,1220),'#171e31');d=ImageDraw.Draw(board)
d.text((25,18),'GNOME RAILGUN / VARIANT 1     |     REFERENCE COMPARISON',font=font,fill='white')
concept=Image.open(ref).convert('RGB');hero=Image.open(REV/'Pass08/ThreeQuarter.png')
for im,x,label in [(concept.crop((20,120,780,665)),0,'SUPPLIED CONCEPT'),(hero,900,'FINAL MODEL / THREE-QUARTER')]:
    t=tile(im,(890,660));board.paste(t,(x+(900-t.width)//2,65+(660-t.height)//2));d.text((x+24,730),label,font=small,fill='#ffcc66')
for im,x,label in [(concept.crop((793,150,1245,345)),0,'REFERENCE / SIDE'),(Image.open(REV/'Pass08/Side.png'),900,'FINAL MODEL / SIDE')]:
    t=tile(im,(860,380));board.paste(t,(x+(900-t.width)//2,780+(380-t.height)//2));d.text((x+24,1180),label,font=small,fill='#ffcc66')
board.save(REV/'ReferenceComparison.jpg',quality=95)
print(REV/'ReferenceComparison.jpg')
