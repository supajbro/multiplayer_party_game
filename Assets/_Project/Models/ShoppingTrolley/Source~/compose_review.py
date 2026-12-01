from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
OUT=Path(__file__).resolve().parents[1]/'Renders'
font=ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf',28)
small=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',20)
canvas=Image.new('RGB',(1600,1730),(26,34,47));d=ImageDraw.Draw(canvas)
d.text((35,25),'COUCH GUYS  /  SHOPPING TROLLEY',font=font,fill=(245,247,251))
d.text((35,65),'Final model turnaround',font=small,fill=(190,202,219))
for i,(file,label) in enumerate([('01_ThreeQuarter.png','THREE-QUARTER'),('02_Front.png','FRONT'),('03_Rear.png','REAR'),('04_Side.png','SIDE')]):
 x=(i%2)*800;y=110+(i//2)*810
 im=Image.open(OUT/file).convert('RGB').resize((780,780),Image.Resampling.LANCZOS);canvas.paste(im,(x+10,y));d.text((x+30,y+18),label,font=small,fill=(245,247,251))
canvas.save(OUT/'00_Turnaround.png')
