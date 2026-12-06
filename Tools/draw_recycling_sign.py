"""Production signage artwork; antialiased vector paths rasterised to 2048px textures."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import math, sys

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Assets/_Project/Art/Environment/Depot02/RecyclingSign'
OUT.mkdir(parents=True,exist_ok=True)
PASS=int(sys.argv[1]) if len(sys.argv)>1 else 1
FONT=ROOT/'Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-ExtraBold.ttf'
NAVY=(15,35,49); WHITE=(249,249,233); YELLOW=(255,190,18); CYAN=(28,230,239); GREEN=(163,244,28)
S=2
def font(size):return ImageFont.truetype(str(FONT),round(size*S))
def make(w,h):
    im=Image.new('RGB',(w*S,h*S),NAVY)
    pix=im.load()
    for y in range(h*S):
        t=y/(h*S);c=tuple(int(v*(1.09-.16*t)) for v in NAVY)
        ImageDraw.Draw(im).line((0,y,w*S,y),fill=c)
    return im,ImageDraw.Draw(im)
def box(d,b,fill,r=0,outline=None,width=1):d.rounded_rectangle(tuple(round(v*S) for v in b),r*S,fill=fill,outline=outline,width=width*S)
def poly(d,p,c):d.polygon([(round(x*S),round(y*S)) for x,y in p],fill=c)
def line(d,p,c,width):
    coords=[(round(x*S),round(y*S)) for x,y in p];d.line(coords,fill=c,width=round(width*S),joint='curve')
    rr=width*S/2
    for x,y in [coords[0],coords[-1]]:d.ellipse((x-rr,y-rr,x+rr,y+rr),fill=c)
def text(d,txt,center,size,color,maxwidth=None):
    f=font(size)
    if maxwidth:
        while d.textbbox((0,0),txt,font=f)[2]>maxwidth*S:size-=1;f=font(size)
    b=d.textbbox((0,0),txt,font=f);x=center[0]*S-(b[2]-b[0])/2-b[0];y=center[1]*S-(b[3]-b[1])/2-b[1]
    d.text((round(x),round(y)),txt,font=f,fill=color)
def recycle(d,center,size):
    f=ImageFont.truetype('C:/Windows/Fonts/seguisym.ttf',round(size*S));b=d.textbbox((0,0),'♻',font=f)
    d.text((round(center[0]*S-(b[2]-b[0])/2-b[0]),round(center[1]*S-(b[3]-b[1])/2-b[1])),'♻',font=f,fill=GREEN)
def bezier(p0,p1,p2,p3):
    return [tuple((1-t)**3*p0[j]+3*(1-t)**2*t*p1[j]+3*(1-t)*t*t*p2[j]+t**3*p3[j] for j in [0,1]) for t in [i/160 for i in range(161)]]

im,d=make(1600,1700)
text(d,'TOSS',(800,205),280 if PASS>=2 else 224,WHITE)
box(d,(165,360,1435,630),YELLOW,48)
text(d,'WEAPONS',(800,491),255,NAVY,1170)
text(d,'TO RECYCLE',(800,762),218 if PASS>=2 else 188,WHITE,1350)
# Clean, closed weapon silhouette with a continuous outline, canted upwards.
weapon=[(-365,-95),(105,-95),(105,-145),(185,-145),(185,-95),(285,-95),(285,-150),(330,-150),(330,-45),(372,-45),(372,35),(195,35),(165,100),(62,100),(43,36),(-50,36),(-97,238),(-224,238),(-198,36),(-365,36)]
angle=-.48
def wp(p):
    scale=.82 if PASS>=2 else 1
    return (500+scale*(p[0]*math.cos(angle)-p[1]*math.sin(angle)),1190+scale*(p[0]*math.sin(angle)+p[1]*math.cos(angle)))
weapon=[wp(p) for p in weapon];poly(d,weapon,NAVY);line(d,weapon+[weapon[0]],WHITE,28)
line(d,[wp(p) for p in [(-17,36),(5,110),(62,110)]],WHITE,22)
# Smooth trajectory with a continuous tapered arrowhead.
arc=bezier((885,1015),(1080,975),(1202,1050),(1225,1208));line(d,arc,CYAN,47)
poly(d,[(1150,1170),(1290,1170),(1222,1305)],CYAN)
binpoints=[(990,1354),(1448,1354),(1384,1630),(1052,1630),(990,1354)]
line(d,binpoints,WHITE,24);line(d,[(974,1337),(1464,1337)],WHITE,28)
recycle(d,(1222,1481),270)
if PASS>=3:
    for cx,cy,angles in [(270,1120,[-2.9,-2.15,-1.4]),(1350,1190,[-1.7,-.95,-.2])]:
        for a in angles:line(d,[(cx+math.cos(a)*70,cy+math.sin(a)*70),(cx+math.cos(a)*140,cy+math.sin(a)*140)],YELLOW,26)
else:
    for cx,cy,flip in [(205,1007,-1),(1425,1090,1)]:
        for a in [-.55,0,.55]:
            start=(cx+math.cos(a)*48*flip,cy+math.sin(a)*48)
            end=(cx+math.cos(a)*110*flip,cy+math.sin(a)*110)
            line(d,[start,end],YELLOW,27)
if PASS>=2:
    for x in range(55,900,180):poly(d,[(x,1640),(x+90,1640),(x+40,1690),(x-50,1690)],YELLOW)
im.resize((2048,2048),Image.Resampling.LANCZOS).save(OUT/'WeaponRecycleSign.png')

im,d=make(1600,1600);recycle(d,(800,800),1230)
im.resize((512,512),Image.Resampling.LANCZOS).save(OUT/'RecycleBadge.png')

im=Image.new('RGBA',(3000,2000),(0,0,0,0));d=ImageDraw.Draw(im);S=1
box(d,(3,3,2996,1996),YELLOW,170)
box(d,(62,62,2938,1938),NAVY,128)
poly(d,[(1280,765),(1720,765),(1720,490),(2010,490),(1500,175),(990,490),(1280,490)],GREEN)
text(d,'TOSS HERE',(1500,1165),385,WHITE,2590)
for i in range(4):
    x=760+i*430;poly(d,[(x,1610),(x+250,1610),(x+250,1775),(x,1775)],YELLOW)
im.resize((2048,2048),Image.Resampling.LANCZOS).save(OUT/'TossHereFloor.png')
print('Pass',PASS,'2048x2048 sign and floor artwork:',OUT)
