mergeInto(LibraryManager.library, {
  EchoInset: function (edge) {
    return window.echoInsets ? window.echoInsets[edge] : 0;
  },
  EchoReport: function (p,l,s,c,x,y,f,h) {
    var state=window.echoPlayer.status;
    state.page=p;state.level=l;state.score=s;state.count=c;state.x=x;state.y=y;state.flags=f;state.lives=h;
  },
  $echoAlloc: function(str){
    var size=lengthBytesUTF8(str)+1;
    var ptr=_malloc(size);
    stringToUTF8(str,ptr,size);return ptr;
  },
  EchoDeviceSecret__deps: ['$echoAlloc'],
  EchoDeviceSecret: function(){
    if(!window.isSecureContext || !window.crypto)return echoAlloc("");
    var bytes=window.crypto.getRandomValues(new Uint8Array(32)), hex="";
    for(var i=0;i<bytes.length;i++)hex+=("0"+bytes[i].toString(16)).slice(-2);
    return echoAlloc(hex.toUpperCase());
  },
  EchoReturnLink__deps: ['$echoAlloc'],
  EchoReturnLink: function(){return echoAlloc(window.echoPlayer.authReturn||"");},
  EchoServer__deps: ['$echoAlloc'],
  EchoAccess__deps: ['$echoAlloc'],
  EchoReadEntry__deps: ['$echoAlloc'],
  EchoServer: function(){
    var url=window.echoHub?location.origin:"";
    return echoAlloc(url);
  },
  EchoAccess: function(k,v,write){
    var key=UTF8ToString(k);
    if(write)localStorage.setItem(key,UTF8ToString(v));
    return echoAlloc(localStorage.getItem(key)||"");
  },
  OpenGamePage: function(url){
    window.echoPlayer.openPage(UTF8ToString(url));
  },
  EchoAsk: function(action,caption,initial){
    window.echoPlayer.ask(UTF8ToString(action),UTF8ToString(caption),UTF8ToString(initial));
  },
  EchoReadEntry: function(){
    var value=window.echoPlayer.readEntry();
    return value===null?0:echoAlloc(value);
  },
  EchoShare: function(message){
    var value=UTF8ToString(message);
    var fallback=function(){ window.echoPlayer.ask("share","Copy to share",value); };
    if(navigator.share)navigator.share({text:value}).catch(function(e){if(e.name!=="AbortError")fallback();});
    else fallback();
  },
  EchoBank: function(ptr,size) {
    return window.echoPlayer.bank ? window.echoPlayer.bank(HEAPU8.slice(ptr,ptr+size)) : 0;
  },
  EchoMix: function(enabled,bed,gain) {
    if(window.echoPlayer.mix) window.echoPlayer.mix(enabled,bed,gain);
  },
  EchoFeedback: function(effect,gain,rate,pan,pulse,strength,delay) {
    if(window.echoPlayer.bank) window.echoPlayer.feedback(effect,gain,rate,pan,pulse,strength,delay);
  }
});
