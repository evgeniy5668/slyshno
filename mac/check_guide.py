from pathlib import Path
from playwright.sync_api import sync_playwright
with sync_playwright() as pw:
    browser=pw.chromium.launch(channel="chrome",headless=True,args=["--mute-audio"])
    page=browser.new_page(offline=True)
    errors=[]
    page.on("pageerror",lambda e: errors.append(str(e)))
    page.goto(Path('dist/Mac/Начать.html').resolve().as_uri())
    for w,h in [(1280,720),(1024,680),(390,844),(320,620)]:
        page.set_viewport_size(dict(width=w,height=h))
        for i in range(5):
            assert page.locator('.step').nth(i).is_visible()
            if i==4:
                assert not page.locator('#samplePanel').is_visible()
                page.locator('#recToggle').click()
                assert page.locator('#samplePanel').is_visible()
                if w==1280:page.screenshot(path='dist/Mac/Panel.png')
                page.locator('#recToggle').click()
                assert not page.locator('#samplePanel').is_visible()
            else:assert page.locator('.panel:visible').count()==1
            assert page.evaluate('Array.from(document.images).every(i=>i.naturalWidth>0)')
            if not i and w==1280:page.screenshot(path='dist/Mac/Preview.png')
            print(w,i,page.evaluate('[document.body.scrollWidth,document.body.scrollHeight,document.body.scrollWidth-innerWidth]'))
            assert page.evaluate('document.body.scrollWidth')<=w
            if i==2:
                page.evaluate("document.querySelector('audio').play()")
                page.wait_for_function("document.querySelector('audio').currentTime > 0.1")
                assert abs(page.evaluate("document.querySelector('audio').duration")-11.29)<0.01
                if w==1280:page.screenshot(path='dist/Mac/AudioTest.png')
            page.locator('#next').click()
            assert page.evaluate("document.querySelector('audio').paused")
    page.locator('summary').click()
    assert page.locator('details p').first.is_visible()
    assert not errors,errors
    browser.close()
