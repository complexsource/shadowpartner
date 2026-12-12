import {guestSaveSession,registrationOpen} from './registration.mjs';
import {setSharing} from './sharing.mjs';
import {Router, urlencoded} from 'express';
import {check, now, hash, query, transaction} from './db.mjs';

// Distribution and legal approval live outside the dashboard. Operators can
// narrow the allowed set, but cannot override a missing approval or proof.
import {effective,markets,admission,socialAudience,documentHead,googleSaveSession,googleSavesOpen} from './eligibility.mjs';
export {effective,markets};
const base={countries:[],minimumAge:18,accounts:false,social:false,events:false,overrides:{}};
const defaults={...base,revision:0};
export function validatePolicy(body) {
  check(body && typeof body==='object' && !Array.isArray(body));
  const {countries,minimumAge,accounts,social,events}=body;
  check(Array.isArray(countries) && countries.length<=markets.length && new Set(countries).size===countries.length &&
    countries.every(c=>markets.includes(c)));
  check(Number.isInteger(minimumAge) && minimumAge>=18 && minimumAge<=21);
  check([accounts,social,events].every(v=>typeof v==='boolean') && (accounts||!social&&!events));
  check(!accounts || countries.length>0);
  check(Object.keys(body).every(k=>Object.hasOwn(base,k)));
  const overrides=body.overrides??{};
  check(typeof overrides==='object'&&!Array.isArray(overrides));
  for(const [c,rule] of Object.entries(overrides)){
    check(countries.includes(c)&&rule&&typeof rule==='object'&&!Array.isArray(rule)&&
      Object.keys(rule).every(k=>['minimumAge','social','events'].includes(k))&&
      Number.isInteger(rule.minimumAge)&&rule.minimumAge>=18&&rule.minimumAge<=21&&
      typeof rule.social==='boolean'&&typeof rule.events==='boolean');
  }
  return {countries:[...countries].sort(),minimumAge,accounts,social,events,overrides};
}
export async function policy(q=query,locked=false) {
  const [row]=await q('SELECT revision,settings FROM launch_policy WHERE id=1'+(locked?' FOR UPDATE':''));
  return row?{...validatePolicy(JSON.parse(row.settings)),revision:row.revision}:defaults;
}
export async function changePolicy(input,operator) {
  const {reason,revision,settings}=input||{};
  check(typeof reason==='string' && reason.trim().length>=8 && reason.length<=140);
  const value=validatePolicy(settings);
  return transaction(async q=>{
    const old=await policy(q,true);
    check(old.revision===revision,409);
    const {revision:ignored,...before}=old;
    await q('UPDATE launch_policy SET revision=revision+1, settings=? WHERE id=1',[JSON.stringify(value)]);
    await q('INSERT INTO launch_history(revision,operator_id,changed_at,previous_settings,settings,reason) VALUES(?,?,?,?,?,?)',
      [revision+1,operator,now(),JSON.stringify(before),JSON.stringify(value),reason.trim()]);
    return {...value,revision:revision+1};
  });
}
export function releaseGuard(origin) {
  const sandbox=['localhost','127.0.0.1'].includes(origin.hostname) ||
    origin.origin==='https://staging.echo.invalid' && process.env.ECHO_ISOLATED_TEST==='1';
  return async function guard(req,res,next) {
    const path=req.originalUrl.split('?')[0];
    if(req.method==='DELETE' && ['/api/account','/api/privacy','/api/sessions/others'].includes(path))return next();
    if(req.method==='GET' && path==='/api/privacy')return next();
    const registeredGuest=await guestSaveSession(req);
    if(registeredGuest || await googleSaveSession(req)){
      const allowed=req.method==='GET' && (path==='/api/me'||path==='/api/save') || req.method==='PUT' && path==='/api/save';
      if((registeredGuest?registrationOpen():googleSavesOpen()) && allowed)return next();
      return res.status(403).json({error:'private_account'});
    }
    const current=await policy(),p=sandbox?current:effective(current);
    if(!sandbox){
      if(!p.accountAccess||/^\/api\/guest\/?$/i.test(path))return res.status(403).json({error:'private_play'});
      // Browser OAuth navigations carry single-use, device-bound start and state tickets.
      if(req.method==='GET'&&/^\/(signin|callback)\/(Google|Apple)$/.test(path))return next();
      req.grant=await admission(req,p);
      if(!req.grant)return res.status(403).json({error:'verification_required'});
    }
    if(!sandbox||p.revision>0){
      if(sandbox&&!p.accounts)return res.sendStatus(403);
      const rule=sandbox?current:p.rules[req.grant.country];
      const {social,events}=rule;
      if(!social && /^\/privacy\/?$/i.test(req.path) && (req.body?.social || req.body?.rankings))return res.sendStatus(403);
      if(/^\/(?:friends?|challenges?|ghost|board)(?:\/|$)/i.test(req.path)){
        if(!social)return res.sendStatus(403);
        if(!sandbox)req.audience=socialAudience(p);
      }
      if(!events && (/^\/checkin\/?$/i.test(req.path) || (req.body?.kind||req.query?.kind) && (req.body?.kind||req.query.kind)!=='campaign'))return res.sendStatus(403);
    }
    next();
  };
}

export function privacy(origin,limit){
  const router=Router();
  const head=documentHead('Account deletion and sharing');
  router.use((req,res,next)=>{
    res.set({'Cache-Control':'no-store','Content-Security-Policy':"default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'"});next();
  });
  router.get('/',(req,res)=>res.type('html').send(head+
    '<p>Choose whether to keep your progress or permanently remove your account. These options are available even while new sign-ins are paused.</p><p><a href="/privacy">Privacy notice</a> · <a href="/support">Support and appeals</a></p><p><a href="/delete-account/withdraw">Stop sharing and keep your save</a></p><h2>Delete your online account</h2><p>This permanently removes your cloud save, friends, account links, sessions and scores. Local progress on your devices stays separate. Security reports may be retained without your account link. Encrypted backup copies may persist until they rotate. If you lost your code or need help, contact <a href="mailto:echoheist@cxsource.tech">echoheist@cxsource.tech</a>. Never email your code.</p>'+
    '<p>On a signed-in device, open Crew, choose Account, then Delete Account and confirm. You can also confirm here with your 32-character recovery code. Device pairing codes cannot delete accounts.</p>'+
    '<form method="post" action="/delete-account/"><label>Recovery code<input type="password" autocomplete="off" required name="code" maxlength="32" minlength="32" pattern="[a-fA-F0-9]{32}"></label>'+
    '<label><input type="checkbox" required name="confirm" value="yes"> I understand that I cannot undo this.</label><button>Delete online account</button></form></main></html>'));
  router.get('/withdraw',(req,res)=>res.type('html').send(head+
    '<h2>Stop sharing</h2><p>Remove friend links and invitations, stop sharing replays and hide your scores from rankings. This keeps your cloud save, scores and block list. People may already have copies of previously shared information.</p>'+
    '<form method="post" action="/delete-account/withdraw"><label>Recovery code<input type="password" autocomplete="off" required name="code" maxlength="32" minlength="32" pattern="[a-fA-F0-9]{32}"></label>'+
    '<label><input type="checkbox" required name="confirm" value="yes"> Remove my friend links and stop sharing.</label><button>Stop sharing</button></form></main></html>'));
  router.post('/withdraw',limit(5),urlencoded({extended:false,limit:1024,parameterLimit:2}),async(req,res)=>{
    check(req.headers.origin===origin.origin,403);
    const {code,confirm}=req.body||{};
    check(confirm==='yes' && typeof code==='string' && /^[0-9a-f]{32}$/i.test(code));
    await transaction(async q=>{
      const [p]=await q('SELECT id FROM players WHERE recovery=? AND recoveryUntil>=? FOR UPDATE',[hash(code.toUpperCase()),now()]);
      check(p);
      await setSharing(q,p.id,null);
    });
    res.type('html').send(head+'<h2>Sharing stopped</h2><p>Your progress remains on your account.</p></main></html>');
  });
  router.post('/',limit(5),urlencoded({extended:false,limit:1024,parameterLimit:2} ),async(req,res)=>{
    check(req.headers.origin===origin.origin,403);
    const {code,confirm}=req.body||{};
    check(confirm==='yes' && typeof code==='string' && /^[0-9a-f]{32}$/i.test(code));
    const removed=await query('DELETE FROM players WHERE recovery=? AND recoveryUntil>=?',[hash(code.toUpperCase()),now()]);
    res.status(removed.affectedRows?200:400).type('html').send(head+(removed.affectedRows?
      '<h2>Account deleted</h2><p>Your online progress and active sessions have been removed.</p>':
      '<h2>Code unavailable</h2><p>The recovery code is invalid, has expired or has already been used.</p><a href="/delete-account/">Try again</a>')+'</main></html>');
  });
  return router;
}
