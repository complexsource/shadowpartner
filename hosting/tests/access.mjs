// Runs only inside the disposable Linux service container. No public accounts or network providers.
import assert from 'node:assert/strict';
import http from 'node:http';
import {createHash,generateKeyPairSync,randomBytes} from 'node:crypto';
import {SignJWT} from 'jose';
const host='staging.echo.invalid',origin='https://'+host,issuer='https://age.example.invalid';
assert.equal(process.env.ECHO_ORIGIN,origin);
assert.equal(process.env.ECHO_ISOLATED_TEST,'1');
const {privateKey,publicKey}=generateKeyPairSync('rsa',{modulusLength:2048});
const bytes=n=>randomBytes(n).toString('hex').toUpperCase();
const operatorKey=bytes(32),operatorSeed=bytes(20);
const operatorDigest=createHash('sha256').update(operatorKey).digest('hex').toUpperCase();
Object.assign(process.env,{PORT:'3002',ECHO_ISOLATED_TEST:'0',ECHO_AGE_ISSUER:issuer,
 ECHO_AGE_PUBLIC_KEY_B64:Buffer.from(publicKey.export({type:'spki',format:'pem'})).toString('base64'),
 ECHO_APPROVED_MARKETS:'IN,GB',ECHO_SOCIAL_MARKETS:'IN',ECHO_EVENT_MARKETS:'IN',ECHO_ELIGIBILITY_RELEASE:'adults-v1',
 ECHO_OPERATORS:JSON.stringify([{id:'safety',digest:operatorDigest,roles:['security'],totpHex:operatorSeed}])});
let sent,rejectMail=false,testSends=0,testStatus=403;
Object.assign(process.env,{ECHO_EMAIL_PROVIDER:'gmail',ECHO_GMAIL_CLIENT_ID:'sender.invalid',
 ECHO_GMAIL_CLIENT_SECRET:bytes(24),ECHO_GMAIL_REFRESH_TOKEN:bytes(24),
 ECHO_EMAIL_SECRET:bytes(32),GOOGLE_CLIENT_ID:'test-id',GOOGLE_CLIENT_SECRET:bytes(24),
 APPLE_CLIENT_ID:'test-service',APPLE_CLIENT_SECRET:bytes(24)});
// Local issuer fixture. Exercise the real code exchange, signature, nonce and
// session checks without letting the container contact a provider.
const oauth=generateKeyPairSync('rsa',{modulusLength:2048});
let exchange=null;
globalThis.fetch=async (url,options)=>{
 const target=String(url);
 if(target==='https://oauth2.googleapis.com/token' && options.body.get('grant_type')==='refresh_token'){
   assert.equal(options.body.get('client_id'),process.env.ECHO_GMAIL_CLIENT_ID);
   return Response.json({token_type:'Bearer',access_token:'simulated',expires_in:3600,
     scope:'https://www.googleapis.com/auth/gmail.send'});
 }
 if(target==='https://gmail.googleapis.com/gmail/v1/users/me/messages/send'){
   assert.equal(options.headers.Authorization,'Bearer simulated');
   const raw=Buffer.from(JSON.parse(options.body).raw,'base64url').toString();
   assert.match(raw,/From: .*<echoheist@cxsource\.tech>/);
   sent={to:raw.match(/^To: (.+)$/m)[1],text:raw.split('\r\n\r\n')[1]};
   return rejectMail?Response.json({},{status:503}):Response.json({id:'sent'});
 }
 if(target==='https://gmail.googleapis.com/gmail/v1/users/echoheist%40cxsource.tech/messages/send'){
   assert.equal(options.headers.Authorization,'Bearer simulated');
   const mime=Buffer.from(JSON.parse(options.body).raw,'base64url').toString();
   assert.match(mime,/^To: echoheist@cxsource\.tech\r?$/m);
   assert.match(mime,/^Subject: Echo Heist delivery test EH-MAIL-[A-F0-9]{10}\r?$/m);
   assert.doesNotMatch(mime,/login code|sign-in code|^Cc:|^Bcc:/im);
   testSends++;
   return testStatus===200?Response.json({id:'test-receipt'}):Response.json({error:{message:'private details',
     details:[{reason:'SERVICE_DISABLED'}]}},{status:testStatus});
 }
 if(['https://www.googleapis.com/oauth2/v3/certs','https://appleid.apple.com/auth/keys'].includes(target)){
   return Response.json({keys:[{...oauth.publicKey.export({format:'jwk'}),kid:'test',alg:'RS256'}]});
 }
 const {name,params}=exchange,google=name==='Google',body=options.body;
 assert.equal(target,google?'https://oauth2.googleapis.com/token':'https://appleid.apple.com/auth/token');
 assert.equal(body.get('redirect_uri'),params.get('redirect_uri'));
 if(google)assert.equal(Buffer.from(hash(body.get('code_verifier')),'hex').toString('base64url'),params.get('code_challenge'));
 const nonce=body.get('code')==='mismatch'?bytes(32):params.get('nonce');
 const id_token=await new SignJWT({nonce,...exchange.claims}).setProtectedHeader({alg:'RS256',kid:'test'})
  .setSubject(exchange.subject||'qa-'+name).setIssuer(google?'https://accounts.google.com':'https://appleid.apple.com')
  .setAudience(params.get('client_id')).setIssuedAt().setExpirationTime('90s').sign(oauth.privateKey);
 return Response.json({id_token});
};
const {query,hash,now}=await import('./db.mjs');
const {staff,totp}=await import('./operators.mjs');
const operators=process.env.ECHO_OPERATORS;
delete process.env.ECHO_OPERATORS;
assert.deepEqual(staff(new URL('https://echoheist.cxsource.tech')),[]);
process.env.ECHO_OPERATORS='[]';
assert.throws(()=>staff(new URL('https://echoheist.cxsource.tech')));
process.env.ECHO_OPERATORS=operators;
console.log('PASS no public key-only fallback with missing or malformed operator settings');
const {changePolicy,policy}=await import('./launch.mjs');
const set=async (other={})=>changePolicy({revision:(await policy()).revision,reason:'Controlled adult eligibility test',
 settings:{accounts:true,social:false,events:false,countries:['IN','US'],minimumAge:18,...other}},'safety');
await set();
await import('./server.mjs');
let address=10;
function call(path,status=200,body=null,extra={},method=body?'POST':'GET'){
 return new Promise((resolve,reject)=>{
  const content=body==null?null:typeof body==='string'?body:JSON.stringify(body);
  const req=http.request({hostname:'127.0.0.1',port:3002,path,method,headers:{
   Host:host,Origin:origin,'X-Forwarded-Proto':'https','X-Forwarded-For':'192.0.2.'+address,'Content-Type':'application/json',
   ...(content===null?{}:{'Content-Length':Buffer.byteLength(content)}),...extra}},res=>{
   let raw='';res.on('data',chunk=>raw+=chunk);res.on('end',()=>{
    try{assert.equal(res.statusCode,status,path+' returned '+res.statusCode+' expected '+status);
     resolve({raw,h:res.headers,json:()=>JSON.parse(raw)});}catch(e){reject(e);}
   });
  });
  req.on('error',reject);req.end(content);
 });
}
const form={'Content-Type':'application/x-www-form-urlencoded'};
const testPath='/admin/data/mail-test';
const testWrite={'X-Echo-Admin':'1'};
await call(testPath,401);await call(testPath,401,{previous:null},testWrite);
const signed=await call('/admin/data/login',204,{key:operatorKey,code:totp(operatorSeed,Math.floor(now()/30))},testWrite);
const adminHeaders={...testWrite,Cookie:signed.h['set-cookie'][0].split(';')[0]};
assert.equal((await call(testPath,200,null,adminHeaders)).json().configured,true);
await call(testPath,403,{previous:null},{Cookie:adminHeaders.Cookie});
await call(testPath,400,{previous:null,to:'other@example.invalid'},adminHeaders);
const attempt=async previous=>(await call(testPath,200,{previous},adminHeaders)).json().last;
const failed=await attempt(null);
assert.equal(failed.outcome,'rejected');assert.equal(failed.detail,'delivery HTTP 403 · SERVICE_DISABLED');
assert.equal((await attempt(null)).reference,failed.reference);assert.equal(testSends,1);
await query('UPDATE admin_mail_test SET started=started-61');
testStatus=200;
const repeats=await Promise.all([attempt(failed.reference),attempt(failed.reference)]);
const saved=(await call(testPath,200,null,adminHeaders)).json().last;
assert.equal(saved.outcome,'accepted');assert.equal(testSends,2);
assert(repeats.every(r=>r.reference===saved.reference));
assert.equal((await attempt(null)).reference,saved.reference);assert.equal(testSends,2);
await query('DELETE FROM admin_mail_test');
testStatus=503;
const uncertain=await attempt(null);
assert.equal(uncertain.outcome,'unconfirmed');await attempt(uncertain.reference);assert.equal(testSends,3);
console.log('PASS MFA delivery check, fixed recipient, redacted rejection, explicit retry, concurrent claims and uncertain send protection');
const subject=bytes(16);
async function sign(fields){
 return new SignJWT(fields).setProtectedHeader({alg:'RS256'}).setSubject(subject).setIssuer(issuer).setAudience(origin)
  .setIssuedAt().setExpirationTime('90s').setJti(bytes(16)).sign(privateKey);
}
const decide=async (fields,status)=>call('/api/access/decision',status,{assertion:await sign(fields)});
async function enroll(){
 address++;
 const verifier=bytes(32),device=hash(verifier);
 const accessPage=await call('/access?device='+device);
 assert(accessPage.h['content-security-policy'].includes("form-action 'self' "+issuer+";"));
 await call('/access/begin',403,'device='+device+'&country=US&accept=yes',form);
 const start=await call('/access/begin',303,'device='+device+'&country=IN&accept=yes',form);
 const cookie=start.h['set-cookie'][0].split(';')[0];
 const nonce=new URL(start.h.location).searchParams.get('nonce');
 const proof={nonce,action:'verify',verified:true,adult:true,minimum_age:18,country:'IN'};
 for(const change of [{adult:false},{country:'US'},{minimum_age:13},{verified:false}])await decide({...proof,...change},403);
 await decide(proof,204);await decide(proof,403);
 const html=await call('/access/return',200,null,{Cookie:cookie});
 const code=html.raw.match(/<code>([0-9A-F]{20})<\/code>/)[1];
 assert(!(await call('/access/return',200,null,{Cookie:cookie})).raw.includes(code));
 await call('/api/access/activate',403,{code,verifier:bytes(32)});
 const {token,...access}= (await call('/api/access/activate',200,{code,verifier})).json();
 await call('/api/access/activate',403,{code,verifier});
 const auth={Authorization:'Bearer '+token};
 const status=(await call('/api/access/status',200,null,auth)).json();
 assert(status.active);
 for(const field of ['active','accountAccess','socialAccess','eventAccess','minimumAge'])assert.equal(access[field],status[field]);
 return auth;
}
for(const page of ['/privacy','/terms','/cookies','/community','/support','/delete-account/'])assert((await call(page)).raw.includes('Echo Heist'));
assert.deepEqual((await call('/api/access/status')).json().countries,['IN']);
await call('/api/access/decision',403,{assertion:'unverified'});
await call('/api/guest',403,{age:99,country:'IN'});
await call('/api/me',403);
const first=await enroll();
await call('/api/me',200,null,first);
await call('/api/guest/',403,{},first);
await call('/api/board?level=1&mode=1&kind=campaign',403,null,first);
await call('/api/checkin',403,{},first);
await set({social:true,events:true,overrides:{IN:{minimumAge:21,social:false,events:true}}});
const restricted=(await call('/access?device='+bytes(32))).raw;
assert(restricted.includes('IN · 21+'));
await set({social:true,events:true});
await call('/api/me',403,null,first);
await call('/api/privacy',200,null,first);
let second=await enroll();
for(const name of ['Google','Apple']){
 await call('/signin/'+name,403);
 const ticket=(await call('/api/auth/start',200,{name},second)).json().code;
 const start='/signin/'+name+'?start='+ticket;
 const redirect=await call(start,302);
 const params=new URL(redirect.h.location).searchParams;
 assert.equal(params.get('redirect_uri'),origin+'/callback/'+name);
 assert(params.get('state')&&params.get('nonce'));
 assert.equal(params.get('scope'),name==='Google'?'openid':null);
 if(name==='Google')assert.equal(params.get('code_challenge_method'),'S256');
 await call(start,403);
 const cookie=redirect.h['set-cookie'][0].split(';')[0];
 await call('/callback/'+name+'?code=bad&state=wrong',400,null,{Cookie:cookie});
 exchange={name,params};
 const callback='/callback/'+name+'?state='+params.get('state')+'&code=';
 await call(callback+'mismatch',401,null,{Cookie:cookie});
 const result=await call(callback+'test',200,null,{Cookie:cookie});
 const code=result.raw.match(/>([A-F0-9]{16})<\/strong>/)[1];
 await call(callback+'test',403,null,{Cookie:cookie});
 const linked=(await call('/api/provider',200,{code,restore:false},second)).json();
 second={Authorization:'Bearer '+linked.token};
 assert((await call('/api/me',200,null,second)).json()[name.toLowerCase()+'Linked']);
}
const msg={email:'qa@echo.invalid'};
await call('/api/email',403,msg);
await call('/api/email',400,{email:'invalid'},second);
rejectMail=true;
await call('/api/email',503,{email:'unavailable@echo.invalid'},second);
const undelivered=sent.text.match(/code is ([A-F0-9]{16})/)[1];
await call('/api/provider',400,{code:undelivered,restore:false},second);
rejectMail=false;
await call('/api/email',204,msg,second);
assert.equal(sent.to,msg.email);
await call('/api/email',429,msg,second);
const code=sent.text.match(/code is ([A-F0-9]{16})/)[1];
const other=await enroll();
const expiryMailbox={email:'expiry@echo.invalid'};
await call('/api/email',204,expiryMailbox,other);
const expiredCode=sent.text.match(/code is ([A-F0-9]{16})/)[1];
const [issued]=await query('SELECT expires,subject FROM sign_in_codes WHERE digest=?',[hash(expiredCode)]);
assert(issued.expires>now()+590 && issued.expires<=now()+600);
await query('UPDATE sign_in_codes SET expires=? WHERE digest=?',[now()-1,hash(expiredCode)]);
await call('/api/provider',400,{code:expiredCode,restore:false},other);
await query('UPDATE mail_cooldowns SET available=? WHERE recipient=?',[now()-1,issued.subject]);
await call('/api/email',204,expiryMailbox,other);
const replacedCode=sent.text.match(/code is ([A-F0-9]{16})/)[1];
await query('UPDATE mail_cooldowns SET available=? WHERE recipient=?',[now()-1,issued.subject]);
await call('/api/email',204,expiryMailbox,other);
await call('/api/provider',400,{code:replacedCode,restore:false},other);
await call('/api/provider',400,{code,restore:true},other);
const linked=(await call('/api/provider',200,{code,restore:false},second)).json();
await call('/api/me',403,null,second);
second={Authorization:'Bearer '+linked.token};
await call('/api/provider',400,{code,restore:false},second);
assert.equal((await call('/api/me',200,null,second)).json().emailLinked,true);
const savedProfile={Best:Array(30).fill(0),Gear:Array(6).fill(0),Unlocked:2,LegacyRuns:[],LegacyRoutes:[],LegacyMillis:[]};
await call('/api/save',204,savedProfile,{...second,'If-Match':'0'},'PUT');
await query('DELETE FROM mail_cooldowns');
await call('/api/email',204,{email:msg.email.toUpperCase()},other);
const recovered=(await call('/api/provider',200,{code:sent.text.match(/code is ([A-F0-9]{16})/)[1],restore:true},other)).json();
assert.equal(recovered.id,linked.id);
await call('/api/me',403,null,other);
const restoredSession={Authorization:'Bearer '+recovered.token};
const restoredSave=await call('/api/save',200,null,restoredSession);
assert.deepEqual(restoredSave.json(),savedProfile);
assert.equal((await call('/api/me',200,null,restoredSession)).json().revision,1);
console.log('PASS email expiry, replacement, address normalization and recovered cloud progress');
console.log('PASS simulated OAuth signature, nonce, state and linking, Gmail failure invalidation, link, cooldown, restore and replay rejection');
await call('/api/checkin',200,{},second);
await call('/api/board?level=1&mode=1&kind=campaign',200,null,second);
const choices=(await call('/api/privacy',200,null,second)).json();
await call('/api/privacy',200,{...choices,social:true,rankings:true},second,'PUT');
const peer=await enroll(),me=(await call('/api/me',200,null,peer)).json();
await call('/api/privacy',200,{...me.privacy,social:true,rankings:true},peer,'PUT');
await call('/api/friend',204,{action:'request',id:me.id},second);
await call('/api/friend',204,{action:'accept',id:linked.id},peer);
const version=(await call('/health')).json().rules;
await query("INSERT INTO scores(id,level,mode,kind,period,fast,version,points,ms,tape) VALUES(?,1,1,'campaign',0,0,?,300,8000,'sample')",[me.id,version]);
await call('/api/challenge',204,{id:linked.id,level:1,mode:1},peer);
const views=['/api/board?level=1&mode=1&kind=campaign&details=true','/api/friends','/api/challenges'];
for(const path of views)assert((await call(path,200,null,second)).json().rows.some(r=>r.id===me.id));
const replay='/api/ghost/'+me.id+'?level=1&mode=1';
await call(replay,200,null,second);
await query('UPDATE online_access SET expires=? WHERE session_hash=?',[now()-1,hash(peer.Authorization.slice(7))]);
for(const path of views)assert(!(await call(path,200,null,second)).json().rows.some(r=>r.id===me.id));
await call(replay,403,null,second);
await call('/api/friend',403,{action:'request',id:me.id},second);
await call('/api/account',204,null,peer,'DELETE');
console.log('PASS expiration hides existing scores, replay, challenges and friends from eligible peers');
await decide({action:'revoke'},204);
await call('/api/me',403,null,second);
assert.equal((await call('/api/privacy',200,null,second)).json().social,false);
await call('/api/account',204,null,second,'DELETE');
await call('/api/account',204,null,first,'DELETE');
console.log('PASS signed eligibility, region and age refusal, device binding, replay rejection, policy and sharing withdrawal, deletion');
address=92;
assert.equal((await call('/api/registration/status')).json().open,false);
await call('/api/registration/complete',503,{});
process.env.ECHO_PROFILE_REGISTRATION='reviewed';
process.env.ECHO_PROFILE_KEY=bytes(32);
const {ageOn}=await import('./registration.mjs');
assert.equal(ageOn('2012-02-29',new Date('2025-02-28T12:00:00Z')),12);
assert.equal(ageOn('2012-02-29',new Date('2025-03-01T00:00:00Z')),13);
assert.equal(ageOn('2012-02-30'),-1);
const guestKey=bytes(32),guest={guestKey,username:'Courier_Test',dob:'1997-02-28',fullName:'Test Courier'};
for(const invalid of [{username:'bad name'},{dob:'2024-01-01'},{dob:'1997-02-29'},{fullName:'<name>'}]){
  await call('/api/registration/complete',422,{...guest,...invalid});
}
await call('/api/registration/complete',204,guest);
await call('/api/registration/complete',204,guest);
await call('/api/registration/complete',409,{...guest,guestKey:bytes(32),username:'COURIER_TEST'});
assert.equal((await call('/api/registration/lookup',200,{guestKey:bytes(32)})).json().complete,false);
const [sealed]=await query('SELECT details,guest_digest FROM player_registration WHERE username=?',[guest.username]);
assert(!sealed.details.includes(guest.fullName) && !sealed.details.includes(guest.dob) && sealed.guest_digest!==guestKey);
assert.equal((await call('/api/registration/lookup',200,{guestKey})).json().dob,guest.dob);
await call('/api/google/start',503,{eligible:true});
process.env.ECHO_GOOGLE_PRIVATE_SAVES='1';
await call('/api/google/start',403,{eligible:false});
async function googleSaveLogin(){
 const start=(await call('/api/google/start',200,{eligible:true})).json();
 const redirect=await call('/signin/Google?start='+start.code,302);
 const params=new URL(redirect.h.location).searchParams;
 assert.equal(params.get('scope'),'openid email profile');
 exchange={name:'Google',params,subject:'personal-save-test'};
 const reply=await call('/callback/Google?code=test&state='+params.get('state'),200,null,{Cookie:redirect.h['set-cookie'][0].split(';')[0]});
 const code=reply.raw.match(/>([A-F0-9]{16})<\/strong>/)[1];
 await call('/api/google/finish',400,{code,verifier:bytes(32)});
 const session=(await call('/api/google/finish',200,{code,verifier:start.verifier})).json();
 await call('/api/google/finish',400,{code,verifier:start.verifier});
 return session;
}
const privateFirst=await googleSaveLogin(),privateAuth={Authorization:'Bearer '+privateFirst.token};
assert.equal(privateFirst.created,true);
const missing=(await call('/api/registration/lookup',200,{guestKey},privateAuth)).json();
assert.equal(missing.complete,false);assert.equal(missing.username,guest.username);
await call('/api/registration/complete',422,guest,privateAuth);
await call('/api/registration/complete',204,{...guest,email:'test@example.invalid'},privateAuth);
const registered=(await call('/api/registration/lookup',200,{},privateAuth)).json();
assert(registered.complete && !registered.emailVerified && registered.email==='test@example.invalid');
assert.equal((await call('/api/registration/lookup',200,{guestKey})).json().complete,false);
assert.equal((await call('/api/access/status',200,null,privateAuth)).json().socialAccess,false);
await call('/api/save',204,savedProfile,{...privateAuth,'If-Match':'0'},'PUT');
address=93;
const privateReturn=await googleSaveLogin(),privateBack={Authorization:'Bearer '+privateReturn.token};
assert.equal(privateReturn.created,false);assert.equal(privateReturn.id,privateFirst.id);
assert.deepEqual((await call('/api/save',200,null,privateBack)).json(),savedProfile);
await call('/api/save',409,savedProfile,{...privateBack,'If-Match':'0'},'PUT');
for(const endpoint of ['/api/board','/api/friends','/api/challenges'])await call(endpoint,403,null,privateBack);
await call('/api/guest',403,{},privateBack);
address=104;
const proof=bytes(32),profile={guestKey:proof,username:'Heist_Ace',age:13,fullName:'Asha Rao'};
for(const age of [0,12,121,16.5,'16'])await call('/api/registration/guest',422,{...profile,age});
const [attemptA,attemptB]=await Promise.all([call('/api/registration/guest',200,profile),call('/api/registration/guest',200,profile)]);
const member=attemptA.json(),memberAuth={Authorization:'Bearer '+member.token};
const secondGuest=attemptB.json();
await query('UPDATE sessions SET expires=? WHERE hash=?',[now()-1,hash(secondGuest.token)]);
await call('/api/access/status',401,null,{Authorization:'Bearer '+secondGuest.token});
assert.equal((await call('/api/registration/guest',200,{guestKey:proof})).json().id,member.id);
assert(member.id && member.id===attemptB.json().id);
assert.equal((await call('/api/registration/available',200,{username:'HEIST_ACE'})).json().available,false);
await call('/api/registration/guest',409,{...profile,guestKey:bytes(32),username:'HEIST_ACE'});
await call('/api/save',204,savedProfile,{...memberAuth,'If-Match':'0'},'PUT');
await call('/api/board',403,null,memberAuth);
assert.equal((await call('/api/me',200,null,memberAuth)).json().name,'Heist_Ace');
async function browserTicket(subject,platform='web',denied=false,claims={}){
  const start=(await call('/api/google/start',200,{eligible:true,age:13,platform})).json();
  const jump=await call('/signin/Google?start='+start.code,302);
  const params=new URL(jump.h.location).searchParams;
  assert.equal(params.get('prompt'),'select_account');
  exchange={name:'Google',params,subject,claims:{name:'Verified Courier',email:'fixture@example.invalid',email_verified:true,...claims}};
  const callback=await call('/callback/Google?'+(denied?'error=access_denied':'code=test')+'&state='+params.get('state'),platform==='web'?303:200,null,{Cookie:jump.h['set-cookie'][0].split(';')[0]});
  const location=platform==='web'?callback.h.location:callback.raw.match(/href="(echoheist:[^"]+)"/)[1];
  assert(location.startsWith(platform==='web'?origin+'/#echo-auth=':'echoheist://signin/complete#echo-auth='));
  return {code:location.split('=')[1],verifier:start.verifier};
}
assert.equal((await browserTicket('cancel','web',true)).code,'cancelled');
const otherTicket=await browserTicket('personal-save-test');
await call('/api/google/finish',409,{...otherTicket,guestKey:proof});
await call('/api/me',200,null,memberAuth);
const nativeTicket=await browserTicket('same-courier','native');
const upgraded=(await call('/api/google/finish',200,{...nativeTicket,guestKey:proof})).json();
assert.equal(upgraded.id,member.id);
await call('/api/google/finish',400,nativeTicket);
const upgradeAuth={Authorization:'Bearer '+upgraded.token};
assert.deepEqual((await call('/api/save',200,null,upgradeAuth)).json(),savedProfile);
const record=(await call('/api/registration/lookup',200,{},upgradeAuth)).json();
assert.equal(record.age,13);assert.equal(record.username,profile.username);assert.equal(record.fullName,profile.fullName);
assert(record.emailVerified && !Object.hasOwn(record,'dob'));
assert.equal((await query('SELECT COUNT(*) AS n FROM sessions WHERE hash=?',[hash(member.token)]))[0].n,0);
address=105;
const direct=(await call('/api/google/finish',200,await browserTicket('fresh-courier'))).json();
const directAuth={Authorization:'Bearer '+direct.token};
await call('/api/registration/complete',204,{age:32,username:'SkyAgent',fullName:'Edited',email:'changed@example.invalid'},directAuth);
const created=(await call('/api/registration/lookup',200,{},directAuth)).json();
assert.equal(created.fullName,'Verified Courier');assert.equal(created.email,'fixture@example.invalid');assert.equal(created.age,32);
address=106;
const unnamed=(await call('/api/google/finish',200,await browserTicket('missing-name','web',false,{name:''}))).json();
const unnamedAuth={Authorization:'Bearer '+unnamed.token};
await call('/api/registration/complete',422,{age:13,username:'NewMember',fullName:''},unnamedAuth);
await call('/api/registration/complete',409,{age:13,username:'skyagent',fullName:'New Member'},unnamedAuth);
await call('/api/registration/complete',204,{age:13,username:'NewMember',fullName:'New Member'},unnamedAuth);
assert.equal((await call('/api/registration/lookup',200,{},unnamedAuth)).json().fullName,'New Member');
await call('/api/google/finish',422,await browserTicket('unverified','web',false,{email_verified:false}));
await call('/api/account',204,null,unnamedAuth,'DELETE');
await call('/api/account',204,null,directAuth,'DELETE');
console.log('PASS registered guest retries and uniqueness, cloud save and social isolation, native and web Google returns, cancellation, link conflict, same-ID upgrade, single-use return and direct signup');
delete process.env.ECHO_GOOGLE_PRIVATE_SAVES;
await call('/api/save',403,null,privateBack);
await call('/api/account',204,null,privateBack,'DELETE');
assert.equal((await query('SELECT 1 FROM player_registration WHERE username=?',[guest.username])).length,0);
await call('/api/registration/complete',204,guest);
const eraseKey=bytes(32);
const erasable=(await call('/api/registration/guest',200,{...profile,guestKey:eraseKey,username:'Erase_Test'})).json();
delete process.env.ECHO_PROFILE_REGISTRATION;
await call('/api/registration/guest',204,{guestKey:eraseKey},{},'DELETE');
assert.equal((await query('SELECT id FROM players WHERE id=?',[erasable.id])).length,0);
await call('/api/registration/guest',204,{guestKey},{},'DELETE');
assert.equal((await query('SELECT 1 FROM player_registration WHERE username=?',[guest.username])).length,0);
console.log('PASS profile validation, leap years, case-insensitive uniqueness, confidential storage, missing Google fields, isolated guests, upgrade and deletion');
console.log('PASS opt-in Google sign-in, single-use device-bound code, private save, existing account restore, conflict and social isolation');
process.exit(0);
