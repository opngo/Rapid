#!/usr/bin/env python3
"""Prepare deterministic 24-bit NSIS artwork from the editable PNG; no network required."""
from pathlib import Path
from io import BytesIO
from PIL import Image, ImageOps, ImageDraw, ImageFont
from fontTools.ttLib import TTFont
root = Path(__file__).resolve().parents[1]
assets = root / 'installer/assets'
font = TTFont(root / 'website/assets/fonts/DepartureMono-Regular.woff2')
font.flavor = None
raw = BytesIO(); font.save(raw)
def face(size): return ImageFont.truetype(BytesIO(raw.getvalue()), size)
scale = 4
image = ImageOps.fit(Image.open(assets / 'sidebar-art.png').convert('RGB'), (164*scale, 314*scale), method=Image.Resampling.LANCZOS)
draw = ImageDraw.Draw(image)
# Dark top gradient provides quiet space for local typography, not baked-in AI text.
shade = Image.new('RGBA', image.size)
sd = ImageDraw.Draw(shade)
for y in range(150*scale): sd.line((0,y,image.width,y), fill=(7,12,9,int(205*max(0,1-y/(150*scale)))))
image = Image.alpha_composite(image.convert('RGBA'), shade)
draw = ImageDraw.Draw(image)
logo = Image.open(root / 'Rapid.App/Assets/rapid-icon.png').convert('RGBA')
logo = logo.resize((28*scale,28*scale),Image.Resampling.LANCZOS)
image.alpha_composite(logo,(16*scale,23*scale))
draw = ImageDraw.Draw(image)
draw.text((53*scale,25*scale),'rapid',font=face(23*scale),fill='#b0f795')
draw.text((17*scale,61*scale),'less waiting.',font=face(7*scale),fill='#dce7dd')
draw.text((17*scale,73*scale),'more flow.',font=face(7*scale),fill='#dce7dd')
draw.text((17*scale,287*scale),'by opngo',font=face(7*scale),fill='#b0c2b4')
image.convert('RGB').resize((164,314),Image.Resampling.LANCZOS).save(assets/'sidebar.bmp')
image.convert('RGB').save(assets/'sidebar-preview.png')
header=Image.new('RGB',(150*scale,57*scale),'#0b100d')
header.paste(logo,(8*scale,14*scale),logo);d=ImageDraw.Draw(header)
d.text((44*scale,17*scale),'rapid',font=face(21*scale),fill='#b0f795')
header.resize((150,57),Image.Resampling.LANCZOS).save(assets/'header.bmp')
print('Prepared sidebar.bmp 164x314 and header.bmp 150x57, RGB 24-bit; sidebar-preview.png 4x')
