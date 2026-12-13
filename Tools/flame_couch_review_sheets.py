from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import json
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'Assets/_Project/Models/FlameCouch';R=OUT/'Review'
font=ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf',30);small=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',22)
counts=json.loads((OUT/'GeometryReport.json').read_text())['triangles']
def sheet(name,title,cells):
 canvas=Image.new('RGB',(2000,1580),(15,22,39));d=ImageDraw.Draw(canvas);d.text((34,22),title,font=font,fill=(255,194,66))
 for i,(file,label) in enumerate(cells):
  x=20+(i%2)*1000;y=90+(i//2)*740
  im=Image.open(R/(file+'.png')).convert('RGB');im.thumbnail((960,680));canvas.paste(im,(x+(960-im.width)//2,y))
  d.text((x+15,y+685),label,font=small,fill=(227,241,255))
 canvas.save(R/(name+'.png'))
sheet('FinalViews','FLAME COUCH  /  FINAL MODEL VIEWS',[('Pass05_Perspective','Perspective'),('Front','Front  /  four seating positions'),('Rear','Rear  /  four exhausts'),('Side','Side  /  floating chassis')])
sheet('LODComparison','FLAME COUCH  /  MATCHED CAMERA LOD COMPARISON',[(f'LOD{i}',f'LOD{i}  |  {n:,} triangles  |  {n/counts[0]:.1%} of LOD0') for i,n in enumerate(counts)])
sheet('Iterations','FLAME COUCH  /  RENDERED VISUAL ITERATIONS',[('Pass01_Perspective','01  /  silhouette and material baseline'),('Pass02_Perspective','02  /  softer upholstery and richer red'),('Pass03_Perspective','03  /  robot clearance and graphic fitting'),('Pass05_Perspective','05  /  corrected piping, decals and LOD budget')])
