from pathlib import Path
from PIL import Image, ImageDraw
root=Path(__file__).resolve().parents[1]
output=root/'Artifacts/BatTelegraph'
frames=[]
for path in sorted((output/'Frames').glob('*.png')):
    image=Image.open(path).convert('RGB')
    index=int(path.stem);time=min(index/30,1.15)
    label='WIND-UP' if time<.32 else 'WARNING - NO DAMAGE' if time<.60 else 'STRIKE' if time<=.76 else 'FOLLOW-THROUGH / RECOVERY'
    ImageDraw.Draw(image).text((18,18),f'{label}   {time:.2f}s',fill='white')
    frames.append(image)
frames[0].save(output/'BatTelegraph.gif',save_all=True,append_images=frames[1:],duration=[120]+[33]*34+[350],loop=0)
sheet=Image.new('RGB',(1200,720),(25,30,40));draw=ImageDraw.Draw(sheet)
for row,actor in enumerate(('Player','Enemy')):
    for col,pose in enumerate(('Windup','Warning','Strike','FollowThrough')):
        image=Image.open(output/f'{actor}_{pose}.png').convert('RGB');image.thumbnail((300,330))
        sheet.paste(image,(col*300+(300-image.width)//2,row*360+25))
        draw.text((col*300+12,row*360+7),f'{actor}: {pose}',fill='white')
sheet.save(output/'UnityPoseReview.png')
clearance=Image.new('RGB',(1200,720),(25,30,40));draw=ImageDraw.Draw(clearance)
for row,actor in enumerate(('Player','Enemy')):
    for col,pose in enumerate(('Ready','EarlyTransition','Warning','Recovered')):
        image=Image.open(output/f'{actor}_{pose}.png').convert('RGB');image.thumbnail((300,330))
        clearance.paste(image,(col*300+(300-image.width)//2,row*360+25))
        draw.text((col*300+12,row*360+7),f'{actor}: {pose}',fill='white')
clearance.save(output/'UnityHandClearanceReview.png')
print(output/'BatTelegraph.gif')
