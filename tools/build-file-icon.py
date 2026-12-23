#!/usr/bin/env python3
"""Build Explorer artwork from supplied image without changing the app logo."""
from pathlib import Path
from PIL import Image
r=Path(__file__).resolve().parents[1]
p=r/'Rapid.App/Assets/FileTypes'
im=Image.open(p/'source.png').convert('RGBA')
# Preserve the supplied black background and its enclosed negative spaces.
box=im.convert('RGB').point(lambda v: 255 if v > 12 else 0).getbbox()
if box: im=im.crop(box)
canvas=Image.new('RGBA',(256,256),(0,0,0,0))
im.thumbnail((232,232),Image.Resampling.LANCZOS)
canvas.alpha_composite(im,((256-im.width)//2,(256-im.height)//2))
canvas.save(p/'rapid-file.ico',sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
canvas.save(p/'rapid-file.png')
print('Built 7-resolution file icon; original retained.')
