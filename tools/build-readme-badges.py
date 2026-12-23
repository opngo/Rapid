#!/usr/bin/env python3
"""Local factual README badges. No network counters or unverified build claims."""
from pathlib import Path
from html import escape
root=Path(__file__).resolve().parents[1]
badges=[('version','version','1.6.9','#B0F795','#101810'),('windows','platform','Windows x64','#3B61C4','#FFFFFF'),('dotnet','framework','.NET 10','#7254BE','#FFFFFF'),('license','license','Apache-2.0','#B0F795','#101810'),('source','distribution','source only','#FFD54F','#151408')]
folder=root/'docs/badges';folder.mkdir(parents=True,exist_ok=True)
for name,label,value,color,ink in badges:
    left=round(len(label)*7.2+20);right=round(len(value)*7.2+20);width=left+right;title=escape(label+': '+value)
    svg=f'''<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="26" viewBox="0 0 {width} 26" role="img" aria-label="{title}">
<title>{title}</title><defs><clipPath id="corners"><rect width="{width}" height="26" rx="4" /></clipPath></defs>
<g clip-path="url(#corners)"><path fill="#292F2A" d="M0 0h{width}v26H0z" /><path fill="{color}" d="M{left} 0h{right}v26H{left}z" /></g>
<g font-family="Consolas,DejaVu Sans Mono,monospace" font-size="12" text-anchor="middle"><text x="{left/2}" y="17" fill="#F0F3EE">{escape(label)}</text><text x="{left+right/2}" y="17" fill="{ink}">{escape(value)}</text></g></svg>
'''
    (folder/(name+'.svg')).write_text(svg)
print('Built five local, factual README badges.')
