"""Intercept every request to an isolated secure origin. Drive the committed Unity build with touch."""
from pathlib import Path
from urllib.parse import urlsplit, parse_qs
import hashlib
import json
import mimetypes
import sys
import zipfile
from playwright.sync_api import sync_playwright
from webkit_browser import launch as launch_webkit

ROOT = Path(__file__).resolve().parents[1]
ORIGIN = "https://crew.example.invalid"


def test(engine, browser, pack):
    context = browser.new_context(viewport={"width": 844, "height": 390}, has_touch=True, is_mobile=True,
                                  device_scale_factor=2, service_workers="block")
    calls, issues, challenge = [], [], []
    allowed = False
    def handle(route):
        req = route.request
        u = urlsplit(req.url)
        # Unity uses local blob workers to decompress its WebGL data in WebKit.
        if req.url.startswith("blob:"+ORIGIN+"/"):
            return route.continue_()
        if u.hostname != "crew.example.invalid":
            issues.append(("External request",u.scheme,u.hostname))
            return route.abort()
        if u.path == "/access":
            challenge.append(parse_qs(u.query)["device"][0])
            return route.fulfill(status=200, body="<h1>Local QA</h1>", content_type="text/html")
        if u.path.startswith("/api/"):
            calls.append(u.path)
            if u.path == "/api/registration/status":return route.fulfill(json={"open":False,"google":False})
            if u.path == "/api/access/status":
                return route.fulfill(json={"accountAccess":allowed, "active":False, "minimumAge":18,
                                           "socialAccess":False, "eventAccess":False})
            if u.path == "/api/access/activate":
                assert req.method=="POST"
                return route.fulfill(status=403, json={"error":"private_play"})
            issues.append(u.path)
            return route.fulfill(status=403, body="")
        if u.path == "/hub.js":
            return route.fulfill(body="window.echoHub=true;", content_type="text/javascript")
        name="web"+(u.path if u.path!="/" else "/index.html")
        if name not in pack.namelist():
            return route.fulfill(status=404, body="")
        body=pack.read(name)
        if name.endswith("/index.html"):
            body=body.replace(b"</body>",b"<script src='/hub.js'></script></body>")
        mime=mimetypes.guess_type(name)[0] or "application/octet-stream"
        if name.endswith(".js"):mime="text/javascript"
        return route.fulfill(body=body,content_type=mime)
    context.route("**/*",handle)
    page=context.new_page()
    # WebKit omits binary upload bytes from intercepted POST metadata. Inspect an
    # independent copy in the page and leave the original fetch untouched.
    page.add_init_script("""{
        const send=window.fetch;
        window.fetch=function(...args){
            const url=args[0].url || String(args[0]);
            if(url.endsWith('/api/access/activate')){
                window.activation=new Request(...args).json();
            }
            return send.apply(this,args);
        };
    }""")
    page.on("pageerror",lambda exc:issues.append(str(exc)))
    def console(m):
        if m.type=="error" and "403" not in m.text:
            issues.append(m.text[:180])
            print("Console",m.text[:230],m.location,flush=True)
    page.on("console",console)
    page.on("dialog",lambda d:(issues.append(d.type),d.dismiss()))
    page.goto(ORIGIN+"/",wait_until="domcontentloaded")
    try:
        page.wait_for_selector("#loading[hidden]",state="attached",timeout=45000)
    except Exception:
        print(issues, page.locator("body").inner_text()[:300])
        raise
    page.wait_for_timeout(1800)
    def tap(x,y):
        w,h=page.evaluate("()=>[innerWidth,innerHeight]")
        k=min(w/1672,h/941)
        page.touchscreen.tap(w/2+(x-836)*k,h/2+(y-470.5)*k)
        page.wait_for_timeout(630)
    page.wait_for_function("window.echoPlayer.status.page===17")
    tap(800,494);page.locator('#crew-value').fill('28');page.get_by_role('button',name='Continue').tap();page.wait_for_timeout(500)
    tap(836,686);tap(556,648);tap(1110,637)
    assert calls==['/api/registration/status']
    calls.clear()
    page.wait_for_function("window.echoPlayer.status.page===0")
    assert not calls,calls
    # A previously enrolled account keeps its reviewed access and privacy route after upgrading.
    page.evaluate("localStorage.setItem('echo.crew.1.'+location.origin+'.session','C'.repeat(64))")
    page.reload(wait_until='domcontentloaded')
    page.wait_for_function("window.echoPlayer?.status?.page===0",timeout=60000)
    page.wait_for_selector("#loading[hidden]",state="attached",timeout=60000)
    page.wait_for_timeout(1600)
    assert calls==["/api/access/status"],calls
    calls.clear()
    tap(270,851)
    page.screenshot(path=ROOT/f"Builds/Release100/start-crew-{engine}.png")
    page.wait_for_function("window.echoPlayer.status.page===15")
    assert not calls,calls
    tap(240,809)
    assert calls==["/api/access/status"],calls
    page.screenshot(path=ROOT/f"Builds/Release100/guest-{engine}.png")
    allowed=True
    tap(752,560)
    assert len(calls)==2,calls
    tap(752,560)
    for _ in range(25):
        if challenge:break
        if page.locator("#crew-entry a").count():
            await_link=page.locator("#crew-entry a")
            await_link.tap()
        page.wait_for_timeout(200)
    assert len(challenge)==1 and len(challenge[0])==64,(calls,issues)
    for child in context.pages:
        if child!=page:child.close()
    page.bring_to_front()
    page.wait_for_timeout(700)
    # Exercise the direct-link fallback when the browser blocks scripted tabs.
    page.evaluate("window.open=()=>null")
    tap(752,560)
    link=page.locator("#crew-entry a")
    assert urlsplit(link.get_attribute("href")).hostname=="crew.example.invalid"
    assert parse_qs(urlsplit(link.get_attribute("href")).query)["device"]==challenge
    page.get_by_role("button",name="Back to game").tap()
    page.wait_for_timeout(420)
    tap(1231,569)
    field=page.locator("#crew-value")
    field.fill("B"*20)
    page.get_by_role("button",name="Cancel").tap()
    page.wait_for_timeout(400)
    assert calls==["/api/access/status"]*2,calls
    tap(1231,569)
    assert field.input_value()==""
    field.fill("A"*20)
    page.screenshot(path=ROOT/f"Builds/Release100/verification-{engine}.png",scale="css")
    page.get_by_role("button",name="Continue").tap()
    page.wait_for_timeout(950)
    assert calls==["/api/access/status"]*2+["/api/access/activate"],calls
    submitted=page.evaluate("window.activation")
    assert submitted["code"]=="A"*20
    assert hashlib.sha256(submitted["verifier"].encode()).hexdigest().upper()==challenge[0]
    assert not issues,issues
    context.close()
    print("PASS",engine,"no automatic registration, private mode, device challenge, code and rejected admission")


if __name__=="__main__":
    with sync_playwright() as p, zipfile.ZipFile(ROOT/"hosting/release/player.zip") as pack:
        for name in sys.argv[1:] or ["chrome","webkit"]:
            browser=launch_webkit(p) if name=="webkit" else p.chromium.launch(
                channel="chrome",args=["--enable-unsafe-swiftshader","--ignore-gpu-blocklist"])
            try:test(name,browser,pack)
            finally:browser.close()
