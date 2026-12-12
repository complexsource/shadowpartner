import {guestSaveSession,registrationOpen} from './registration.mjs';
// Only a reviewed external verifier can sign an admission. Never trust a client age or IP.
import {createPublicKey} from 'node:crypto';
import {jwtVerify} from 'jose';
import {staff} from './operators.mjs';
import {setSharing} from './sharing.mjs';
import {Router,urlencoded} from 'express';
import {check,hash,key,login,now,query,transaction} from './db.mjs';

// Additional two-letter territories must be reviewed separately before activation.
const extras=(process.env.ECHO_EXTRA_MARKETS||'').split(',').filter(s=>/^[A-Z]{2}$/.test(s));
export const markets=[...new Set(['IN','US','GB','CA','AU',...extras])];
// Publisher rollout is separate from verified-adult access. These sessions can only back up solo progress.
export const googleSavesOpen=()=>process.env.ECHO_GOOGLE_PRIVATE_SAVES==='1' && !!process.env.GOOGLE_CLIENT_ID && !!process.env.GOOGLE_CLIENT_SECRET;
export async function googleSaveSession(req){
  const token=req.get('authorization')?.match(/^Bearer ([A-F0-9]{64})$/)?.[1];
  if(!token)return false;
  const rows=await query('SELECT 1 FROM google_save_sessions g JOIN sessions s ON s.hash=g.session_hash WHERE s.hash=? AND s.expires>?',[hash(token),now()]);
  return rows.length>0;
}
const hex=(v,n=64)=>typeof v==='string'&&v.length===n&&/^[A-F0-9]+$/.test(v);
const notice=1,issuer=process.env.ECHO_AGE_ISSUER;
function settings(){
  try{
    const url=new URL(issuer);
    const approved=(process.env.ECHO_APPROVED_MARKETS||'').split(',');
    if(url.protocol!=='https:'||url.origin!==issuer||!approved.every(c=>markets.includes(c))||
       !process.env.ECHO_OPERATORS||process.env.ECHO_ELIGIBILITY_RELEASE!=='adults-v1')return null;
    const publicKey=createPublicKey(Buffer.from(process.env.ECHO_AGE_PUBLIC_KEY_B64,'base64'));
    if(!staff(new URL(process.env.ECHO_ORIGIN)).some(u=>u.totpHex&&u.roles.includes('security')))return null;
    if(publicKey.asymmetricKeyType!=='rsa'||publicKey.asymmetricKeyDetails.modulusLength<2048)return null;
    return {publicKey,approved};
  }catch{return null;}
}
const config=settings();
export function effective(p){
  const countries=p.countries.filter(c=>config?.approved.includes(c));
  const accountAccess=p.accounts && countries.length>0;
  const socialMarkets=(process.env.ECHO_SOCIAL_MARKETS||'').split(',');
  const eventMarkets=(process.env.ECHO_EVENT_MARKETS||'').split(',');
  const rules=Object.fromEntries(countries.map(c=>{
    const region=p.overrides?.[c];
    return [c,{minimumAge:Math.max(p.minimumAge,region?.minimumAge||18),
      social:accountAccess&&p.social&&region?.social!==false&&socialMarkets.includes(c),
      events:accountAccess&&p.events&&region?.events!==false&&eventMarkets.includes(c)}];
  }));
  return {accountAccess,socialAccess:countries.some(c=>rules[c].social),eventAccess:countries.some(c=>rules[c].events),
    countries,rules,minimumAge:p.minimumAge,revision:p.revision,advertising:false,purchases:false};
}
function valid(grant,p){
  return p.accountAccess && grant && p.countries.includes(grant.country) && grant.threshold>=p.rules[grant.country].minimumAge &&
    grant.notice===notice && grant.expires>now() && grant.revision===p.revision && grant.authority===hash(issuer);
}
export async function admission(req,p){
  const bearer=req.get('authorization')?.match(/^Bearer ([A-F0-9]{64})$/)?.[1];
  if(!bearer||!p.accountAccess)return null;
  const [grant]=await query('SELECT a.* FROM online_access a JOIN sessions s ON s.hash=a.session_hash WHERE a.session_hash=? AND s.expires>?',[hash(bearer),now()]);
  return valid(grant,p)?grant:null;
}
// Only players with a current social grant may appear to another player.
// A pause, age change or expiration hides past displays without erasing progress.
export function socialAudience(p){
  const stamp=now(),args=[stamp,stamp,p.revision,notice,hash(issuer)];
  const filters=[];
  for(const [country,rule] of Object.entries(p.rules)){
    if(!rule.social)continue;
    filters.push('(g.country=? AND g.threshold>=?)');
    args.push(country,rule.minimumAge);
  }
  if(!filters.length)return {sql:'0',args:[]};
  return {sql:`EXISTS (SELECT 1 FROM sessions u JOIN online_access g ON g.session_hash=u.hash
    WHERE u.id=p.id AND u.expires>? AND g.expires>? AND g.revision=? AND g.notice=? AND g.authority=?
    AND (${filters.join(' OR ')}))`,args};
}
export async function bindSession(q,token,g){
  if(!g)return;
  await q('INSERT INTO online_access(session_hash,subject,authority,country,threshold,revision,notice,expires) VALUES(?,?,?,?,?,?,?,?)',
    [hash(token),g.subject,g.authority,g.country,g.threshold,g.revision,g.notice,g.expires]);
}
const cookie='__Host-EchoCheck',opts={secure:true,httpOnly:true,sameSite:'lax',path:'/'};
function cookieHash(req){
  const secret=req.get('cookie')?.split(/;\s*/).find(s=>s.startsWith(cookie+'='))?.slice(cookie.length+1);
  check(hex(secret),403);return hash(secret);
}
export function documentHead(title){
  return `<!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
<title>${title} | Echo Heist</title>
<style>
*{box-sizing:border-box}html{color-scheme:dark;background:#061328}body{margin:0;min-height:100vh;background:radial-gradient(ellipse at 80% -18%,#13465d,transparent 52%),#061328;color:#d5e2ef;font:1.03rem/1.65 system-ui,sans-serif}
main{max-width:47rem;margin:auto;padding:clamp(22px,5vw,60px) max(22px,env(safe-area-inset-left)) 70px;overflow-wrap:anywhere}
header{display:flex;align-items:center;justify-content:space-between;gap:12px;border-bottom:1px solid #39546b;padding-bottom:16px;font-weight:800;letter-spacing:.07em;color:white}
small,footer{color:#a2bcd1;font-size:.88rem}h1,h2{color:#fff;line-height:1.14;letter-spacing:-.03em}h1{font-size:clamp(2rem,6vw,3.3rem);margin:36px 0 16px}h2{font-size:1.42rem;margin-top:30px}
strong,a{color:#75ead7}a{text-underline-offset:4px}a:hover{color:white}input,select,button{max-width:100%;border:1px solid #68839b;background:#11263c;border-radius:.65rem;padding:.85rem;font:inherit}input[type=password]{width:100%}input[type=checkbox]{width:1.2rem;height:1.2rem;vertical-align:middle}
button{background:#ffc859;border:none;color:#091328;font-weight:750;cursor:pointer}button:hover{background:#ffdd96}button:focus-visible,input:focus-visible,a:focus-visible{outline:3px solid #9affeb;outline-offset:4px}
label{display:block;margin:1em 0}form,nav{padding:clamp(16px,3vw,25px);margin:26px 0 15px;border:1px solid #385770;background:#0a2037;border-radius:19px}nav{display:flex;flex-wrap:wrap;gap:10px 19px}code{color:#ffc859;font-size:1.35rem}
</style><main><header><span>ECHO <strong>HEIST</strong></span><small>CXSOURCE</small></header><h1>${title}</h1>`;
}
export function screen(res,heading,body,verification=false){
  const destination=verification&&config?' '+issuer:'';
  res.set({'Content-Security-Policy':"default-src 'none'; style-src 'unsafe-inline'; frame-ancestors 'none'; form-action 'self'"+destination+"; base-uri 'none'",
    'Cache-Control':'no-store','X-Robots-Tag':'noindex, nofollow'}).type('html').send(documentHead(heading)+body+'</main></html>');
}
export function accessRoutes(backend,policy,limit){
  const r=Router(),status=async()=>effective(await policy());
  const form=urlencoded({extended:false,limit:1024,parameterLimit:5});
  const unavailable=res=>screen(res,'Play as a guest','<p>Online access is unavailable. Your campaign and rewards stay on this device. Return to the game to keep playing.</p>');
  r.get('/api/access/status',limit(30),async(req,res)=>{
    // An expired private session must prompt device recovery. An inactive
    // eligibility policy is a different state and can still have a valid session.
    const token=req.get('authorization')?.match(/^Bearer ([A-F0-9]{64})$/)?.[1];
    if(token)check((await query('SELECT 1 FROM sessions WHERE hash=? AND expires>?',[hash(token),now()])).length,401);
    if(await guestSaveSession(req))return res.json({accountAccess:registrationOpen(),active:registrationOpen(),minimumAge:13,socialAccess:false,eventAccess:false,competitionReview:false});
    if(await googleSaveSession(req)){
      const active=googleSavesOpen();
      const p=await status();
      const [profile]=await query('SELECT 1 FROM sessions s JOIN player_registration r ON r.player_id=s.id WHERE s.hash=?',[hash(req.get('authorization').slice(7))]);
      return res.json({accountAccess:active,active,competitionReview:!!profile && p.accountAccess,minimumAge:13,countries:[],socialAccess:false,eventAccess:false});
    }
    const p=await status();
    const g=await admission(req,p),rule=g&&p.rules[g.country];
    res.json({accountAccess:p.accountAccess,active:!!g,minimumAge:rule?.minimumAge??p.minimumAge,countries:p.countries,
      socialAccess:!!rule?.social,eventAccess:!!rule?.events});
  });
  r.get('/access',limit(20),async(req,res)=>{
    const p=await status();
    if(!p.accountAccess)return unavailable(res);
    const device=req.query.device;check(hex(device));
    screen(res,'Choose how to play','<p>Keep playing offline for free without an account. Online accounts are available only to verified adults aged '+p.minimumAge+' or older in approved markets.</p>'+
      '<p>Our age service returns an age threshold, country and private reference. Echo Heist does not ask for a birth date or ID image. Friends and rankings start off.</p>'+
      '<form method="post" action="/access/begin"><input type="hidden" name="device" value="'+device+'">'+
      '<label>Country or region <select name="country" required><option value="">Choose</option>'+p.countries.map(c=>'<option value="'+c+'">'+c+' · '+p.rules[c].minimumAge+'+</option>').join('')+'</select></label>'+
      '<label><input type="checkbox" required name="accept" value="yes"> I have read the <a target="_blank" href="/privacy">privacy notice</a> and accept the <a target="_blank" href="/terms">terms</a>.</label><button>Continue to age check</button></form><p>Close this window to stay offline.</p>',true);
  });
  r.post('/access/begin',limit(8),form,async(req,res)=>{
    const p=await status(),{device,country,accept}=req.body||{};
    check(p.accountAccess&&req.headers.origin===backend.origin&&accept==='yes'&&hex(device)&&p.countries.includes(country),403);
    const nonce=key(),secret=key(),threshold=p.rules[country].minimumAge;
    await query('INSERT INTO access_checks(nonce,browser,device,country,threshold,revision,notice,expires) VALUES(?,?,?,?,?,?,?,?)',
      [hash(nonce),hash(secret),device,country,threshold,p.revision,notice,now()+600]);
    const params=new URLSearchParams({nonce,country,minimum_age:String(threshold),return_uri:backend.origin+'/access/return'});
    res.cookie(cookie,secret,{...opts,maxAge:600000}).redirect(303,issuer+'/verify?'+params);
  });
  // Back-channel notification. No proof, bearer or personal data goes into a URL.
  r.post('/api/access/decision',limit(100),async(req,res)=>{
    check(config && typeof req.body?.assertion==='string'&&req.body.assertion.length<8192,403);
    let claim;
    try{
      ({payload:claim}=await jwtVerify(req.body.assertion,config.publicKey,{issuer,audience:backend.origin,
        algorithms:['RS256'],maxTokenAge:'120s',requiredClaims:['iat','exp','sub','jti']}));
    }catch{check(false,403);}
    check(typeof claim.sub==='string'&&claim.sub.length>=8&&claim.sub.length<=256&&claim.exp<=claim.iat+120,403);
    const subject=hash(issuer+'|'+claim.sub);
    if(claim.action==='revoke'){
      await transaction(async q=>{
        await q('INSERT INTO access_revocations(subject,revoked) VALUES(?,?) ON DUPLICATE KEY UPDATE revoked=GREATEST(revoked,VALUES(revoked))',[subject,now()]);
        const affected=await q('SELECT DISTINCT s.id FROM sessions s JOIN online_access a ON s.hash=a.session_hash WHERE a.subject=?',[subject]);
        for(const {id} of affected)await setSharing(q,id,null);
        await q('DELETE FROM access_checks WHERE subject=?',[subject]);
        await q('DELETE FROM online_access WHERE subject=?',[subject]);
      });
      return res.sendStatus(204);
    }
    check(claim.action==='verify'&&hex(claim.nonce)&&claim.verified===true&&claim.adult===true&&
      Number.isInteger(claim.minimum_age)&&claim.minimum_age>=18&&claim.minimum_age<=21&&markets.includes(claim.country),403);
    const result=await query('UPDATE access_checks SET subject=?,confirmed=? WHERE nonce=? AND country=? AND threshold<=? AND expires>? AND subject IS NULL AND NOT EXISTS (SELECT 1 FROM access_revocations WHERE subject=? AND revoked>=?)',
      [subject,claim.iat,hash(claim.nonce),claim.country,claim.minimum_age,now(),subject,claim.iat]);
    check(result.affectedRows===1,403);res.sendStatus(204);
  });
  r.get('/access/return',limit(30),async(req,res)=>{
    const browser=cookieHash(req),code=key(10);
    const result=await query('UPDATE access_checks SET ticket=?,expires=LEAST(expires,?) WHERE browser=? AND subject IS NOT NULL AND expires>? AND ticket IS NULL',
      [hash(code),now()+180,browser,now()]);
    if(!result.affectedRows)return screen(res,'Check not completed','<p>If your verification just completed, refresh this page. Otherwise return to guest play. A code can only be shown once.</p>');
    res.clearCookie(cookie,opts);
    screen(res,'Return to your game','<p>Enter this code on the device that started the check within three minutes.</p><code>'+code+'</code><p>Keep it private. A new check cancels use of this code on your device.</p>');
  });
  r.post('/api/access/activate',limit(8),async(req,res)=>{
    const {code,verifier}=req.body||{};
    check(hex(code,20)&&hex(verifier),403);
    const bearer=req.get('authorization')?.match(/^Bearer ([A-F0-9]{64})$/)?.[1];
    const result=await transaction(async q=>{
      const p=effective(await policy(q,true));
      check(p.accountAccess,403);
      const [g]=await q('SELECT * FROM access_checks WHERE ticket=? AND device=? FOR UPDATE',[hash(code),hash(verifier)]);
      check(g&&g.confirmed&&valid({...g,authority:hash(issuer)},p),403);
      const [revoked]=await q('SELECT revoked FROM access_revocations WHERE subject=? FOR UPDATE',[g.subject]);
      check(!revoked||revoked.revoked<g.confirmed,403);
      await q('DELETE FROM access_checks WHERE ticket=?',[hash(code)]);
      let id;
      if(bearer){
        const [s]=await q('SELECT id FROM sessions WHERE hash=? AND expires>? FOR UPDATE',[hash(bearer),now()]);
        check(s,401);id=s.id;
        check(!(await q('SELECT 1 FROM guest_save_sessions WHERE session_hash=?',[hash(bearer)])).length,403);
        const [privateSave]=await q('SELECT 1 FROM google_save_sessions WHERE session_hash=?',[hash(bearer)]);
        if(privateSave)check((await q('SELECT 1 FROM player_registration WHERE player_id=?',[id])).length,403);
        await q('DELETE FROM sessions WHERE hash=?',[hash(bearer)]);
      }else{
        id=key(8);
        await q('INSERT INTO players(id,name,created,lastSeen) VALUES(?,?,?,?)',[id,'Runner '+id.slice(0,4),now(),now()]);
      }
      const session=await login(q,id);
      await bindSession(q,session.token,{...g,authority:hash(issuer),expires:now()+30*86400});
      const rule=p.rules[g.country];
      return {...session,active:true,accountAccess:true,minimumAge:rule.minimumAge,
        socialAccess:rule.social,eventAccess:rule.events};
    });
    res.json(result);
  });
  return r;
}
