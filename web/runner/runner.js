'use strict';
// Small articulated courier used while Unity decompresses. The native splash uses
// twelve poses from this same drawing; neither loader depends on game textures.
function drawCourier(c,phase){
  const tau=Math.PI*2, swing=Math.sin(phase*tau);
  c.save();c.clearRect(0,0,192,160);
  function pigment(x,y,x2,y2,a,b){const g=c.createLinearGradient(x,y,x2,y2);g.addColorStop(0,a);g.addColorStop(1,b);return g;}
  function oval(x,y,a,b,fill,angle=0){
    c.fillStyle=fill;c.beginPath();c.ellipse(x,y,a,b,angle,0,tau);c.fill();
  }
  function link(x,y,dx,dy,r,color){c.strokeStyle=color;c.lineWidth=r;c.lineCap='round';c.beginPath();c.moveTo(x,y);c.lineTo(dx,dy);c.stroke();}
  oval(92,145,40-Math.abs(swing)*7,4,'rgba(53,223,222,.18)');
  c.translate(0,-4*Math.abs(swing));
  function limb(p,front){
    const t=p*tau,s=Math.sin(t),k=Math.max(0,Math.cos(t)),x=91+s*16,y=115-k*5;
    const ankleX=89+s*30-k*20,ankleY=137-19*k;
    link(94,94,x,y,11,front?'#829bb3':'#35445f');
    oval(x,y,7,7,front?'#d2e0e7':'#52637d');
    link(x,y,ankleX,ankleY,9,front?'#758ca9':'#43516b');
    oval(ankleX+4,ankleY,12,6,front?'#58eee4':'#286778',-.12);
    const ex=98-s*19,ey=89+5*Math.cos(t);
    link(98,77,ex,ey,8,front?'#d3e6f2':'#475e78');
    link(ex,ey,ex+10,ey-10,7,front?'#95acbf':'#556e87');
    oval(ex+11,ey-11,5.5,6,front?'#f0ba63':'#997f5c');
  }
  limb(phase+.5,false);
  oval(95,87,14,21,pigment(80,68,107,101,'#e5f9ff','#556281'),.30);
  oval(95,94,13,5,'#1b304c',.18);
  c.fillStyle=pigment(45,65,91,75,'#ff6b35','#ffcf62');c.beginPath();c.moveTo(101,70);
  c.bezierCurveTo(76,80,61,55+swing*4,37,68+swing*7);
  c.bezierCurveTo(57,67+swing*5,74,88,99,77);c.fill();
  limb(phase,true);
  c.fillStyle=pigment(76,13,97,50,'#fff5da','#7c79a4');c.beginPath();c.moveTo(96,50);
  c.quadraticCurveTo(84,24,61,19);c.quadraticCurveTo(83,17,105,36);c.fill();
  oval(104,52,28,24,pigment(94,30,116,76,'#fff5dd','#939bb1'),.19);
  oval(114,54,19,18,'#15213b',.1);oval(118,54,5,9,'#3bf8e8',.27);
  oval(86,55,8,9,'#243753');oval(86,55,5.8,6.8,'#44f8ee');oval(86,55,3.6,4.6,'#42617e');
  link(101,32,115,36,2,'#fffbe9');c.restore();
}
window.echoPlayer=(()=>{
  const el=id=>document.getElementById(id);
  const frame=el('frame'), canvas=el('game');
  const authReturn=/^#echo-auth=(?:[A-F0-9]{16}|cancelled|failed)$/.test(location.hash)?location.href:'';
  if(authReturn)history.replaceState(history.state,'',location.pathname+location.search);
  let visibleSince=null,visibleMs=0;
  requestAnimationFrame(()=>{if(!document.hidden)visibleSince=performance.now();});
  document.addEventListener('visibilitychange',()=>{
    const time=performance.now();
    if(visibleSince!==null)visibleMs+=time-visibleSince;
    visibleSince=document.hidden?null:time;
  });
  function holdIntro(){
    return new Promise(resolve=>{
      function frame(time){
        if(visibleSince!==null && visibleMs+time-visibleSince>=5000)resolve();
        else requestAnimationFrame(frame);
      }
      requestAnimationFrame(frame);
    });
  }
  const courier=el('loading-runner');
  if(courier){
    const pen=courier.getContext('2d'),reduced=matchMedia('(prefers-reduced-motion: reduce)').matches;
    let last=-100;
    function animate(t){
      if(el('loading').hidden)return;
      if(!document.hidden && t-last>=40){drawCourier(pen,reduced ? .13 : t/640);last=t;}
      if(!reduced)requestAnimationFrame(animate);
    }
    animate(0);
  }
  let instance,audio,master,limiter,raw,bed,pending,enabled=false,airId=32,airGain=0;
  const effects=[], voices=new Set();
  const lengths=[0,7,11,16,21,14,8,25,32,24,12];
  const gaps=[0,0,0,0,0,53,0,0,70,93,58];
  function bank(bytes){
    raw=bytes;decode();
    return typeof navigator.vibrate==='function'?1:0;
  }
  // Mono PCM is shared with the native player. Decode once, even after an interruption.
  function decode(){
    if(!raw || !audio)return;
    const view=new DataView(raw.buffer,raw.byteOffset,raw.byteLength);
    const hz=view.getUint32(0,true), count=view.getUint32(4,true);
    let offset=8;
    for(let i=0;i<count;i++){
      const n=view.getUint32(offset,true);offset+=4;
      const buffer=audio.createBuffer(1,n,hz), data=buffer.getChannelData(0);
      for(let j=0;j<n;j++,offset+=2)data[j]=view.getInt16(offset,true)/32768;
      effects[i]=buffer;
    }
    raw=null;
  }
  function stop(voice){
    if(!voice)return;
    voice.source.onended=null;
    try{voice.source.stop();}catch{}
    voice.source.disconnect();voice.volume.disconnect();voice.balance?.disconnect();
    voices.delete(voice);
  }
  function play(id,gain,rate=1,pan=0,delay=0,loop=false){
    if(!effects[id])return;
    if(!loop && voices.size>=10)stop(voices.values().next().value);
    const source=audio.createBufferSource(),volume=audio.createGain();
    const balance=pan && audio.createStereoPanner?audio.createStereoPanner():null;
    const voice={source,volume,balance,id};
    source.buffer=effects[id];source.playbackRate.value=rate;source.loop=loop;
    volume.gain.value=loop?0:gain;
    source.connect(volume);
    if(balance){balance.pan.value=pan;volume.connect(balance).connect(master);}
    else volume.connect(master);
    source.onended=()=>stop(voice);
    if(!loop)voices.add(voice);
    source.start(audio.currentTime+delay);
    return voice;
  }
  function sync(){
    if(!audio)return;
    if(!enabled || document.hidden){
      pending=null;
      for(const voice of voices)stop(voice);
      stop(bed);bed=null;return;
    }
    if(audio.state!=='running')return;
    if(bed && (!airGain || bed.id!==airId)){stop(bed);bed=null;}
    if(airGain && !bed)bed=play(airId,airGain,1,0,0,true);
    if(bed)bed.volume.gain.setTargetAtTime(airGain,audio.currentTime,.055);
    if(pending){
      const {args,time}=pending;pending=null;
      if(performance.now()-time<240)play(...args);
    }
  }
  function mix(on,id,gain){
    enabled=!!on;airId=id;airGain=gain;
    sync();
  }
  function unlock(){
    const Context=window.AudioContext||window.webkitAudioContext;
    if(!Context || document.hidden || !enabled)return;
    try{
      if(!audio){
        audio=new Context({latencyHint:'interactive'});
        master=audio.createGain();limiter=audio.createDynamicsCompressor();
        limiter.threshold.value=-10;limiter.ratio.value=5;
        limiter.knee.value=9;limiter.attack.value=.003;limiter.release.value=.12;
        master.connect(limiter).connect(audio.destination);
        audio.onstatechange=sync;decode();
      }
      if(audio.state!=='running')audio.resume().then(sync).catch(()=>{});
      else if(pending || (airGain && !bed))sync();
    }catch{ /* Reattempt on the next trusted gesture. */ }
  }
  function feedback(id,gain,rate,pan,pulse,strength,delay){
    if(document.hidden)return;
    if(pulse && navigator.vibrate){
      const ms=Math.round(lengths[pulse]*(strength+2)/4);
      try{navigator.vibrate(gaps[pulse]?[ms,gaps[pulse],pulse===9?ms+6:(ms>>1)+2]:ms);}catch{}
    }
    if(!enabled || !gain)return;
    if(audio?.state==='running')play(id,gain,rate,pan,delay);
    else{
      pending={args:[id,gain,rate,pan,delay],time:performance.now()};
      unlock();
    }
  }
  function sleep(){
    pause();pending=null;
    if(audio){
      stop(bed);bed=null;
      for(const voice of voices)stop(voice);
      audio.suspend().catch(()=>{});
    }
    try{navigator.vibrate?.(0);}catch{}
  }
  function pause(){if(instance)instance.SendMessage('Echo Heist','Suspend');}
  function fit(){
    const s=getComputedStyle(document.body);
    // WebKit can report the old visual viewport for the first frames after rotation.
    const vw=innerWidth, vh=innerHeight;
    const w=Math.max(1,vw),h=Math.max(1,vh);
    // The canvas paints under the cutouts. Only Unity's interaction layer uses the insets.
    window.echoInsets=[parseFloat(s.paddingLeft)/w,parseFloat(s.paddingTop)/h,
                       parseFloat(s.paddingRight)/w,parseFloat(s.paddingBottom)/h];
    frame.style.width=w+'px';frame.style.height=h+'px';
    el('rotate').hidden=vw>=vh;
    if(vw<vh)pause();
  }
  function failed(err){
    console.error(err);el('loading').hidden=false;
    el('message').textContent='Could not load the vault. Check your connection and WebGL 2 support.';
    el('reload').hidden=false;
  }
  function boot(source,config){
    let settle,w=innerWidth,h=innerHeight;
    function resize(){
      w=innerWidth;h=innerHeight;
      fit();clearTimeout(settle);settle=setTimeout(fit,260);
    }
    resize();addEventListener('resize',resize);
    // Budget the backing store on tablet-size and high-density touch displays.
    if(navigator.maxTouchPoints){
      const width=Math.max(innerWidth,innerHeight);
      config.devicePixelRatio=Math.min(config.devicePixelRatio,Math.max(1,1720/Math.max(1,width)));
    }
    window.visualViewport?.addEventListener('resize',resize);
    matchMedia('(orientation:portrait)').addEventListener('change',resize);
    addEventListener('orientationchange',resize);
    setInterval(()=>{if(!document.hidden && (w!==innerWidth || h!==innerHeight))resize();},500);
    document.addEventListener('visibilitychange',()=>{
      if(document.hidden)sleep();
      else resize();
    });
    addEventListener('pageshow',resize);
    addEventListener('pagehide',sleep);addEventListener('blur',pause);
    for(const type of ['touchstart','touchend','pointerdown','pointerup','click','keydown'])addEventListener(type,unlock,{capture:true,passive:true});
    canvas.addEventListener('contextmenu',e=>e.preventDefault());
    el('reload').onclick=()=>location.reload();
    // Start caching after first paint so the initial download stays on the critical path.
    function cachePlayer(){
      if(!('serviceWorker' in navigator) || !isSecureContext)return;
      // The Unity loader can stay identical when levels or gameplay code change.
      const files=[source,config.dataUrl,config.frameworkUrl,config.codeUrl];
      const ids=files.map(file=>/Build\/([a-f0-9]{32})\./.exec(file)?.[1]);
      if(ids.some(id=>!id))return;
      const shell=document.querySelector('script[src*="runner.js?v="]')?.src;
      if(!shell)return;
      const build=ids.sort().join('-')+'-'+new URL(shell).searchParams.get('v');
      navigator.serviceWorker.register('./offline.js?v='+build,{scope:'./',updateViaCache:'none'})
        .catch(()=>{ /* Storage may be restricted. The online player remains available. */ });
    }
    const script=document.createElement('script');script.src=source;script.onerror=failed;
    script.onload=async()=>{
      // Unity uses a blocking alert for browsers without Web Audio. Keep the game playable.
      const original=window.alert;
      let silent=false;
      function unityAlert(message){
        if(message==='Web Audio API is not supported in this browser'){silent=true;return;}
        original.call(window,message);
      }
      window.alert=unityAlert;
      try{
        instance=await createUnityInstance(canvas,config,n=>{
          document.querySelector('progress').value=n;
          const stage=n>.88?'Opening the vault':n>.35?'Preparing the rooftop':'Loading the city';
          if(el('message').textContent!==stage)el('message').textContent=stage;
        });
        await holdIntro();
        el('loading').hidden=true;canvas.focus({preventScroll:true});fit();cachePlayer();
        if(silent){
          const notice=document.createElement('div');
          notice.className='audio-notice';notice.setAttribute('role','status');
          notice.textContent='Audio unavailable on this browser';
          frame.appendChild(notice);setTimeout(()=>notice.remove(),2600);
        }
      }catch(err){failed(err);}
      finally{if(window.alert===unityAlert)window.alert=original;}
    };
    document.head.appendChild(script);
  }
  // A synchronous prompt can re-enter the Unity player loop in mobile WebKit.
  // Return the completed value once, on the next normal Unity update.
  let answer=null;
  function readEntry(){const result=answer;answer=null;return result;}
  function ask(action,caption,text=''){
    if(document.getElementById('crew-entry'))return;
    answer=null;
    const box=document.createElement('dialog'),share=action==='share';
    box.id='crew-entry';
    box.setAttribute('aria-labelledby','crew-caption');
    box.innerHTML='<form><small>ECHO HEIST</small><label id="crew-caption" for="crew-value"></label>'+
      '<input id="crew-value" autofocus spellcheck="false" autocapitalize="off" autocorrect="off">'+
      '<div><button type="button">Cancel</button><button type="submit">Continue</button></div></form>';
    box.querySelector('label').textContent=caption;
    const input=box.querySelector('input'),cancel=box.querySelector('[type=button]');
    const formField=['age','fullName','username','dob','profileEmail'].includes(action);
    input.type=action==='email'||action==='profileEmail'?'email':action==='dob'?'date':formField||share||action==='name'||action==='friend'?'text':'password';
    if(action==='age')input.inputMode='numeric';
    input.autocomplete=input.type==='password'?'one-time-code':action==='email'?'email':'off';
    input.maxLength=input.type==='email'?254:action==='fullName'?80:action==='username'?20:action==='age'?3:action==='name'?16:40;
    input.required=!share;
    input.value=text;
    if(share){
      input.readOnly=true;
      cancel.hidden=true;
      box.querySelector('[type=submit]').textContent='Done';
    }
    function finish(value){
      input.value='';
      box.close();box.remove();
      if(!share)answer=value;
      canvas.focus({preventScroll:true});
    }
    cancel.onclick=()=>finish('');
    box.oncancel=e=>{e.preventDefault();finish('');};
    box.querySelector('form').onsubmit=e=>{e.preventDefault();finish(input.value.trim());};
    for(const type of ['keydown','keyup','pointerdown','pointerup','touchstart','touchend'])
      box.addEventListener(type,e=>e.stopPropagation());
    document.body.appendChild(box);
    box.showModal();
    if(share)input.select();
  }
  function openPage(value){
    const target=new URL(value,location.href);
    if(target.protocol!=='https:' && target.origin!==location.origin)return;
    if(target.pathname==='/signin/Google' && /^[A-F0-9]{64}$/.test(target.searchParams.get('start')||'')){
      setTimeout(()=>location.assign(target.href),0);return;
    }
    // WebKit can synchronously deliver a new Unity frame during window.open.
    // Let the current frame finish before changing tabs.
    setTimeout(()=>{
      const tab=window.open('about:blank','_blank');
      if(tab){
        tab.opener=null;
        tab.location.replace(target.href);
        return;
      }
      // A real link also works when the browser requires another user gesture.
      if(document.getElementById('crew-entry'))return;
      const box=document.createElement('dialog');
      box.id='crew-entry';
      box.innerHTML='<small>ECHO HEIST / CREW</small><label>Open in a new tab</label>'+
        '<a target="_blank" rel="noopener noreferrer">Continue</a><div><button type="button">Back to game</button></div>';
      const link=box.querySelector('a');
      link.href=target.href;
      link.textContent='Continue to '+target.hostname;
      box.onclose=()=>{box.remove();canvas.focus({preventScroll:true});};
      box.querySelector('button').onclick=()=>box.close();
      link.onclick=()=>setTimeout(()=>box.close(),0);
      document.body.appendChild(box);box.showModal();
    },0);
  }
  return {authReturn,boot,feedback,bank,mix,ask,readEntry,openPage,status:{}};
})();
