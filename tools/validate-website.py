#!/usr/bin/env python3
"""Validate the static editorial site; optionally pass --url for browser checks."""
from pathlib import Path
from html.parser import HTMLParser
import argparse, os, subprocess
root = Path(__file__).resolve().parents[1] / 'website'
class Page(HTMLParser):
    def __init__(self):
        super().__init__(); self.ids=[]; self.links=[]
    def handle_starttag(self, tag, attrs):
        a=dict(attrs)
        if 'id' in a: self.ids.append(a['id'])
        for key in ('href','src'):
            if key in a: self.links.append(a[key])
html=(root/'index.html').read_text(); page=Page(); page.feed(html)
assert len(page.ids)==len(set(page.ids))
for link in page.links:
    if link.startswith('#'): assert link[1:] in page.ids, link
    elif not link.startswith(('http:','https:','data:')): assert (root/link).is_file(),link
for script in ('app.js','shader.js'): subprocess.run(['node','--check',str(root/script)],check=True)
for text in ('1.6.9','Physical disk read/write rates are not instrumented','data-chapter','feature-ledger','cursor-lens','prefers-reduced-motion'):
    assert text in html+(root/'style.css').read_text(),text
for obsolete in ('download-machine','app-preview','data-density','data-window','motion-toggle','Scroll to discover'):
    assert obsolete not in html,obsolete
assert (root/'assets/fonts/DepartureMono-Regular.woff2').is_file()
assert (root/'assets/fonts/DepartureMono-LICENSE.txt').is_file()
print('PASS: anchors, assets, syntax, editorial features, honest limitations, no mock controls')
parser=argparse.ArgumentParser();parser.add_argument('--url');args=parser.parse_args()
if args.url:
    from playwright.sync_api import sync_playwright
    with sync_playwright() as p:
        launch=dict(headless=True,args=['--no-sandbox','--enable-unsafe-swiftshader','--use-gl=angle','--use-angle=swiftshader'])
        if os.environ.get('RAPID_CHROMIUM_EXECUTABLE'): launch['executable_path']=os.environ['RAPID_CHROMIUM_EXECUTABLE']
        browser=p.chromium.launch(**launch)
        tab=browser.new_page(viewport={'width':1440,'height':900},reduced_motion='reduce')
        errors=[];tab.on('pageerror',lambda error:errors.append(str(error)))
        assert tab.goto(args.url,wait_until='networkidle').ok
        tab.evaluate('document.fonts.ready'); assert tab.evaluate("document.fonts.check('14px Departure')")
        assert not tab.locator('body').evaluate("e=>e.classList.contains('cursor-lens')")
        summary=tab.locator('.capability summary').first
        summary.focus();tab.keyboard.press('Enter');assert summary.evaluate('e=>e.parentElement.open')
        tab.keyboard.press('Enter');assert not summary.evaluate('e=>e.parentElement.open')
        for width in (320,360,390,600,768,1100,1440,1920):
            tab.set_viewport_size({'width':width,'height':900})
            assert tab.evaluate('document.documentElement.scrollWidth<=innerWidth+1'),f'Overflow at {width}'
            for target in ('#transfers','#browser','#workspace','#tools','#roadmap','#build'):
                tab.locator(target).evaluate("e=>e.scrollIntoView({block:'start',behavior:'instant'})");tab.wait_for_timeout(40)
                assert tab.locator(target).is_visible()
        tab.locator('[data-lab-filter="planned"]').click()
        assert tab.locator('.lab-feature:visible').count()==5
        assert tab.locator('.lab-feature[data-status="experimental"]:visible').count()==0
        tab.locator('[data-lab-filter="experimental"]').click()
        assert tab.locator('.lab-feature:visible').count()==4
        tab.locator('[data-lab-filter="all"]').click()
        assert tab.locator('.lab-feature:visible').count()==9
        for width in (320,390,768,1440):
            tab.set_viewport_size({'width':width,'height':900})
            clipped=tab.locator('h2 .title-word,h3 .title-word').evaluate_all("els=>els.filter(e=>!e.closest('[hidden]')).filter(e=>{const r=e.getBoundingClientRect();return r.right>innerWidth+1||r.left<0}).map(e=>e.textContent)")
            assert not clipped, f'Clipped words at {width}: {clipped}'
        tab.set_viewport_size({'width':1440,'height':900})
        tab.evaluate("document.documentElement.style.scrollBehavior='auto';scrollTo(0,0)");tab.wait_for_timeout(200)
        tab.evaluate("if(window.RapidWater){const pause=window.RapidWater.setPaused;pause(true);window.RapidWater.setPaused=()=>pause(true)}")
        tab.emulate_media(reduced_motion='no-preference');tab.wait_for_timeout(1200)
        title=tab.locator('h1 .pixel-letter').first;box=title.bounding_box();tab.mouse.move(box['x']+box['width']/2,box['y']+box['height']/2);tab.wait_for_timeout(150)
        tab.wait_for_function("document.querySelector('h1 .pixel-letter').style.getPropertyValue('--lens-blur')==='0.00px'",timeout=10000)
        tab.locator('#workspace').evaluate("e=>e.scrollIntoView({block:'start',behavior:'instant'})");tab.wait_for_timeout(400)
        assert tab.locator('.feature-index a[aria-current]').get_attribute('href')=='#workspace'
        tab.evaluate("document.querySelector('#water').dispatchEvent(new Event('webglcontextlost',{cancelable:true}))")
        tab.evaluate("document.querySelector('#water').dispatchEvent(new Event('webglcontextrestored'))")
        tab.wait_for_timeout(300)
        shots=Path('/home/user/.cache/site-editorial');shots.mkdir(parents=True,exist_ok=True)
        tab.emulate_media(reduced_motion='reduce');tab.locator('#roadmap').scroll_into_view_if_needed();tab.screenshot(path=str(shots/'desktop.png'))
        tab.set_viewport_size({'width':390,'height':844});tab.locator('.lab-feature-wide').scroll_into_view_if_needed();tab.screenshot(path=str(shots/'mobile.png'))
        assert not errors,errors
        browser.close()
        print('PASS: eight widths, roadmap filtering, no overflow, keyboard details, chapter tracking, title lens, reduced motion, context recovery, no page errors')
