# Installer artwork

- `sidebar-art.png`: AI-generated editable source background, without typography.
- `sidebar.bmp`: 164 × 314 RGB/24-bit NSIS welcome/finish artwork.
- `header.bmp`: 150 × 57 RGB/24-bit header artwork.
- `sidebar-preview.png`: 4× artwork preview; not a screenshot of the installer.

Regenerate from the repository root using `python tools/build-installer-art.py`.
Dependencies: Pillow, fonttools and brotli (`python -m pip install pillow fonttools brotli`). The script reads the existing local Departure Mono WOFF2 font; its MIT license is retained under `website/assets/fonts/DepartureMono-LICENSE.txt`. No network is used by the regeneration script. Replace the background PNG to customize the art; rerun the script to rebuild BMP resources.

NSIS loads the BMPs directly at compile time, so Python dependencies are not required for the normal Windows installer build. Welcome/finish art fits the native control dimensions; actual Windows DPI and contrast acceptance remains required.
