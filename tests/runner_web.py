"""Exercise a real Unity build with phone dimensions. Only send player inputs."""
import datetime
import sys
from pathlib import Path
from playwright.sync_api import sync_playwright
from webkit_browser import launch as launch_webkit

url=sys.argv[1]
engine=sys.argv[2] if len(sys.argv)>2 else "webkit"
out=Path("Builds")/("EchoQA-"+engine)
out.mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
    browser=launch_webkit(p) if engine=="webkit" else p.chromium.launch(
        channel="chrome",args=["--enable-unsafe-swiftshader","--ignore-gpu-blocklist"])
    phone=p.devices["iPhone 13" if engine=="webkit" else "Pixel 5"]
    context=browser.new_context(**{**phone,"viewport":{"width":844,"height":390},"device_scale_factor":2})
    page=context.new_page()
    if "--return-visit" in sys.argv:
        # Measure a second visit independently. Report the hosting provider's
        # first navigation and require the full game to boot before revisiting.
        first=context.new_page()
        first.on("response",lambda r:print("First visit",r.status,r.url.split("?")[0]) if r.status>=400 else None)
        first.goto(url,wait_until="domcontentloaded",timeout=90000)
        first.wait_for_selector("#loading[hidden]",state="attached",timeout=150000)
        first.wait_for_function("[0,17,19].includes(window.echoPlayer?.status?.page)",timeout=30000)
        print("First visit reached an interactive game screen")
        first.close()
    errors=[]
    def console(m):
        if m.type=="error" or "Exception:" in m.text or "Shader error" in m.text:
            errors.append(m.text[:290])
            print(m.text[:290],flush=True)
    page.on("console",console)
    page.on("pageerror",lambda e:errors.append(str(e)))
    def dismiss(dialog):
        errors.append(dialog.message)
        print(dialog.message[:140],flush=True)
        dialog.dismiss()
    page.on("dialog",dismiss)
    def state():
        return page.evaluate("()=>({...window.echoPlayer.status})")
    def expect(expression,timeout=9000):
        page.wait_for_function("()=>{const s=window.echoPlayer.status;return "+expression+"}",timeout=timeout)
    def ready(legacy_guest=False):
        page.wait_for_selector("#loading[hidden]",state="attached",timeout=150000)
        # A slow first frame can consume the short menu reporting window.
        page.wait_for_timeout(1450)
        if state().get("page")==17:
            if page.evaluate("typeof drawCourier==='function'"):
                type_field(800,494,"25");tap(836,686,19)
            else:
                tap(1200,550,17);tap(836,686,0)
        if state().get("page")==19:choose_offline(legacy_guest)
    def type_field(x,y,value):
        tap(x,y)
        field=page.locator("#crew-value")
        field.fill(value)
        page.get_by_role("button",name="Continue").tap()
        page.wait_for_timeout(420)
    def choose_offline(legacy_guest):
        tap(556,648)
        expect("s.page===17 || s.page===20")
        if state()["page"]==17:
            # Older saves can carry an eligible age band without an exact age.
            type_field(800,494,"25");tap(836,686,20)
        # Build 22 placed Play Offline at the bottom left of its form.
        solo_button=(550,761) if legacy_guest else (1110,640)
        for _ in range(30):
            page.wait_for_timeout(260);tap(*solo_button)
            if state()["page"]==0:return
        raise AssertionError("Offline campaign was inaccessible")
    def capture(name):
        page.screenshot(path=out/(name+".png"),scale="css")
        print(name,state(),flush=True)
    def coords(x,y,anchor=""):
        w,h,(l,t,r,b)=page.evaluate("()=>[innerWidth,innerHeight,window.echoInsets||[0,0,0,0]]")
        sw,sh=w*(1-l-r),h*(1-t-b)
        scale=min(sw/1672,sh/941)
        dx,dy=(sw-1672*scale)/2,(sh-941*scale)/2
        if "right" in anchor:dx*=2
        elif "left" in anchor:dx=0
        if "bottom" in anchor:dy*=2
        elif "top" in anchor:dy=0
        return w*l+dx+x*scale,h*t+dy+y*scale
    def tap(x,y,dest=None,wait=320,anchor=""):
        if dest==3 and x>1535 and y<110:anchor="right-top"
        page.touchscreen.tap(*coords(x,y,anchor))
        if dest is not None:expect("s.page==="+str(dest))
        page.wait_for_timeout(wait)
    def orient():
        page.set_viewport_size({"width":390,"height":844})
        page.wait_for_timeout(880)
        print("portrait dimensions",page.evaluate("()=>[innerWidth,innerHeight,visualViewport.width,visualViewport.height,document.getElementById('rotate').hidden]"))
        page.wait_for_function("()=>!document.getElementById('rotate').hidden && innerHeight>innerWidth",timeout=12000,polling=200)
        expect("s.page===3")
        page.set_viewport_size({"width":844,"height":390})
        page.wait_for_selector("#rotate",state="hidden")
        page.wait_for_timeout(520)
    from time import monotonic
    held=None
    def move(key):
        global held
        if key==held:return
        if held:page.keyboard.up(held)
        if key:page.keyboard.down(key)
        held=key
    def walk(goal):
        t=monotonic()
        while monotonic()-t<18:
            st=state()
            if st['page']==4:break
            d=goal-st['x']
            if abs(d)<35:
                move(None)
                page.wait_for_timeout(210)
                if abs(state()['x']-goal)<44:break
            else:move("d" if d>0 else "a")
            page.wait_for_timeout(27)
        move(None)
        assert state()['page']==4 or abs(state()['x']-goal)<44,state()
    def climb(x,y,key):
        for attempt in range(5):
            walk(x)
            move(key)
            page.wait_for_timeout(815)
            move(None)
            if state()['page']==4 or abs(state()['y']-y)<5:break
        print("Ladder",x,y,state(),flush=True)
        assert abs(state()['y']-y)<5 or state()['page']==4
    def first_clear():
        walk(310);climb(427,601,"s");climb(650,802,"s")
        walk(390);page.keyboard.press("e");walk(1190);walk(649)
        climb(650,601,"w");climb(900,416,"w");walk(1538)
        move("w");expect("s.y<=-33",4000);move(None)
        capture("roof-01");walk(742)
        expect("s.page===4");page.wait_for_timeout(1300);capture("extraction")
        assert state()["count"]==8 and state()["lives"]>0
        tap(1190,134,4);capture("score-receipt")
        tap(1241,137,4)
        tap(770,640,2,750);expect("s.level===2");capture("unlocked")
        tap(1596,49,3);tap(1139,743,0);tap(1045,90,14);tap(1015,292,7);capture("ranking")
        if "--hub" in sys.argv:
            tap(1450,98,0,1800)
            myself=page.request.get(url+'api/me',headers=crew_auth).json()
            choices=page.request.get(url+'api/privacy',headers=crew_auth).json()
            assert page.request.put(url+'api/privacy',headers=crew_auth,data={**choices,'rankings':True}).ok
            result=page.request.get(url+'api/board?level=1&mode=1&kind=campaign&friend='+myself['id'],headers=crew_auth).json()
            assert len(result)==1 and result[0]['points']>0,result
            assert page.request.get(url+'api/save',headers=crew_auth).json()['Unlocked']>=2
            tap(224,848,15,900);tap(232,389,15,700)
            # The second vault is now selected. Cycle to the first and race our verified run.
            for _ in range(9):tap(559,258,15,440)
            capture("hub")
            tap(1455,371,10);tap(613,712,2)
            expect("(s.flags&16)!==0")
            page.keyboard.press("Space");page.wait_for_timeout(550);capture("race")
            print("PASS local backup and verified rival race")
        assert not errors
        print("PASS via keyboard and taps: first extraction, advancing a vault, leaderboard")
    def bridge():
        # Simulate the local date for vault 02, retaining a ticking clock.
        page.add_init_script("""{
          const base=Date,offset=base.parse('2026-01-07T10:00:00Z')-base.now();
          window.Date=class extends base{
            constructor(...args){if(args.length)super(...args);else super(base.now()+offset)}
            static now(){return base.now()+offset}
          }
        }""")
        page.goto(url,wait_until="domcontentloaded",timeout=90000)
        ready()
        tap(521,749,9);tap(1260,403,2,800)
        print('daily selection',state(),flush=True)
        assert state()['level']==2
        climb(297,585,"w")
        walk(205)
        page.wait_for_timeout(150)
        capture("violet-one")
        move("d")
        page.wait_for_timeout(120)
        tap(1345,834,wait=45,anchor="right-bottom")
        walk(610)
        tap(1478,620,wait=60,anchor="right-bottom")
        expect("s.flags&1")
        page.wait_for_timeout(1670)
        capture("violet-synced")
        assert state()['score']>=500,state()
        walk(850)
        assert state()['y']==585,state()
        capture("bridge")
        climb(860,395,"w")
        assert not errors,errors
        print("PASS real live player: linked two violet pads with Echo, ran across new bridge and climbed the shortcut")
    def layouts():
        page.goto(url, wait_until="domcontentloaded",timeout=90000)
        ready()
        tap(1512,91,5)
        tap(330,355,5) # mirrored
        tap(1124,470,5) # larger
        tap(370,671,13)
        tap(1260,260,13)
        tap(690,377,13)
        capture("mirrored-layout")
        tap(1459,81,5);tap(1459,81,0)
        tap(300,615,2)
        page.wait_for_timeout(700)
        tap(144,797,wait=50,anchor="left-bottom");expect("s.flags&8")
        page.wait_for_timeout(975)
        tap(229,568,wait=30,anchor="left-bottom");expect("s.flags&1")
        tap(384,830,wait=40,anchor="left-bottom");expect("s.flags&2")
        capture("mirrored-play")
        tap(1598,63,3);tap(1120,734,0)
        tap(519,745,9);tap(827,834,12);tap(1257,668,2)
        expect("s.score===0")
        tap(1599,67,3);tap(1135,740,0)
        tap(333,615,2);expect("s.level===1")
        for w,h in [(667,375),(932,430),(1024,768)]:
            page.set_viewport_size({"width":w,"height":h})
            page.wait_for_timeout(1000)
            frame=page.locator("#frame").bounding_box()
            assert frame and frame["width"]<=w+1 and frame["height"]<=h+1 and abs(frame["width"]-w)<1 and abs(frame["height"]-h)<1,frame
            capture(f"landscape-{w}")
        assert not errors,errors
        print("PASS mirrored large fixed input, relay isolation and three aspect ratios")
    def performance():
        # Count indexed WebGL draws grouped by animation frame. This is a desktop comparison.
        page.add_init_script("""(()=>{
          window.fxCount=0;
          const proto=AudioBufferSourceNode.prototype, start=proto.start;
          proto.start=function(...args){window.fxCount++;return start.apply(this,args)};
          window.framesDrawn=[];window.drawCounts=[];window.drawing=false;
          let proto2=WebGL2RenderingContext.prototype,draw=proto2.drawElements;
          proto2.drawElements=function(...args){
            if(!window.drawing){
              window.drawing=true;window.drawCounts.push(0);
              window.framesDrawn.push(performance.now());
              requestAnimationFrame(()=>{window.drawing=false;});
            }
            window.drawCounts[window.drawCounts.length-1]++;return draw.apply(this,args)
          }
        })()""")
        page.goto(url,wait_until="domcontentloaded",timeout=100000)
        ready()
        tap(370,629,2,850)
        page.keyboard.press("Space")
        page.wait_for_timeout(700)
        for mode in ["default","battery"]:
            if mode=="battery":
                tap(1598,65,3);tap(846,747,5);tap(430,557,5);tap(1460,97,3);tap(730,626,2,700)
            page.evaluate("window.framesDrawn.length=0;window.drawCounts.length=0")
            for key in ['Space','e','Space','Space','Space','Space']:
                page.keyboard.press(key)
                page.wait_for_timeout(875)
            info=page.evaluate("""()=>{let f=window.framesDrawn, dt=f.slice(1).map((t,i)=>t-f[i]).sort((a,b)=>a-b);
            const gl=document.querySelector('#game').getContext('webgl2'), ext=gl.getExtension('WEBGL_debug_renderer_info');
            return {avgDraws:window.drawCounts.reduce((a,b)=>a+b,0)/f.length,maxDraws:Math.max(...window.drawCounts),width:gl.drawingBufferWidth,height:gl.drawingBufferHeight,gpu:ext?gl.getParameter(ext.UNMASKED_RENDERER_WEBGL):"unknown",frames:f.length,ms:f.at(-1)-f[0],p50:dt[Math.floor(dt.length*.5)],p95:dt[Math.floor(dt.length*.95)],effects:window.fxCount,heap:performance.memory?.usedJSHeapSize}}""")
            print(mode,info,flush=True)
            assert info["effects"]>0 and info["frames"]>5
        tap(1590,67,3);tap(846,747,5);tap(500,266,5);tap(1460,107,3);tap(795,632,2,750)
        previous=page.evaluate("window.fxCount")
        page.keyboard.press('Space');page.wait_for_timeout(1200)
        assert page.evaluate("window.fxCount")==previous and not errors,errors
        print("PASS Web Audio started and mute suppressed further effects")
    def resource_soak():
        # Count actual WebGL allocations and matching deletes across level
        # switches. WeakSet avoids retaining resources in the test itself.
        page.add_init_script("""(()=>{
            const proto=WebGL2RenderingContext.prototype,live={Survivors:0,Reused:0};
            const tracked=new WeakSet(),reused=new WeakSet();
            for(const kind of ['Buffer','Texture','Renderbuffer','Framebuffer','Program','VertexArray']){
                const create=proto['create'+kind],drop=proto['delete'+kind],seen=new WeakSet();
                live[kind]=0;
                proto['create'+kind]=function(...args){
                    const value=create.apply(this,args);
                    if(value){
                        seen.add(value);live[kind]++;
                        if(kind==='Buffer'&&window.qaMeasure){tracked.add(value);live.Survivors++}
                    }
                    return value
                };
                proto['delete'+kind]=function(value){
                    if(value&&seen.delete(value))live[kind]--;
                    if(value&&tracked.delete(value))live.Survivors--;
                    if(value&&reused.delete(value))live.Reused--;
                    return drop.call(this,value)
                };
            }
            // Unity pools transient buffers and retires them in batches. Track
            // allocated bytes as well as handles, without querying GL mid-frame.
            const bound=new Map(),sizes=new WeakMap(),bind=proto.bindBuffer,
                store=proto.bufferData,release=proto.deleteBuffer;
            live.BufferBytes=0;
            // A buffer receiving fresh data in the next pass is in active use.
            // Track it separately from handles left behind by a destroyed mesh.
            const wrote=buffer=>{
                if(window.qaNextPass&&tracked.has(buffer)&&!reused.has(buffer)){
                    reused.add(buffer);live.Reused++;
                }
            };
            const sub=proto.bufferSubData;
            proto.bufferSubData=function(target){
                wrote(bound.get(target));return sub.apply(this,arguments);
            };
            proto.bindBuffer=function(target,buffer){
                bound.set(target,buffer);return bind.call(this,target,buffer);
            };
            proto.bufferData=function(target,data,usage,offset=0,length=0){
                const buffer=bound.get(target);
                if(buffer){
                    wrote(buffer);
                    const stride=data?.BYTES_PER_ELEMENT||1;
                    const bytes=typeof data==='number'?data:length?length*stride:(data?.byteLength||0)-offset*stride;
                    live.BufferBytes+=bytes-(sizes.get(buffer)||0);sizes.set(buffer,bytes);
                }
                return store.apply(this,arguments);
            };
            proto.deleteBuffer=function(buffer){
                live.BufferBytes-=sizes.get(buffer)||0;sizes.delete(buffer);
                for(const [key,value] of bound)if(buffer===value)bound.delete(key);
                return release.call(this,buffer);
            };
            window.qaLive=live;
        })()""")
        page.goto(url,wait_until="domcontentloaded",timeout=90000);ready()
        restarts=[];samples=[]
        # Warm all ten backgrounds, track the next ten vaults' buffer handles,
        # then allow a full third rotation for Unity's pooled buffers to expire.
        for cycle in range(3):
            page.evaluate("n=>{window.qaMeasure=n===1;window.qaNextPass=n===2}",cycle)
            for i in (9,1,7,2,3,4,5,6,8,0):
                tap(223,735,1);tap(1144,100,1)
                tap(220+(i if i<5 else 9-i)*307,300 if i<5 else 480,1)
                tap(1415,677,2,520)
                expect(f"s.level==={i+1} && s.lives===-1 && s.count===0")
                page.keyboard.press('Space');page.wait_for_timeout(440)
                tap(1594,63,3)
                start=monotonic()
                tap(530,741,2,0)
                expect(f"s.level==={i+1} && s.lives===-1 && s.count===0 && !(s.flags&8)")
                restarts.append(round((monotonic()-start)*1000))
                page.wait_for_timeout(410)
                tap(1594,63,3);tap(1140,735,0,650)
                sample=page.evaluate("()=>({...window.qaLive})")
                assert sample['Buffer']>0 and sample['Texture']>0,sample
                samples.append(sample)
                print("cycle",cycle+1,"vault",i+1,"restart ms",restarts[-1],"live",sample,flush=True)
        assert samples[19]["Survivors"]>0
        for _ in range(18):
            if sample["Survivors"]==sample["Reused"]:break
            page.wait_for_timeout(5000)
            sample=page.evaluate("()=>({...window.qaLive})")
            print("idle",sample,flush=True)
        assert not errors, errors
        assert max(restarts)<1000,restarts
        assert sample["Survivors"]==sample["Reused"],sample
        for resource in ("Texture","Renderbuffer","Framebuffer","Program","VertexArray"):
            assert sample[resource]<=samples[9][resource],(resource,sample)
        print("PASS 30 vault entries and restarts, median/max ms",sorted(restarts)[15],max(restarts))
    def practice():
        page.goto(url,wait_until="domcontentloaded",timeout=90000)
        ready()
        tap(340,624,2,580)
        walk(310)
        expect("s.count===1")
        tap(1590,60,3)
        saved=state()
        tap(1147,745,0)
        for i in (9,1,7,2,3,4,5,6,8,0):
            tap(223,735,1)
            tap(1144,100,1)
            tap(220+(i if i<5 else 9-i)*307,300 if i<5 else 480,1)
            if i==9:capture("practice-map")
            tap(1415,677,2,550)
            expect(f"s.level==={i+1} && s.lives===-1 && s.count===0")
            capture(f"practice-{i+1:02d}")
            if i==1:
                # Tap and hold the visible stick arrow. Let go to stop.
                touch=page.context.new_cdp_session(page)
                x,y=coords(272,773,"left-bottom")
                touch.send("Input.dispatchTouchEvent",{"type":"touchStart","touchPoints":[{"x":x,"y":y,"id":5}]})
                expect("s.x>=290")
                touch.send("Input.dispatchTouchEvent",{"type":"touchEnd","touchPoints":[]})
                page.wait_for_timeout(350)
                stopped=state()['x']
                page.wait_for_timeout(200)
                assert stopped==state()['x'],state()
                touch.detach()
            tap(1594,63,3)
            if i==9:
                tap(530,741,2)
                expect("s.level===10 && s.lives===-1")
                tap(1594,63,3)
            tap(1140,735,0)
        tap(350,614,2)
        restored=state()
        for key in ('level','x','y','count','score','lives'):
            assert restored[key]==saved[key],(saved,restored)
        assert not errors,errors
        print("PASS all ten practice vaults, unlimited lives, restart, thumb press/release and campaign restoration")
    def upgrade():
        # Serve both real exports at exactly the same origin and path so Unity
        # uses the same saved profile and the installed worker sees the upgrade.
        from http.server import SimpleHTTPRequestHandler,ThreadingHTTPServer
        from threading import Thread
        before=Path(sys.argv[sys.argv.index('--upgrade')+1]).resolve(strict=True)
        after=Path(url).resolve(strict=True)
        def loader(folder):
            import re
            html=(folder/'index.html').read_text(encoding='utf-8-sig')
            shell=re.search(r'runner\.js\?v=([\d.]+)',html)[1]
            if shell!='1.6.1':
                ids=sorted(set(re.findall(r'Build/([a-f0-9]{32})\.',html)))
                assert len(ids)==4
                return '-'.join(ids+[shell])
            return re.search(r'Build/([a-f0-9]{32})\.loader',html)[1]
        old,new=loader(before),loader(after)
        assert old!=new
        class Web(SimpleHTTPRequestHandler):
            def __init__(self,*args,**kwargs):
                super().__init__(*args,directory=str(active),**kwargs)
            def do_GET(self):
                # Both archives are extracted in one second. Our host always
                # returns the current HTML, even if the filesystem times match.
                if self.path.split('?')[0] in ('/','/index.html'):
                    if 'If-Modified-Since' in self.headers:del self.headers['If-Modified-Since']
                super().do_GET()
            def log_message(self,*args):pass
        active=before
        with ThreadingHTTPServer(('127.0.0.1',0),Web) as server:
            thread=Thread(target=server.serve_forever,daemon=True)
            thread.start()
            try:
                root='http://127.0.0.1:%d/'%server.server_port
                def installed(ver):
                    page.wait_for_function("""async v=>navigator.serviceWorker.controller?.scriptURL.endsWith(v)
                        && (await caches.keys()).filter(k=>k.startsWith('echo-heist:')).join('').endsWith(v)
                        && (await caches.keys()).filter(k=>k.startsWith('echo-heist:')).length===1""",
                        arg=ver,timeout=95000)
                page.goto(root,wait_until='domcontentloaded')
                ready(legacy_guest=True);installed(old)
                if '-' not in old:  # 1.6.1 used the loader ID and mandatory training
                    tap(350,625,6);tap(840,830,2,550)
                else:
                    tap(350,625,2,550)
                walk(310);expect('s.count===1')
                climb(427,601,'s')
                tap(1595,55,3);saved=state()
                assert saved['level']==1 and saved['y']==601 and saved['score']>0,saved
                capture('pre-upgrade')
                page.wait_for_timeout(950)
                active=after
                page.reload(wait_until='domcontentloaded',timeout=60000);ready();installed(new)
                if "--check-shell" in sys.argv:
                    assert page.evaluate("typeof window.echoPlayer.openPage==='function'"),page.evaluate(
                        "[Object.keys(window.echoPlayer),Array.from(document.scripts,s=>s.src),navigator.serviceWorker.controller.scriptURL]")
                    assert page.evaluate("""()=>{
                        const v=path=>new URL(path).searchParams.get('v');
                        const script=v(document.querySelector('script[src*="runner.js"]').src);
                        const style=v(document.querySelector('link[href*="runner.css"]').href);
                        return script===style && script.length>10;
                    }""")
                    print("PASS first navigation loaded matching controller, JavaScript and CSS")
                for offline_mode in [False,True]:
                    if offline_mode:
                        context.set_offline(True)
                        page.reload(wait_until='domcontentloaded',timeout=60000);ready()
                    tap(350,625,2)
                    restored=state()
                    for key in ['level','x','y','score','count','lives']:
                        assert restored[key]==saved[key],(saved,restored)
                    if not offline_mode:
                        tap(1595,55,3);page.wait_for_timeout(950)
                walk(670);expect('s.count===2')
                capture('upgraded-offline')
                assert not errors,errors
                print('PASS previous Unity save, worker replacement, offline restart and next crystal on upgraded player')
            finally:
                context.set_offline(False)
                server.shutdown()
                thread.join()

    def offline():
        page.goto(url,wait_until="domcontentloaded",timeout=90000)
        ready()
        page.wait_for_function("navigator.serviceWorker.controller!==null",timeout=90000)
        cached=page.evaluate("""async()=>{
            const names=(await caches.keys()).filter(k=>k.startsWith('echo-heist:'))
            const c=await caches.open(names[0])
            return (await c.keys()).map(r=>new URL(r.url).pathname)
        }""")
        assert sum('/Build/' in p for p in cached)==4,cached
        assert any('runner.css' in p for p in cached)
        assert sum(p.endswith('/icon.png') for p in cached)==2 and any(p.endswith('/maskable.png') for p in cached),cached
        tap(350,625,2,550)
        walk(310);expect('s.count===1')
        tap(1595,55,3);saved=state()
        page.wait_for_timeout(680)
        page.context.set_offline(True)
        page.reload(wait_until="domcontentloaded",timeout=60000);ready()
        tap(350,625,2)
        after=state()
        for key in ['level','x','y','score','count','lives']:
            assert saved[key]==after[key],(saved,after)
        tap(1546,809,wait=80,anchor="right-bottom");expect('(s.flags&8)!==0')
        capture('offline')
        assert not errors,errors
        print('PASS offline reload, restored campaign and playable cached build')

    def presentation():
        page.goto(url,wait_until="domcontentloaded",timeout=90000)
        ready()
        tap(212,734,1);tap(1315,817,1)
        tap(1420,676,2,520)
        expect("s.lives===1")
        walk(310);climb(427,601,"s");climb(650,802,"s")
        move("d");expect("s.page===4",18000);move(None)
        page.wait_for_timeout(720);capture("caught")
        tap(530,751,2)
        expect('s.lives===-1');tap(1200,849,2)
        tap(1599,57,3);tap(1150,743,0)
        tap(1512,91,5)
        tap(1117,554,5);tap(252,465,5)
        tap(870,800,5);tap(1455,87,0)
        tap(337,628,2);tap(1598,60,3);tap(1126,745,0)
        tap(220,742,1);tap(1436,671,10);capture("replace")
        tap(1095,688,1);tap(1459,99,0)
        tap(317,623,2);expect("s.level===1 && s.lives===3")
        capture("reduced")
        assert not errors,errors
        print("PASS one-life defeat, guide recovery, saved-run confirmation, reduced effects and settings")

    def campaign_hub():
        page.goto(url,wait_until="domcontentloaded",timeout=90000)
        ready()
        tap(518,747,9,690);capture("today-goals")
        tap(523,599,9,380);capture("today-swap")
        tap(1405,840,2,540);capture("yesterday-practice")
        assert state()["lives"]==-1
        yesterday=state()["level"]
        tap(1596,55,3);tap(1151,742,0);tap(521,740,9)
        tap(1341,290,2,560)
        assert state()["lives"]==-1 and state()["level"]==yesterday%10+1
        tap(1596,55,3);tap(1151,742,0);tap(521,740,9)
        tap(231,844,15);capture("offline-festival")
        tap(1348,322,15,430);capture("visit-claimed")
        tap(1225,818,12);capture("weekly-return")
        tap(823,842,9,500);capture("today-return")
        page.reload(wait_until="domcontentloaded",timeout=90000);ready()
        tap(519,749,9,500);capture("today-reload")
        tap(1450,95,0);tap(1055,81,14);capture("district-progress")
        assert not errors,errors
        print("PASS Today, free swap, yesterday and current practice isolation, visit claim, events, relay and campaign map")

    def cache_route():
        page.goto(url,wait_until="domcontentloaded",timeout=90000)
        ready()
        tap(210,739,1);tap(1144,97,1);tap(210,305,1);tap(1420,674,2,720)
        walk(310);climb(427,601,"s")
        walk(846);expect("s.score>=600")
        climb(650,802,"s")
        walk(390);page.keyboard.press("e");walk(1190);walk(649)
        climb(650,601,"w");climb(900,416,"w");walk(1484)
        expect("s.count===8")
        walk(905);climb(900,601,"s");climb(427,426,"w")
        walk(493);capture("cache-route-entrance")
        move("w");expect("s.y<=-33",6000);move(None)
        capture("cache-route-roof");walk(742);expect("s.page===4")
        page.wait_for_timeout(1220);tap(1191,125,4);capture("cache-route-receipt")
        tap(1259,126,4);tap(1132,739,0)
        assert not errors,errors
        print("PASS hidden cache, all 8 crystals, alternate exit, roof, receipt and return home")

    def tour():
        page.goto(url,wait_until="domcontentloaded",timeout=90000)
        ready()
        tap(1100,77,14);capture("career")
        tap(1443,85,0);tap(217,737,1)
        tap(1181,688,2,200)
        tap(602,853,wait=120);tap(602,853,wait=150)
        capture("watch")
        expected=[4524,4351,5750,5147,5521,5841,7055,6477,7133,8205]
        for i,score in enumerate(expected):
            if i==9:
                expect("s.y<-1400 && s.level===10",90000);capture("upper-10")
            expect("s.page===4",90000)
            page.wait_for_timeout(1320)
            s=state()
            assert (s["score"],s["level"],s["lives"])==(score,i+1,-1),s
            capture("guide-%02d"%(i+1))
            tap(787,620,2 if i<9 else 14)
        capture("guide-end")
        tap(1460,100,0);tap(207,737,1)
        tap(1175,670,2);tap(620,862);tap(620,862);tap(620,862)
        tap(1250,850,2);capture("takeover")
        tap(1597,56,3);tap(1125,738,0)
        tap(354,625,2);expect("s.level===1 && s.count===0") # guides leave campaign untouched
        assert not errors,errors
        print("PASS 10 Unity route guides with exact scores, changing playback speed and taking control without campaign rewards")

    def join_crew():
        # Existing-account regression fixture. Public guest play never provisions a server account.
        from urllib.parse import urlsplit
        assert urlsplit(url).hostname=="127.0.0.1"
        reply=page.request.post(url+"api/guest",data={})
        assert reply.ok
        token=reply.json()["token"]
        page.evaluate("t=>localStorage.setItem('echo.crew.1.'+location.origin+'.session',t)",token)
        page.reload(wait_until='domcontentloaded');ready()
        tap(224,848,15,600)
        tap(220,802,15)
        page.wait_for_timeout(1900)
        return {"Authorization":"Bearer "+token}
    def player_safety():
        from urllib.parse import urlsplit
        assert urlsplit(url).hostname=="127.0.0.1"
        page.goto(url,wait_until="domcontentloaded",timeout=90000);ready()
        auth=join_crew()
        def api(method,path,data=None,actor=auth):
            r=page.request.fetch(url+"api/"+path,method=method,data=data,headers=actor)
            assert r.ok,(method,path,r.status)
            return r.json() if r.status!=204 else None
        def action(x,y,method,path):
            with page.expect_response(lambda r:r.request.method==method and r.url.split("?")[0]==url+"api/"+path,timeout=10000) as response:
                tap(x,y,15,420)
            assert response.value.ok,(method,path,response.value.status)
            page.wait_for_timeout(380)
        try:
            me=api("GET","me")
            assert me["revision"]>=1 and not me["privacy"]["social"] and not me["privacy"]["rankings"]
            action(1425,303,"GET","privacy")
            action(1380,410,"PUT","privacy")
            action(1380,559,"PUT","privacy")
            prefs=api("GET","privacy")
            assert prefs["rankings"] and prefs["social"]
            capture("safety-sharing")
            other=api("POST","guest",{},{}); peer={"Authorization":"Bearer "+other["token"]}
            choices=api("GET","privacy",actor=peer)
            api("PUT","privacy",{**choices,"social":True,"rankings":True},peer)
            api("POST","friend",{"id":me["id"],"action":"request"},peer)
            tap(1405,280,15)
            action(220,498,"GET","friends")
            action(1100,379,"POST","friend")
            assert api("GET","friends")["rows"][0]["id"]==other["id"]
            tap(700,377,15);tap(730,511,15)
            capture("safety-report")
            action(720,480,"POST","report")
            tap(1240,510,15);action(1260,729,"POST","block")
            assert not api("GET","friends")["rows"]
            assert api("GET","blocks")["rows"]==[{"id":other["id"]}]
            tap(220,805,15)
            action(1425,303,"GET","privacy")
            action(734,790,"GET","blocks")
            tap(1340,390,15);action(1260,720,"POST","block")
            assert not api("GET","blocks")["rows"] and not api("GET","friends")["rows"]
            tap(1405,280,15)
            link=api("POST","code",{"code":"device"})["code"]
            token=api("POST","redeem",{"code":link},{})["token"]
            tap(950,688,15);action(1220,700,"DELETE","sessions/others")
            assert page.request.get(url+"api/me",headers={"Authorization":"Bearer "+token}).status==401
            action(1425,303,"GET","privacy")
            tap(1250,794,15);action(1250,726,"DELETE","privacy")
            current=api("GET","me")
            assert not current["privacy"]["social"] and not current["privacy"]["rankings"]
            assert current["revision"]>=me["revision"] and api("GET","save")["Unlocked"]>=1
            assert not errors,errors
            print("PASS Unity privacy, invite, report, block, unblock, remote sign-out, withdrawal and retained save")
        except Exception:
            capture("safety-failure")
            raise
    def crew():
        page.goto(url,wait_until="domcontentloaded",timeout=90000);ready()
        capture("crew-home")
        auth=join_crew()
        def call(path,headers=auth):
            r=page.request.get(url+"api/"+path,headers=headers)
            assert r.ok,(path,r.status)
            return r.json()
        def post(path,payload,headers=auth):
            r=page.request.post(url+"api/"+path,data=payload,headers=headers)
            assert r.ok,(path,r.status)
            return r.json() if r.status!=204 else None
        me=call("me");assert me["revision"]>=1
        capture("crew-account")
        tap(1425,303,15,680)
        tap(1380,410,15,680);tap(1380,559,15,680);tap(1400,285,15,400)
        assert call("privacy")["social"] and call("privacy")["rankings"]
        tap(524,320,15,650);assert call("me")["avatar"]==1
        tap(1200,295,15,450)
        page.locator("#crew-value").fill("Nova 16")
        page.get_by_role("button",name="Continue").tap()
        page.wait_for_timeout(850)
        assert call("me")["name"]=="Nova 16"
        tap(214,291,15)
        tap(1320,320,15,1650);capture("crew-season")
        assert call("me")["total"]==1 and call("save")["Credits"]==10
        tap(1320,320,15,450);assert call("me")["total"]==1
        tap(215,693,15);tap(694,412,15);capture("crew-outfits")
        other=post("guest",{})
        second={"Authorization":"Bearer "+other["token"]}
        choice=call("privacy",second)
        assert page.request.put(url+"api/privacy",headers=second,data={**choice,"social":True,"rankings":True}).ok
        post("friend",{"id":me["id"],"action":"request"},second)
        tape=Path("game/Assets/Runner/Resources/HeistRoutes.txt").read_text().splitlines()[0]
        post("race",dict(kind="campaign",level=1,mode=1,tape=tape,leg=-1),second)
        tap(212,497,15,850);capture("crew-invite")
        tap(1085,376,15,950)
        assert call("friends")["rows"][0]["status"]=="friend"
        post("challenge",dict(id=me["id"],level=1,mode=1),second)
        tap(200,395,15,780);tap(1462,263,15,700);capture("crew-ranks")
        tap(198,604,15,750);capture("crew-races")
        tap(1459,378,2,1200);capture("crew-ghost")
        tap(1592,60,3);tap(1158,743,0,950)
        page.reload(wait_until="domcontentloaded",timeout=90000);ready()
        tap(224,848,15,1400);tap(205,794,15,850);capture("crew-reload")
        assert call("me")["name"]=="Nova 16"
        assert not errors,errors
        print("PASS guest, backup, profile, check-in, streak, avatar, friends, filters, verified invitation, ghost race and restart")
    def guest_google():
        global page
        from urllib.parse import urlsplit
        assert urlsplit(url).hostname=='127.0.0.1'
        account_calls=[]
        def boot(profile):
            global page
            page=profile.new_page()
            page.on("request",lambda r:account_calls.append(r.url) if '/api/' in r.url else None)
            page.goto(url,wait_until='domcontentloaded')
            page.wait_for_selector('#loading[hidden]',state='attached',timeout=150000)
            expect('s.page===17',30000)
            page.wait_for_timeout(1500)
        def fresh():
            return browser.new_context(**{**phone,'viewport':{'width':844,'height':390},'device_scale_factor':2})
        def age(years,dest):
            type_field(800,494,str(years));tap(836,686,dest)
        def drop():
            tap(224,848,15);tap(1320,320,15);tap(1450,96,0)
        def signin(welcome):
            x,y=(1080,652) if welcome else (1230,854)
            with page.expect_response(lambda r:r.url.endswith('/api/registration/lookup'),timeout=120000) as lookup:
                with page.expect_response(lambda r:r.url.endswith('/api/google/finish'),timeout=110000) as exchanged:
                    tap(x,y)
            assert lookup.value.ok
            page.wait_for_selector('#loading[hidden]',state='attached',timeout=90000)
            response=exchanged.value
            assert response.ok,response.status
            assert '#echo-auth=' not in page.url
            return response.json()
        def home():
            expect('s.page===0',30000)
            page.wait_for_selector('#loading[hidden]',state='attached',timeout=90000)
            page.wait_for_timeout(650)
        minor=fresh();boot(minor);age(12,17)
        page.keyboard.press('Escape');tap(1230,854,17)
        page.reload(wait_until='domcontentloaded');expect('s.page===17',60000)
        assert not account_calls
        minor.close()
        teen=fresh();boot(teen);tap(836,686,17);age(16,19)
        tap(556,648,20);page.wait_for_timeout(750)
        type_field(530,402,'Test Runner');type_field(1100,402,'Runner_'+engine)
        with page.expect_response(lambda r:r.url.endswith('/api/registration/guest')) as registered:
            tap(740,637,0)
        guest=registered.value.json()
        assert guest['created']
        page.reload(wait_until='domcontentloaded');home()
        def saved(session):
            response=page.request.get(url+'api/save',headers={'Authorization':'Bearer '+session['token']})
            return response.json() if response.ok else {}
        # A fresh guest can still have its first (empty) save upload in flight.
        # Wait for the actual credited revision, rather than the first PUT.
        tap(224,848,15);page.wait_for_timeout(700)
        page.screenshot(path=out/'registered-guest-events.png',scale='css')
        tap(1320,320,15);page.screenshot(path=out/'registered-guest-collected.png',scale='css');tap(1450,96,0)
        for _ in range(28):
            before=saved(guest)
            if before.get('Credits',0)>0:break
            page.wait_for_timeout(500)
        else:
            capture('guest-reward-missing')
            raise AssertionError(('guest reward missing',before.get('CheckDay'),account_calls[-14:]))
        first=signin(False);home()
        assert first['id']==guest['id'] and not first['created']
        assert saved(first)['Credits']==before['Credits']
        def lookup(session):
            return page.request.post(url+'api/registration/lookup',data={},headers={'Authorization':'Bearer '+session['token']}).json()
        stored=lookup(first)
        assert stored['complete'] and stored['username']=='Runner_'+engine and stored['age']==16 and 'dob' not in stored
        assert stored['email']==engine+'@example.invalid' and stored['emailVerified']
        assert page.request.get(url+'api/me',headers={'Authorization':'Bearer '+guest['token']}).status==401
        tap(1230,854,15)
        teen.close()
        returning=fresh();boot(returning);age(26,19)
        restored=signin(True);home()
        assert restored['id']==first['id'] and saved(restored)['Credits']==before['Credits']
        returning.close()
        direct=fresh();direct.add_cookies([{'name':'echo-qa-direct','value':'1','url':url}])
        boot(direct);age(26,19)
        result=signin(True);expect('s.page===20',30000)
        page.wait_for_timeout(850)
        type_field(1100,402,'Direct_'+engine)
        tap(740,637,0)
        record=lookup(result)
        assert record['complete'] and record['username']=='Direct_'+engine and record['fullName']=='Test Courier'
        assert record['age']==26 and record['email']==engine+'-direct@example.invalid'
        direct.close()
        print('PASS',engine,'age gate, persistent guest ID and earned reward, one-tap Google return, same-ID upgrade, fresh profile and restore')
    def crew_email():
        global page
        import os,re,subprocess
        from urllib.parse import urlsplit
        container=os.environ['ECHO_UI_MAIL_CONTAINER']
        assert re.fullmatch('echo-app-[0-9a-f]{8}',container) and urlsplit(url).hostname=='127.0.0.1'
        mailbox=engine+'@echo.invalid'
        def submit(x,y,caption,value,path):
            tap(x,y,15)
            field=page.locator('#crew-value')
            field.wait_for(state='visible')
            assert page.locator('#crew-caption').inner_text()==caption
            field.fill(value)
            with page.expect_response(lambda r:r.request.method=='POST' and r.url.endswith('/api/'+path)) as reply:
                page.get_by_role('button',name='Continue').tap()
            page.wait_for_timeout(550)
            return reply.value
        def code():
            result=subprocess.check_output(['docker','exec',container,'cat','/tmp/ui-mail-'+engine],text=True)
            assert re.fullmatch('[0-9A-F]{16}',result)
            return result
        def account(auth):
            reply=page.request.get(url+'api/me',headers=auth)
            assert reply.ok
            return reply.json()
        page.goto(url,wait_until='domcontentloaded');ready()
        first=join_crew()
        owner=account(first)
        assert owner['email'] and not owner['emailLinked']
        tap(1190,305,15)
        page.locator('#crew-value').fill('Mail Runner')
        with page.expect_response(lambda r:r.request.method=='PUT' and r.url.endswith('/api/profile')) as renamed:
            page.get_by_role('button',name='Continue').tap()
        assert renamed.value.ok
        page.wait_for_timeout(550)
        tap(214,291,15)
        with page.expect_response(lambda r:r.url.endswith('/api/save') and r.request.method=='PUT') as deposit:
            tap(1320,320,15,700)
        assert deposit.value.ok
        tap(220,802,15,500)
        assert submit(1360,735,'Your email address',mailbox,'email').status==204
        sent_at=monotonic()
        linked=submit(725,565,'Provider code',code().lower(),'provider')
        assert linked.ok and linked.json()['id']==owner['id']
        assert page.request.get(url+'api/me',headers=first).status==401
        auth={'Authorization':'Bearer '+linked.json()['token']}
        assert account(auth)['emailLinked']
        saved=page.request.get(url+'api/save',headers=auth)
        assert saved.ok
        profile=saved.json()
        assert profile['Credits']>0
        page.close()
        page=browser.new_page(**{**phone,'viewport':{'width':844,'height':390},'device_scale_factor':2})
        page.goto(url,wait_until='domcontentloaded');ready()
        fresh=join_crew()
        assert account(fresh)['id']!=owner['id']
        page.wait_for_timeout(max(0,int((92-(monotonic()-sent_at))*1000)))
        assert submit(1360,735,'Your email address',mailbox,'email').status==204
        with page.expect_response(lambda r:r.url.endswith('/api/save') and r.request.method=='GET') as load:
            recovered=submit(1260,565,'Provider code',code(),'provider')
        assert recovered.ok and recovered.json()['id']==owner['id']
        assert load.value.ok and load.value.json()==profile
        restored={'Authorization':'Bearer '+recovered.json()['token']}
        assert account(restored)['name']=='Mail Runner' and account(restored)['emailLinked']
        assert page.request.get(url+'api/save',headers=restored).json()==profile
        def session_saved(token):
            page.wait_for_function("t=>Object.keys(localStorage).some(k=>k.startsWith('echo.crew.') && k.endsWith('.session') && localStorage[k]===t)",arg=token)
        session_saved(recovered.json()['token'])
        with page.expect_response(lambda r:r.url.endswith('/api/me') and r.request.headers.get('authorization')==restored['Authorization']) as resumed:
            page.reload(wait_until='domcontentloaded');ready()
            tap(224,848,15,500)
            tap(220,802,15,300)
        assert resumed.value.json()['emailLinked'] and resumed.value.json()['id']==owner['id']
        print('PASS Unity email link, fresh device restore, same profile and cloud save, and persisted session after reload on',engine)
    def crew_sync():
        page.goto(url,wait_until="domcontentloaded",timeout=90000)
        ready()
        auth=join_crew()
        def remote():
            r=page.request.get(url+"api/save",headers=auth)
            assert r.status==200
            return r.json()
        def wait_for_credit(amount):
            for _ in range(60):
                save=remote()
                if save["Credits"]==amount:return
                page.wait_for_timeout(250)
            raise AssertionError(("backup mismatch",save["Credits"],amount))
        first=remote()["Credits"]
        page.wait_for_function("navigator.serviceWorker.controller!==null",timeout=90000)
        page.context.set_offline(True)
        page.reload(wait_until="domcontentloaded",timeout=60000);ready()
        tap(224,848,15,1300)
        tap(1320,320,15,700)
        capture("crew-offline")
        page.context.set_offline(False)
        tap(1455,93,0,300);tap(224,848,15,1900)
        wait_for_credit(first+10)
        assert page.request.get(url+"api/me",headers=auth).json()["total"]==1
        code=page.request.post(url+"api/code",data={"code":"device"},headers=auth).json()["code"]
        second=browser.new_page(**{**phone,"viewport":{"width":844,"height":390},"device_scale_factor":2})
        second.goto(url,wait_until="domcontentloaded",timeout=90000)
        second.wait_for_selector("#loading[hidden]",state="attached",timeout=120000)
        second.wait_for_timeout(1750)
        if second.evaluate('window.echoPlayer.status.page')==17:
            second.touchscreen.tap(*coords(800,494));second.locator('#crew-value').fill('26')
            second.get_by_role('button',name='Continue').tap();second.wait_for_timeout(450)
            for x,y in [(836,686),(556,648),(550,761)]:
                second.touchscreen.tap(*coords(x,y));second.wait_for_timeout(1000)
        existing=second.request.post(url+'api/guest',data={}).json()
        second.evaluate("t=>localStorage.setItem('echo.crew.1.'+location.origin+'.session',t)",existing['token'])
        second.reload(wait_until='domcontentloaded')
        second.wait_for_function("window.echoPlayer?.status?.page===0",timeout=60000)
        second.wait_for_timeout(1600)
        for x,y in [(224,848),(205,806)]:
            second.touchscreen.tap(*coords(x,y));second.wait_for_timeout(500)
        second.touchscreen.tap(*coords(1360,435))
        second.locator("#crew-value").fill(code)
        with second.expect_response(lambda r:r.url.endswith("/api/save") and r.request.method=="GET",timeout=25000) as restored:
            second.get_by_role("button",name="Continue").tap()
        assert restored.value.json()["Credits"]==first+10
        second.wait_for_timeout(1050)
        second.screenshot(path=out/"crew-linked.png",scale="css")
        second.close()
        # Simulate an edit on a different device while the local player is offline.
        page.context.set_offline(True)
        tap(1455,96,0,180);tap(1512,91,5);tap(382,261,5);tap(1458,101,0,1950)
        page.context.set_offline(False)
        save=remote();save["Credits"]+=55
        rev=page.request.get(url+"api/me",headers=auth).json()["revision"]
        assert page.request.put(url+"api/save",headers={**auth,"If-Match":str(rev)},data=save).status==204
        tap(224,848,15,1700);tap(200,789,15,450);capture("crew-conflict")
        assert remote()["Credits"]==first+65
        with page.expect_response(lambda r:r.url.endswith("/api/save") and r.request.method=="GET",timeout=18000):
            tap(1250,663,15)
            # Another device advances the save during the confirmation dialog.
            # The game must reload the comparison, never apply a different copy.
            save["Credits"]+=11
            rev=page.request.get(url+"api/me",headers=auth).json()["revision"]
            assert page.request.put(url+"api/save",headers={**auth,"If-Match":str(rev)},data=save).status==204
            tap(1250,688,15,1300)
        capture("crew-newer-revision")
        assert remote()["Credits"]==first+76
        # Reconfirming the device copy proves that the first choice never
        # replaced it. Check the conditional write and its actual contents.
        with page.expect_response(lambda r:r.url.endswith("/api/save") and r.request.method=="PUT",timeout=14000) as choice:
            tap(740,663,15);tap(1250,688,15,900)
        assert choice.value.status==204
        assert int(choice.value.request.headers["if-match"].strip('"'))==rev+1
        assert remote()["Credits"]==first+10
        assert not [e for e in errors if "Exception:" in e or "Shader error" in e],errors[:4]
        print("PASS offline drop, reconnect, one-time account transfer, second browser restore, stale cloud rejection and explicit local save choice")
    def finale():
        import json,os
        page.goto(url,wait_until="domcontentloaded",timeout=90000)
        ready()
        auth=join_crew()
        tap(1456,97,0)
        for name in ["campaign-perfect","campaign-clear"]:
            page.wait_for_timeout(2300)  # let the previous player's pin save before simulating another device
            data=json.loads((Path(os.environ.get("ECHO_TEST_TAPES","Builds"))/(name+".json")).read_text())
            version=page.request.get(url+"api/me",headers=auth).json()["revision"]
            response=page.request.put(url+"api/save",headers={**auth,"If-Match":str(version)},data=data)
            assert response.status==204,response.status
            tap(224,848,15,1700)
            tap(1455,95,0,600)
            capture(name+"-home")
            tap(350,618,14);capture(name)
            if name=="campaign-clear":
                tap(1200,822,2)
                assert state()["level"]==2
                tap(1593,68,3);tap(1131,748,0)
                # Check a saved mastery run takes priority over the end screen.
                tap(356,625,2);assert state()["level"]==2
                tap(1596,61,3);tap(1120,745,0)
            else:
                tap(689,821,11);tap(205,814,11);tap(1348,541,11);tap(847,830,11)
                tap(582,262,11);capture("nova")
                tap(1455,95,0);tap(1477,90,8);tap(353,291,8);tap(1461,93,0);capture("pinned")
        assert not errors,errors
        print("PASS real campaign and mastery profile restore, pursuit, favorite, achievements and unlocked gear")
    def devices():
        page.goto(url,wait_until="domcontentloaded",timeout=100000)
        ready()
        tap(340,624,2,580)
        # Explicit test insets, including asymmetric camera cutouts and a bottom gesture bar.
        for w,h,l,t,r,b in [(874,402,62,0,62,21),(932,430,59,0,59,21),(812,375,44,0,44,21),
                            (800,360,38,0,0,12),(960,432,0,0,42,18),(667,375,0,0,0,0),
                            (1024,768,0,24,0,20),(896,824,22,12,8,22)]:
            page.set_viewport_size({"width":w,"height":h})
            page.evaluate("""p=>{document.body.style.padding=p.map(v=>v+'px').join(' ');
                dispatchEvent(new Event('resize'))}""",[t,r,b,l])
            page.wait_for_timeout(630)
            box=page.locator("#game").bounding_box()
            assert all(abs(box[k]-val)<1 for k,val in zip(['x','y','width','height'],[0,0,w,h])),box
            inset=page.evaluate("window.echoInsets")
            assert all(abs(a-b)<.001 for a,b in zip(inset,[l/w,t/h,r/w,b/h]))
            capture(f"edge-{w}")
            tap(1597,54,3)
            tap(768,626,2)
            tap(1528,797,wait=45,anchor="right-bottom")
            expect("s.flags&8",3500)
            page.wait_for_timeout(990)
        assert not errors,errors
        print('PASS full canvas, safe Pause and Jump on eight landscape layouts including 874x402 and foldable')
    def transition_lines():
        # Read the real post-draw buffer in the same animation frame. A screenshot after the
        # menu settles cannot catch the moving line. Only this opt-in test reads GPU pixels.
        page.add_init_script("""(()=>{
          const proto=WebGL2RenderingContext.prototype, draw=proto.drawElements, raf=window.requestAnimationFrame.bind(window);
          let context, dirty=false, pixels;
          window.rows=[];
          proto.drawElements=function(...args){
            if(this.canvas.id==='game'){context=this;dirty=true;}
            return draw.apply(this,args);
          }
          window.requestAnimationFrame=fn=>raf(t=>{
            fn(t);
            if(!dirty || !window.probe || !context || !window.echoPlayer?.status)return;
            dirty=false;
            const gl=context,w=gl.drawingBufferWidth,h=gl.drawingBufferHeight;
            if(gl.getParameter(gl.FRAMEBUFFER_BINDING))return;
            if(!pixels || pixels.length!==w*h*4)pixels=new Uint8Array(w*h*4);
            gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,pixels);
            let top=0,best=0,line=-1;
            // Compare each row with both sides. A sweep changes most of the width
            // at once. Ordinary menu separators and labels only change local pixels.
            const gap=6*w*4;
            for(let y=0;y<h-7;y++){
              let n=0;
              for(let j=0;j<64;j++){
                const i=((h-1-y)*w+Math.floor((j+.5)*w/64))*4;
                let g=pixels[i+1],blue=pixels[i+2];
                if(y<7 && g>125 && blue>115 && g>pixels[i]+40)top++;
                if(y<7 || g<22 || blue<29)continue;
                if(g>Math.max(pixels[i-gap+1],pixels[i+gap+1])+9 &&
                   blue>Math.max(pixels[i-gap+2],pixels[i+gap+2])+9 && g-pixels[i]>12)n++;
              }
              if(n>best){best=n;line=y;}
            }
            rows.push([window.echoPlayer.status.page,top,best,line]);
          });
        })()""")
        page.goto(url,wait_until="domcontentloaded",timeout=100000)
        ready()
        visits=[]
        for x,y,dest in [(1512,91,5),(330,684,13),(1458,97,5),(1300,679,6),
                         (840,828,5),(1452,99,0),(345,621,2),(1597,54,3),(846,747,5),(1450,95,3),(735,626,2)]:
            page.evaluate("()=>{window.rows=[];window.probe=true}")
            tap(x,y,dest,440)
            samples=page.evaluate("()=>{window.probe=false;return window.rows}")
            rows=[row for row in samples if row[0]==dest]
            assert len(rows)>=2,(dest,samples)
            top=max(row[1] for row in rows)
            stripes=[row[3] for row in rows if row[2]>=52]
            print('Page',dest,'frames',len(rows),'top cyan pixels',top,'full-width stripes at y',stripes,flush=True)
            visits.append((top,stripes))
            if dest==6:capture("how-to-play-clean")
        assert not errors,errors
        assert all(top<150 and not stripes for top,stripes in visits),visits
        print("PASS no cyan sweep or double edge on ten screen changes")
    def feedback_test():
        # Tap only the real UI. Measure the final Web Audio bus and the composited controller
        # pixels so a changed preference with a silent output or opaque bezel fails this test.
        import io
        from PIL import Image, ImageChops, ImageStat
        page.add_init_script("""(()=>{
          window.meter={cues:[],pulses:[],peak:0,beds:0};
          if(navigator.vibrate){
            const vibrate=navigator.vibrate.bind(navigator);
            navigator.vibrate=p=>{meter.pulses.push(p);return vibrate(p);};
          }
          const connect=AudioNode.prototype.connect;
          AudioNode.prototype.connect=function(dest,...args){
            if(dest===this.context.destination && this instanceof DynamicsCompressorNode){
              const a=this.context.createAnalyser(), data=new Float32Array(2048);
              connect.call(this,a);connect.call(a,dest);
              setInterval(()=>{
                a.getFloatTimeDomainData(data);
                for(const x of data)meter.peak=Math.max(meter.peak,Math.abs(x));
              },12);
              return dest;
            }
            return connect.call(this,dest,...args);
          };
          const start=AudioBufferSourceNode.prototype.start;
          AudioBufferSourceNode.prototype.start=function(...args){
            if(this.buffer?.sampleRate===24000){
              meter.cues.push(this.buffer.length);
              if(this.loop)meter.beds++;
            }
            return start.apply(this,args);
          };
        })()""")
        page.goto(url,wait_until="domcontentloaded",timeout=100000)
        ready()
        def meter():
            return page.evaluate("()=>meter")
        def pixels(i):
            px,py=coords(*[(168,773),(1528,797),(1288,830),(1443,568)][i],
                         "right-bottom" if i else "left-bottom")
            im=Image.open(io.BytesIO(page.screenshot(scale="css"))).convert("RGB")
            x,y=round(px),round(py)
            return im.crop((x-27,y-27,x+27,y+27))
        def delta(a,b):
            return round(sum(ImageStat.Stat(ImageChops.difference(a,b)).mean)/3,2)
        tap(1512,91,5);tap(330,684,13)
        low=[]
        for i in range(4):
            tap(250+i*378,257,13,160)
            tap(1075,636,13,220)
            bright=pixels(i)
            tap(596,636,13,220)
            low.append(pixels(i))
            d=delta(bright,low[-1])
            print("Opacity pixel delta",i,d)
            assert d>8,(i,d)
        tap(1458,97,5);tap(1280,880,16)
        capture("sound-settings")
        tap(770,468,16);tap(770,305,16)
        before=meter()
        assert before["peak"]>.005 and before["beds"]>=1,before
        if page.evaluate("()=>typeof navigator.vibrate==='function'"):
            tap(770,645,16)
        tap(1458,97,5);tap(1452,99,0)
        assert len(meter()["cues"])==len(before["cues"]),meter()
        page.reload(wait_until="domcontentloaded",timeout=100000);ready()
        tap(1512,91,5);tap(330,684,13)
        for i in range(4):
            tap(250+i*378,257,13,230)
            d=delta(low[i],pixels(i))
            print("Saved opacity delta",i,d)
            assert d<3,(i,d)
        assert not meter()["cues"] and not meter()["pulses"],meter()
        tap(840,853,13);tap(1458,97,5);tap(1280,880,16)
        tap(1433,301,16);tap(1217,471,16)
        if page.evaluate("()=>typeof navigator.vibrate==='function'"):
            tap(995,645,16);tap(1433,645,16)
            pulses=meter()["pulses"]
            assert len(pulses)>=2 and pulses[-1][0]>pulses[-2][0],pulses
        tap(1458,97,5);tap(1452,99,0)
        tap(345,621,2,1400)
        capture("feedback-spawn")
        # Put a real floating stick directly over the idle runner. The old disk
        # must disappear, and the exposed hero must remain almost unchanged.
        cdp=context.new_cdp_session(page)
        def shot():
            return Image.open(io.BytesIO(page.screenshot(scale="css"))).convert("RGB")
        a=shot()
        cdp.send("Input.dispatchTouchEvent",{"type":"touchStart","touchPoints":[{"x":256,"y":199,"id":41}]})
        page.wait_for_timeout(185)
        b=shot()
        capture("feedback-overlap")
        cdp.send("Input.dispatchTouchEvent",{"type":"touchEnd","touchPoints":[]})
        area=(235,164,281,228)
        home=(38,291,100,351)
        covered=delta(a.crop(area),b.crop(area))
        moved=delta(a.crop(home),b.crop(home))
        print("Runner and joystick deltas",covered,moved)
        assert covered<22 and moved>18,(covered,moved)
        page.wait_for_timeout(180)
        before=len(meter()["cues"])
        tap(1528,797,wait=40,anchor="right-bottom")
        expect("s.flags&8")
        expect("!(s.flags&8)")
        page.wait_for_timeout(160)
        tap(1443,568,wait=200,anchor="right-bottom")
        tap(1288,830,wait=330,anchor="right-bottom")
        result=meter()
        play=result["cues"][before:]
        print("Measured mix",result,flush=True)
        # The bank includes each layer's starting offset as well as its duration.
        import struct
        bank=(Path(__file__).resolve().parents[1]/"game/Assets/Runner/Resources/HeistSounds.bytes").read_bytes()
        rate,total=struct.unpack_from("<II",bank)
        assert rate==24000 and total==34
        sizes=[]
        offset=8
        for _ in range(total):
            n=struct.unpack_from("<I",bank,offset)[0]
            sizes.append(n)
            offset+=4+n*2
        assert offset==len(bank)
        assert play[:4]==[sizes[i] for i in (1,7,3,2)],play
        assert result["peak"]>.02 and result["beds"]>=2,result
        if page.evaluate("()=>typeof navigator.vibrate==='function'"):
            assert 14 in result["pulses"] and 26 in result["pulses"],result
        assert not errors,errors
        print("PASS four control opacities, restart, mute, mix preview, supported haptics, live jump, land, echo and dash audio")
    def tune():
        page.goto(url,wait_until="domcontentloaded",timeout=100000)
        ready()
        tap(1512,91,5);tap(330,684,13)
        session=page.context.new_cdp_session(page)
        def send(kind,pt=None,edge=""):
            points=[] if not pt else [dict(zip(("x","y"),coords(*pt,edge)),id=11)]
            session.send("Input.dispatchTouchEvent",{"type":kind,"touchPoints":points})
            page.wait_for_timeout(110)
        def drag(a,b,edge):
            send("touchStart",a,edge)
            send("touchMove",b,edge)
            send("touchEnd")
        # Change and move each control independently. The browser only sends player input.
        for i,(start,end) in enumerate([((168,773),(280,603)),((1528,797),(1275,447)),
                                        ((1288,830),(1260,756)),((1443,568),(1540,595))]):
            side="right-bottom" if i else "left-bottom"
            drag(start,end,side)
            tap(914,522,13,110);tap(854,635,13,110);tap(995,752,13,110)
        tap(690,385,13)
        capture("tuned")
        page.reload(wait_until="domcontentloaded",timeout=100000);ready()
        tap(345,621,2,600)
        tap(1275,447,wait=60,anchor="right-bottom");expect("s.flags&8")
        page.wait_for_timeout(930)
        tap(1540,595,wait=40,anchor="right-bottom");expect("s.flags&1")
        send("touchStart",(175,604),"left-bottom");expect("s.x<425")
        send("touchEnd")
        tap(1260,756,wait=55,anchor="right-bottom");expect("s.flags&2")
        capture("tuned-play")
        tap(1597,54,3);tap(1140,740,0);tap(1512,91,5);tap(333,670,13)
        tap(840,853,13);tap(1458,97,5);tap(1452,99,0);tap(344,627,2,1300)
        x=state()["x"]
        send("touchStart",(508,650),"left-bottom")
        page.wait_for_timeout(220)
        assert abs(state()["x"]-x)<3,state()
        send("touchMove",(650,650),"left-bottom")
        expect(f"s.x>{x+25}")
        send("touchEnd")
        page.wait_for_timeout(220)
        x=state()["x"]
        page.wait_for_timeout(200)
        assert abs(state()["x"]-x)<2
        assert not errors,errors
        print("PASS four draggable control positions, sliders, fixed mode, persistence, reset and free joystick")
    def two_thumbs():
        page.goto(url,wait_until="domcontentloaded",timeout=100000)
        ready()
        tap(340,624,2,700)
        walk(427)
        session=page.context.new_cdp_session(page) if engine!="webkit" else None
        def point(x,y,i=1):
            return dict(zip(("x","y"),coords(x,y,"left-bottom" if i==1 else "right-bottom")),id=i)
        def send(kind,*args):
            if session:
                session.send("Input.dispatchTouchEvent",{"type":kind,"touchPoints":list(args)})
                return
            # Playwright's WebKit has single taps only. Deliver the complete set
            # of synthetic touch contacts to the Unity canvas, never to game state.
            page.evaluate("""([kind,points])=>{
                const canvas=document.querySelector('canvas'),prev=window.testContacts||[];
                const current=points.map(({x,y,id})=>({identifier:id,target:canvas,
                    screenX:x,screenY:y,pageX:x,pageY:y,clientX:x,clientY:y,
                    radiusX:2,radiusY:2,force:1,rotationAngle:0}));
                const changed=kind==='touchEnd'?prev:kind==='touchStart'?
                    current.filter(t=>!prev.some(p=>p.identifier===t.identifier)):current;
                const event=new Event(kind.toLowerCase(),{bubbles:true,cancelable:true});
                Object.assign(event,{touches:current,targetTouches:current,changedTouches:changed});
                canvas.dispatchEvent(event);window.testContacts=current;
            }""",[kind,list(args)])
        home=point(168,773);up=point(168,643);down=point(168,900);left=point(38,773);jump=point(1528,797,2)
        send('touchStart',home);page.wait_for_timeout(70);send('touchMove',down)
        expect('(s.flags&4) && s.y>465',2200)
        expect('s.y===601 && !(s.flags&12)',2100)
        send('touchEnd');page.wait_for_timeout(135)
        send('touchStart',home);page.wait_for_timeout(85);send('touchMove',up)
        expect('(s.flags&4) && s.y<546',2200)
        print('Ascending',state())
        send('touchStart',up,jump)
        expect('(s.flags&12)===8 && s.y<490',1400)
        print('Released',state())
        for _ in range(8):
            page.wait_for_timeout(36)
            assert not state()['flags']&4,state()
        send('touchEnd')
        expect('!(s.flags&12)',2200)
        print('Landed',state())
        assert state()['y']==426,state()
        send('touchStart',home);page.wait_for_timeout(70);send('touchMove',down)
        expect('(s.flags&4) && s.y>480',1800)
        send('touchMove',left)
        expect('!(s.flags&4) && s.x<391',1700)
        send('touchEnd')
        expect('!(s.flags&12)',2000)
        print('Moved off the ladder',state())
        assert state()['y']==601 and state()['lives']==3 and not errors,(state(),errors)
        print("PASS two-thumb climb, jump with up held, no instant re-grab, landing and deliberate mid-ladder side exit")
    def recovery_test():
        page.goto(url,wait_until="domcontentloaded",timeout=100000)
        ready()
        capture("first-home")
        tap(350,625,2,1350)
        walk(309)
        page.keyboard.press("e")
        expect("(s.flags&1)!==0")
        page.wait_for_timeout(320)
        capture("first-split")
        tap(1597,54,3)
        tap(444,136,3)
        capture("hint")
        tap(451,685,3)
        capture("hint-map")
        tap(1280,760,2)
        climb(427,601,"s")
        climb(650,802,"s")
        # Wait in the ground patrol's lane. A real collision, never a test-only kill command.
        move("d")
        expect("s.page===4 && s.lives===0",55000)
        move(None)
        before=state()
        capture("out-of-lives")
        tap(813,744,2,680)
        expect("s.lives===-1")
        tap(1597,54,3);tap(1120,755,0)
        tap(355,619,4)
        assert state()["count"]==before["count"],state()
        tap(770,618,2,750)
        expect("s.lives===1")
        assert state()["score"]==before["score"] and state()["count"]==before["count"]
        tap(1597,54,3)
        page.reload(wait_until="domcontentloaded",timeout=90000)
        ready()
        tap(355,619,2,750)
        expect("s.lives===1")
        capture("continued-reload")
        move("d")
        expect("s.page===4 && s.lives===0",35000)
        move(None)
        tap(770,621,2,800)
        assert state()["lives"]==3 and state()["count"]==0, state()
        assert not errors,errors
        print("PASS first split input, pause hint, route map, practice, continued checkpoint after reload and no second continue")
    def ascent():
        page.goto(url,wait_until="domcontentloaded",timeout=90000)
        ready()
        tap(340,624,2,1450);capture("standard-lens")
        tap(1597,54,3);tap(1200,130,3);capture("pause-map")
        tap(1280,760,2);tap(1597,54,3);tap(840,746,5)
        tap(297,879,5);tap(730,883,5);capture("wide-settings")
        tap(1455,98,3);tap(768,622,2,730);capture("wide-lens")
        walk(310);climb(427,601,"s")
        tap(1597,54,3);tap(1194,133,3);capture("visited-map");tap(1250,760,2)
        assert abs(state()["y"]-601)<4 and not errors
        print("PASS camera settings, pause map, descent and resume")
    try:
        if "--guest-google" in sys.argv:
            guest_google();sys.exit(0)
        if "--recovery" in sys.argv:
            recovery_test();sys.exit(0)
        if "--player-safety" in sys.argv:
            player_safety();sys.exit(0)
        if "--crew-email" in sys.argv:
            crew_email();sys.exit(0)
        if "--crew-sync" in sys.argv:
            crew_sync();sys.exit(0)
        if "--crew" in sys.argv:
            crew();sys.exit(0)
        if "--ascent" in sys.argv:
            ascent();sys.exit(0)
        if "--two-thumbs" in sys.argv:
            two_thumbs();sys.exit(0)
        if "--devices" in sys.argv:
            devices();sys.exit(0)
        if "--lines" in sys.argv:
            transition_lines();sys.exit(0)
        if "--feedback" in sys.argv:
            feedback_test();sys.exit(0)
        if "--tune" in sys.argv:
            tune();sys.exit(0)
        if "--upgrade" in sys.argv:
            upgrade();sys.exit(0)
        if "--offline" in sys.argv:
            offline()
            sys.exit(0)
        if "--presentation" in sys.argv:
            presentation()
            sys.exit(0)
        if "--engagement" in sys.argv:
            campaign_hub();sys.exit(0)
        if "--cache-route" in sys.argv:
            cache_route();sys.exit(0)
        if "--tour" in sys.argv:
            tour()
            sys.exit(0)
        if "--finale" in sys.argv:
            finale()
            sys.exit(0)
        if "--soak" in sys.argv:
            resource_soak();sys.exit(0)
        if "--bench" in sys.argv:
            performance()
            sys.exit(0)
        if "--practice" in sys.argv:
            practice()
            sys.exit(0)
        if "--bridge" in sys.argv:
            bridge()
            sys.exit(0)
        if "--layout" in sys.argv:
            layouts()
            sys.exit(0)
        page.goto(url,wait_until="domcontentloaded",timeout=90000)
        ready()
        if "--hub" in sys.argv:
            crew_auth=join_crew()
            tap(1452,89,0,460)
        capture("home")
        tap(280,739,1);capture("levels")
        tap(1227,341,1)
        tap(1468,88,0);tap(1512,91,5);capture("settings")
        tap(500,552,5);tap(500,552,5)
        tap(350,678,13);capture("controls")
        tap(950,272,13);tap(710,281,13)
        tap(1467,96,5);tap(1467,96,0)
        tap(535,852,11);capture("locker")
        tap(232,390,11);tap(1330,359,11);capture("armor")
        tap(1460,93,0);tap(519,745,9);tap(827,834,12);capture("relay")
        tap(1460,93,0)
        tap(1045,90,14);tap(1015,292,7);tap(780,840,8);capture("medals")
        tap(808,825,8);tap(1282,825,8);capture("challenges")
        tap(1450,100,0);tap(1512,91,5);tap(1300,679,6);capture("training")
        tap(845,827,5);tap(1467,96,0);tap(338,623,2,650);capture("start")
        assert state()["lives"]==3 and state()["x"]==498
        if "--route" in sys.argv or "--hub" in sys.argv:
            first_clear()
            sys.exit(0)
        tap(1540,810,wait=20,anchor="right-bottom")
        expect("(s.flags&8)!==0",3000)
        capture("jump")
        page.wait_for_timeout(950)
        if engine!="webkit":
            session=page.context.new_cdp_session(page)
            def multi(*points):
                touches=[dict(zip(("x","y"),coords(*pt,"left-bottom")),id=i) for i,pt in enumerate(points)]
                session.send("Input.dispatchTouchEvent",{"type":"touchStart" if not multi.active else ("touchMove" if points else "touchEnd"),"touchPoints":touches})
                multi.active=bool(points)
            multi.active=False
            multi((235,768))
            page.wait_for_timeout(175)
            multi((122,768))
            expect("s.x<454")
            x,y=coords(1541,805,"right-bottom")
            session.send("Input.dispatchTouchEvent",{"type":"touchStart","touchPoints":[{"x":x,"y":y,"id":1}]})
            expect("s.x<445 && (s.flags&8)!==0",3500)
            multi()
            capture("multitouch")
        else:
            page.keyboard.down("a")
            expect("s.x<360")
            page.keyboard.up("a")
        page.wait_for_timeout(800)
        tap(1490,608,wait=60,anchor="right-bottom")
        expect("(s.flags&1)!==0")
        capture("echo")
        tap(1340,836,wait=70,anchor="right-bottom");expect("(s.flags&2)!==0")
        orient();capture("rotated")
        tap(770,628,2)
        tap(1590,64,3);capture("pause")
        last=state()
        page.reload(wait_until="domcontentloaded",timeout=90000)
        ready();capture("resume")
        tap(369,625,2,100)
        current=state()
        assert current["level"]==last["level"] and current["count"]==last["count"] and current["score"]==last["score"]
        tap(1590,64,3)
        tap(1139,746,0)
        tap(534,748,9);capture("daily")
        tap(1261,413,2,500);capture("challenge")
        tap(1594,67,3);tap(1140,750,0)
        tap(389,649,2);assert state()["level"]==1
        capture("restored")
        if "--all-vaults" in sys.argv:
            tap(1594,65,3);tap(1150,750,0)
            seen=set()
            for i in range(10):
                date=datetime.datetime(2026,1,1,tzinfo=datetime.timezone.utc)+datetime.timedelta(days=i)
                page.clock.set_fixed_time(date)
                tap(531,735,9)
                tap(1261,413,2,540)
                for part in range(1,6):
                    page.clock.set_fixed_time(date+datetime.timedelta(milliseconds=160*part))
                    page.wait_for_timeout(95)
                page.wait_for_timeout(520)
                n=state()["level"]
                seen.add(n)
                capture("vault-%02d"%n)
                tap(1591,47,3);tap(1140,748,0)
            assert seen==set(range(1,11)),seen
        assert not errors,errors[:4]
        print("PASS",engine,"landscape menus, manual jump, echo, dash, pause, reload, rotation and daily isolation")
    except Exception:
        print("Errors",errors[:4])
        if not page.is_closed():
            page.screenshot(path=out/"failure.png",scale="css",timeout=5000)
        raise
    finally:
        browser.close()
