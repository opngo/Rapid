"""Build transparent metallic-logo icons from the preserved original (Pillow required).

Preserve authored transparency when present. For older fully opaque supplied
artwork, remove its flat RGB(20,20,20) matte with a soft luminance transition.
Always retain the exact uploaded bytes separately as rapid-icon-source.png.
"""
from pathlib import Path
from PIL import Image, ImageOps, ImageFilter

root = Path(__file__).resolve().parents[1]
assets = root / 'Rapid.App/Assets'
source = Image.open(assets / 'rapid-icon-source.png').convert('RGBA')
# The original stays byte-for-byte unchanged. Never re-key supplied transparent
# artwork: doing so would erase intentional dark metal shading and authored edges.
if source.getchannel('A').getextrema() == (255, 255):
    luminance = ImageOps.grayscale(source)
    def matte(value):
        t = max(0, min(1, (value - 20) / 18))
        return round(255 * t * t * (3 - 2 * t))
    mask = luminance.point([matte(value) for value in range(256)])
    source.putalpha(mask)
source.save(assets / 'rapid-icon-transparent.png', optimize=True)
box = source.getbbox()
if not box:
    raise ValueError('No artwork found')
art = source.crop(box)
# A 2% optical inset, rather than the previous 4.7% per side. This increases
# usable taskbar area without clipping the source or changing OS taskbar size.
master = Image.new('RGBA', (1024, 1024))
art.thumbnail((984, 984), Image.Resampling.LANCZOS)
master.alpha_composite(art, ((1024 - art.width) // 2, (1024 - art.height) // 2))

def raster(size):
    image = master.resize((size, size), Image.Resampling.LANCZOS)
    if size <= 64:
        alpha = image.getchannel('A')
        image = image.convert('RGB').filter(ImageFilter.UnsharpMask(radius=.45, percent=65, threshold=2)).convert('RGBA')
        image.putalpha(alpha)
    return image

master.save(assets / 'rapid-icon.png', optimize=True)
sizes = [16, 20, 24, 28, 32, 40, 48, 64, 72, 96, 128, 192, 256]
frames = [raster(size) for size in sizes]
# Supply individually prepared native rasters, not repeated downscales from 256px.
frames[-1].save(assets / 'rapid.ico', sizes=[(s, s) for s in sizes], append_images=frames[:-1])
master.save(root / 'website/assets/rapid-icon.png', optimize=True)
for browser in ('chromium', 'firefox'):
    for path in (root / 'extensions' / browser).glob('icon*.png'):
        digits = ''.join(c for c in path.stem if c.isdigit())
        if not digits:
            continue
        image = raster(int(digits))
        if '-off' in path.stem:
            alpha = image.getchannel('A')
            image = ImageOps.grayscale(image).convert('RGBA')
            image.putalpha(alpha)
        image.save(path, optimize=True)
print('Built transparent 1024px master, preserving authored alpha (legacy opaque matte removal only when needed), 13 native ICO rasters and website/extension assets.')
