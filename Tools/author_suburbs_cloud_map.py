"""Explicit, offline cloud art authoring. No Unity import/play-mode hooks."""
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/_Project/Art/Environment/SuburbsSky'
OUT.mkdir(parents=True, exist_ok=True)
size = 1024
y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size
rng = np.random.default_rng(9216)
coverage = np.zeros_like(x)
shade = np.zeros_like(x)

def smooth(a,b,v):
    t = np.clip((v-a)/(b-a),0,1)
    return t*t*(3-2*t)

# Staggered clusters leave large clean blue openings between soft toy-like puffs.
for row in range(3):
    for col in range(3):
        cx = (col + 0.35 + rng.uniform(-0.13,0.13) + row*0.32)/3 % 1
        cy = (row + 0.45 + rng.uniform(-0.12,0.12))/3
        width = rng.uniform(0.075,0.105)
        height = rng.uniform(0.045,0.065)
        dx = (x-cx+0.5)%1-0.5
        dy = (y-cy+0.5)%1-0.5
        distance = np.sqrt((dx/width)**2 + (dy/(height*0.62))**2)-1
        for px,py,sx,sy in [(-.58,.15,.43,.75),(-.16,.48,.48,1.0),(.29,.32,.46,.88),(.62,.04,.34,.58)]:
            px += rng.uniform(-0.07,0.07)
            py += rng.uniform(-0.10,0.15)
            sx *= rng.uniform(0.9,1.1)
            sy *= rng.uniform(0.9,1.1)
            lobe = np.sqrt(((dx-px*width)/(sx*width))**2 + ((dy-py*height)/(sy*height))**2)-1
            distance = np.minimum(distance,lobe)
        mask = 1-smooth(-0.022,0.022,distance)
        # Broad two-tone underside plus a narrow rounded lower lip, baked once.
        shadow = 0.63*(1-smooth(-.1,.42,dy/height))
        lip = (1-smooth(-.62,-.38,dy/height))*0.25
        local_shade = np.clip(shadow+lip,0,1)
        replace = mask > coverage
        shade = np.where(replace,local_shade,shade)
        coverage = np.maximum(coverage,mask)

pixels = np.stack([coverage,shade,np.zeros_like(x)],axis=-1)
Image.fromarray(np.uint8(np.clip(pixels,0,1)*255)).save(OUT/'CartoonCloudShapes.png')
print('Authored 1024x1024 repeatable RG cloud art:',OUT/'CartoonCloudShapes.png')
