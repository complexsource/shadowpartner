"""Exercise the shipped loading animation independently of network and GPU speed."""
from pathlib import Path
from urllib.parse import urlsplit
from zipfile import ZipFile
import sys
from playwright.sync_api import sync_playwright
from webkit_browser import launch as launch_webkit

root=Path(__file__).resolve().parents[1]
out=root/'Builds/OnboardingPreview'
out.mkdir(parents=True,exist_ok=True)
with ZipFile(Path(sys.argv[1]) if len(sys.argv)>1 else root/'hosting/release/player.zip') as pack,sync_playwright() as pw:
    for engine in ('chrome','webkit'):
        browser=pw.chromium.launch(channel='chrome') if engine=='chrome' else launch_webkit(pw)
        for reduced in (False,True):
            ctx=browser.new_context(viewport={'width':844,'height':390},has_touch=True,
                is_mobile=True,reduced_motion='reduce' if reduced else 'no-preference')
            def serve(route):
                name='web'+(urlsplit(route.request.url).path or '/')
                if name=='web/':name+='index.html'
                if name.endswith('.loader.js'):
                    # Hold actual progress at a known stage so the loader is visible.
                    return route.fulfill(content_type='text/javascript',body='window.createUnityInstance=(a,b,progress)=>{progress(.5);return new Promise(resolve=>{window.finishLoad=()=>resolve({SendMessage(){}});});}')
                mime={'.js':'text/javascript','.css':'text/css','.html':'text/html','.ttf':'font/ttf','.png':'image/png'}
                if name not in pack.namelist():return route.fulfill(status=404)
                route.fulfill(body=pack.read(name),content_type=mime.get(Path(name).suffix,'application/octet-stream'))
            ctx.route('**/*',serve)
            page=ctx.new_page();page.goto('https://echo.invalid/')
            page.wait_for_function("document.querySelector('#message').textContent==='Preparing the rooftop'")
            def pose():return page.locator('#loading-runner').evaluate('c=>c.toDataURL()')
            first=pose()
            if reduced:
                page.wait_for_timeout(190);assert pose()==first
            else:
                page.wait_for_function("first=>document.querySelector('#loading-runner').toDataURL()!==first",arg=first)
                page.screenshot(path=out/(engine+'-loader.png'))
            assert '%' not in page.locator('#loading').inner_text()
            bounds=page.locator('#loading-runner').bounding_box()
            assert bounds['height']>=80 and bounds['y']>=0
            if reduced:
                # Hold a ready build behind the loader while the app is backgrounded.
                page.evaluate('''() => {
                    window.testHidden=true;
                    Object.defineProperty(document,'hidden',{configurable:true,get:()=>window.testHidden});
                    document.dispatchEvent(new Event('visibilitychange'));
                }''')
                page.evaluate("window.finishLoad()")
                page.wait_for_timeout(1200)
                assert page.locator('#loading').is_visible()
                page.evaluate("window.testHidden=false;document.dispatchEvent(new Event('visibilitychange'))")
            else:
                page.evaluate("window.finishLoad()")
            page.wait_for_function("performance.now()>=3000")
            assert page.locator('#loading').is_visible()
            page.wait_for_selector('#loading[hidden]',state='attached',timeout=10000)
            assert page.evaluate('performance.now()')>=(6200 if reduced else 5000)
            ctx.close()
        browser.close()
        print('PASS',engine,'animated courier, mobile layout, loading stage and reduced motion',flush=True)
