import {Router} from 'express';
import {createCipheriv,createDecipheriv,randomBytes} from 'node:crypto';
import {check,hash,key,login,now,query,transaction} from './db.mjs';

const secret=()=>process.env.ECHO_PROFILE_KEY||'';
export const registrationOpen=()=>process.env.ECHO_PROFILE_REGISTRATION==='reviewed' && /^[0-9a-f]{64}$/i.test(secret());

function seal(data){
  const iv=randomBytes(12),cipher=createCipheriv('aes-256-gcm',Buffer.from(secret(),'hex'),iv);
  const bytes=Buffer.concat([cipher.update(JSON.stringify(data),'utf8'),cipher.final()]);
  return Buffer.concat([iv,cipher.getAuthTag(),bytes]).toString('base64');
}
function open(value){
  const bytes=Buffer.from(value,'base64');
  const cipher=createDecipheriv('aes-256-gcm',Buffer.from(secret(),'hex'),bytes.subarray(0,12));
  cipher.setAuthTag(bytes.subarray(12,28));
  return JSON.parse(Buffer.concat([cipher.update(bytes.subarray(28)),cipher.final()]));
}
export function ageOn(birth,date=new Date()){
  if(typeof birth!=='string'||!/^\d{4}-\d{2}-\d{2}$/.test(birth))return -1;
  const day=new Date(birth+'T00:00:00Z');
  if(!Number.isFinite(+day)||day.toISOString().slice(0,10)!==birth)return -1;
  const today=date.toISOString().slice(0,10);
  return date.getUTCFullYear()-day.getUTCFullYear()-Number(today.slice(5)<birth.slice(5));
}
function validName(name){
  return name.length>=1 && name.length<=80 && /\p{L}/u.test(name) && !/[\p{C}<>]/u.test(name);
}
function validate(fields,identity){
  const name=fields.age!==undefined && identity?.fullName?identity.fullName:fields.fullName;
  const fullName=typeof name==='string'?name.normalize('NFC').trim():'';
  const username=typeof fields.username==='string'?fields.username.trim():'';
  const legacy=fields.age===undefined,age=legacy?ageOn(fields.dob):fields.age;
  check(validName(fullName),422);
  check(/^[a-zA-Z][a-zA-Z0-9_]{2,19}$/.test(username),422);
  check(Number.isInteger(age) && age>=13 && age<=120,422);
  const email=identity?.email || (typeof fields.email==='string'?fields.email.trim():'');
  if(identity)check(email.length<=254 && /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email),422);
  if(identity && !legacy)check(identity.email,422);
  return {username,privateData:{fullName,...(legacy?{dob:fields.dob}:{age}),...(identity?{email,emailVerified:!!identity.email}: {})}};
}
export async function captureClaims(q,id,payload){
  if(!registrationOpen())return;
  const data={email:payload.email_verified===true && typeof payload.email==='string'?payload.email.slice(0,254):'',
    fullName:typeof payload.name==='string' && validName(payload.name.trim())?payload.name.trim():''};
  await q('INSERT INTO google_profile_defaults(player_id,details) VALUES(?,?) ON DUPLICATE KEY UPDATE details=VALUES(details)',[id,seal(data)]);
}
export const encodeClaims=payload=>registrationOpen()?seal({name:payload.name,email:payload.email,email_verified:payload.email_verified}):null;
export const readClaims=value=>value?open(value):{};
async function googlePlayer(req,q){
  const header=req.get('authorization');
  if(!header)return null;
  const token=header.match(/^Bearer ([0-9A-F]{64})$/)?.[1];
  check(token,401);
  const [row]=await q("SELECT s.id FROM sessions s JOIN providers p ON p.id=s.id AND p.provider='Google' WHERE s.hash=? AND s.expires>?",[hash(token),now()]);
  check(row,401);return row.id;
}
export function guestProof(body){
  const k=body.guestKey;
  if(!k)return null;
  check(typeof k==='string' && /^[A-F0-9]{64}$/.test(k));return hash(k);
}
export async function attachGuest(q,id,proof,claims){
  const [record]=await q('SELECT details FROM player_registration WHERE player_id=? AND guest_digest=? FOR UPDATE',[id,proof]);
  check(record && claims?.email_verified===true && typeof claims.email==='string',422);
  const details={...open(record.details),email:claims.email,emailVerified:true};
  await q('UPDATE player_registration SET guest_digest=NULL,details=? WHERE player_id=?',[seal(details),id]);
  await q('DELETE s FROM sessions s JOIN guest_save_sessions g ON g.session_hash=s.hash WHERE s.id=?',[id]);
}
export async function guestSaveSession(req){
  const token=req.get('authorization')?.match(/^Bearer ([A-F0-9]{64})$/)?.[1];
  if(!token)return false;
  const rows=await query('SELECT 1 FROM guest_save_sessions g JOIN sessions s ON s.hash=g.session_hash WHERE s.hash=? AND s.expires>?',[hash(token),now()]);
  return !!rows.length;
}
export function registration(limit,googleAvailable){
  const r=Router();
  r.get('/api/registration/status',(_req,res)=>res.json({open:registrationOpen(),google:registrationOpen() && googleAvailable(),flowVersion:2}));
  r.use('/api/registration',limit(24));
  r.delete('/api/registration/guest',async(req,res)=>{
    const proof=guestProof(req.body||{});check(proof);
    await transaction(async q=>{
      const [row]=await q('SELECT player_id FROM player_registration WHERE guest_digest=? FOR UPDATE',[proof]);
      if(row?.player_id)await q('DELETE FROM players WHERE id=?',[row.player_id]);
      else if(row)await q('DELETE FROM player_registration WHERE guest_digest=? AND player_id IS NULL',[proof]);
    });
    res.sendStatus(204);
  });
  r.use('/api/registration',(_req,res,next)=>registrationOpen()?next():res.status(503).json({error:'registration_paused'}));
  r.post('/api/registration/guest',async(req,res)=>{
    const data=req.body||{},proof=guestProof(data);check(proof,401);
    const create=()=>transaction(async q=>{
      const [old]=await q('SELECT player_id,username FROM player_registration WHERE guest_digest=? FOR UPDATE',[proof]);
      let id=old?.player_id;
      if(!id){
        check(data.age!==undefined,422);
        const {username,privateData}=validate(data,null);
        id=key(8);
        await q('INSERT INTO players(id,name,created,lastSeen) VALUES(?,?,?,?)',[id,username.slice(0,16),now(),now()]);
        if(old)await q('UPDATE player_registration SET player_id=?,username=?,details=? WHERE guest_digest=?',[id,username,seal(privateData),proof]);
        else await q('INSERT INTO player_registration(player_id,username,details,guest_digest) VALUES(?,?,?,?)',[id,username,seal(privateData),proof]);
      }
      const session=await login(q,id);
      await q('INSERT INTO guest_save_sessions(session_hash) VALUES(?)',[hash(session.token)]);
      return {...session,created:!old?.player_id};
    });
    try{
      let result;
      try{result=await create();}catch(e){if(!['ER_DUP_ENTRY','ER_LOCK_DEADLOCK'].includes(e.code))throw e;result=await create();}
      res.json(result);
    }catch(e){if(e.code==='ER_DUP_ENTRY')return res.status(409).json({error:'username_taken'});throw e;}
  });
  r.post('/api/registration/available',async(req,res)=>{
    const {username}=req.body||{};
    check(typeof username==='string' && /^[A-Za-z][A-Za-z0-9_]{2,19}$/.test(username),422);
    const [row]=await query('SELECT guest_digest,player_id FROM player_registration WHERE username=?',[username]);
    const proof=guestProof(req.body);
    res.json({available:!row || !!proof && row.guest_digest===proof});
  });
  r.use('/api/registration',(req,res,next)=>!req.get('authorization')||googleAvailable()?next():res.status(403).json({error:'google_paused'}));
  r.post('/api/registration/lookup',async(req,res)=>{
    const id=await googlePlayer(req,query),proof=guestProof(req.body||{});
    check(id||proof,401);
    const [account]=id?await query('SELECT username,details FROM player_registration WHERE player_id=?',[id]):[];
    const [guest]=proof?await query('SELECT username,details FROM player_registration WHERE guest_digest=? AND player_id IS NULL',[proof]):[];
    const [claims]=id?await query('SELECT details FROM google_profile_defaults WHERE player_id=?',[id]):[];
    const preferred=claims?open(claims.details):{};
    const record=account||guest;
    res.json({...preferred,...(record?{...open(record.details),username:record.username}:{}),...(preferred.email?{email:preferred.email,emailVerified:true}:{}),complete:id?!!account:!!guest});
  });
  r.post('/api/registration/complete',async(req,res)=>{
    const data=req.body||{},proof=guestProof(data);
    const save=()=>transaction(async q=>{
      const id=await googlePlayer(req,q);check(id||proof,401);
      const [linked]=id?await q('SELECT username FROM player_registration WHERE player_id=? FOR UPDATE',[id]):[];
      const [guest]=proof?await q('SELECT username FROM player_registration WHERE guest_digest=? AND player_id IS NULL FOR UPDATE',[proof]):[];
      if(linked)return;
      const [claims]=id?await q('SELECT details FROM google_profile_defaults WHERE player_id=?',[id]):[];
      const identity=id?(claims?open(claims.details):{}):null;
      const {username,privateData}=validate(data,identity);
      if(guest)await q('UPDATE player_registration SET username=?,details=?,player_id=?,guest_digest=? WHERE guest_digest=?',
        [username,seal(privateData),id,id?null:proof,proof]);
      else await q('INSERT INTO player_registration(username,details,player_id,guest_digest) VALUES(?,?,?,?)',
        [username,seal(privateData),id,id?null:proof]);
      if(id && data.age!==undefined)await q('UPDATE players SET name=? WHERE id=?',[username.slice(0,16),id]);
      if(id)await q('DELETE FROM google_profile_defaults WHERE player_id=?',[id]);
    });
    try{
      try{await save();}catch(e){if(e.code!=='ER_LOCK_DEADLOCK')throw e;await save();}
    }catch(e){if(e.code==='ER_DUP_ENTRY')return res.status(409).json({error:'username_taken'});throw e;}
    res.sendStatus(204);
  });
  return r;
}
