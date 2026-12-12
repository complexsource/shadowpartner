import {bindSession} from './eligibility.mjs';
import { readSharing } from './sharing.mjs';
import { Router } from 'express';
import { check, hash, key, login, now, query, today, transaction } from './db.mjs';

export function accounts(rules,enabled) {
  const api=Router();
  async function me(id) {
    const day=today(),week=rules.Week(day),season=Math.floor(week/4);
    const [player]=await query(`SELECT COALESCE((SELECT username FROM player_registration WHERE player_id=p.id),p.name) name,avatar,rev revision,login lastLogin,streak,loginTotal total,
      EXISTS(SELECT 1 FROM providers WHERE id=p.id AND provider='Google') googleLinked,
      EXISTS(SELECT 1 FROM providers WHERE id=p.id AND provider='Email') emailLinked,
      EXISTS(SELECT 1 FROM providers WHERE id=p.id AND provider='Apple') appleLinked FROM players p WHERE id=?`,[id]);
    check(player,401);
    const since=week*7-2;
    const [counts]=await query(`SELECT COUNT(DISTINCT IF(day>=?,level,NULL)) wins,
      COUNT(DISTINCT IF(day>=? AND clean=1,level,NULL)) clean,
      COUNT(DISTINCT IF(day>=? AND echo=1,level,NULL)) echo,COUNT(DISTINCT level) seasonWins
      FROM wins WHERE id=? AND day>=?`,[since,since,since,id,season*28-2]);
    return {...player,id,...counts,day,week,season,privacy:await readSharing(query,id),daily:rules.Daily(day),google:enabled.has('Google'),
      apple:enabled.has('Apple'),email:enabled.has('Email'),emailLinked:!!player.emailLinked,googleLinked:!!player.googleLinked,appleLinked:!!player.appleLinked};
  }
  api.post('/guest',async(req,res)=>res.json(await transaction(async q=>{
    const id=key(8);
    await q('INSERT INTO players(id,name,created,lastSeen) VALUES(?,?,?,?)',[id,'Runner '+id.slice(0,4),now(),now()]);
    return login(q,id);
  })));
  api.post('/redeem',async(req,res)=>{
    const code=req.body?.code;
    check(typeof code==='string' && /^(?:[0-9a-f]{16}|[0-9a-f]{32})$/i.test(code.trim()));
    const digest=hash(code.trim().toUpperCase()),recovery=code.trim().length===32;
    const field=recovery?'recovery':'invite';
    res.json(await transaction(async q=>{
      const [p]=await q('SELECT id FROM players WHERE '+field+'=? AND '+field+'Until>=? FOR UPDATE',[digest,now()]);
      check(p);
      if(recovery)await q('DELETE FROM sessions WHERE id=?',[p.id]);
      await q('UPDATE players SET invite=NULL'+(recovery?', recovery=NULL':'')+' WHERE id=?',[p.id]);
      const session=await login(q,p.id);
      await bindSession(q,session.token,req.grant);
      return session;
    }));
  });
  api.use(async(req,res,next)=>{
    const token=req.get('Authorization')?.match(/^Bearer ([A-Fa-f0-9]{64})$/)?.[1];
    check(token,401);
    const [p]=await query('SELECT s.id,p.lastSeen FROM sessions s JOIN players p ON p.id=s.id WHERE s.hash=? AND s.expires>?',[hash(token),now()]);
    check(p,401);
    req.player=p.id;
    req.sessionHash=hash(token);
    if(now()-Number(p.lastSeen)>300)await query('UPDATE players SET lastSeen=? WHERE id=?',[now(),p.id]);
    next();
  });
  api.get('/me',async(req,res)=>res.json(await me(req.player)));
  api.delete('/sessions/others',async(req,res)=>{
    const removed=await transaction(async q=>{
      check((await q('SELECT id FROM players WHERE id=? FOR UPDATE',[req.player])).length,401);
      check((await q('SELECT id FROM sessions WHERE id=? AND hash=? AND expires>? FOR UPDATE',
        [req.player,req.sessionHash,now()])).length,401);
      await q('UPDATE players SET invite=NULL,inviteUntil=0 WHERE id=?',[req.player]);
      const result=await q('DELETE FROM sessions WHERE id=? AND hash<>?',[req.player,req.sessionHash]);
      return result.affectedRows;
    });
    res.json({removed});
  });
  api.post('/checkin',async(req,res)=>{
    const day=today();
    await query('UPDATE players SET streak=streak+1,login=?,loginTotal=loginTotal+1 WHERE id=? AND login<?',[day,req.player,day]);
    res.json(await me(req.player));
  });
  api.put('/profile',async(req,res)=>{
    const {name,avatar}=req.body||{};
    check(typeof name==='string'&&/^[a-zA-Z0-9 _-]{3,16}$/.test(name.trim())&&Number.isInteger(avatar)&&avatar>=0&&avatar<=5);
    await query('UPDATE players SET name=?,avatar=? WHERE id=?',[name.trim(),avatar,req.player]);
    res.json(await me(req.player));
  });
  api.post('/code',async(req,res)=>{
    const recovery=req.body?.code==='recovery',code=key(recovery?16:8);
    const field=recovery?'recovery':'invite';
    await query('UPDATE players SET '+field+'=?,'+field+'Until=? WHERE id=?',[hash(code),now()+(recovery?31536000:600),req.player]);
    res.json({code});
  });
  api.delete('/account',async(req,res)=>{
    await query('DELETE FROM players WHERE id=?',[req.player]);
    res.sendStatus(204);
  });
  api.get('/save',async(req,res)=>{
    const [p]=await query('SELECT save,rev FROM players WHERE id=?',[req.player]);
    check(p?.save,404);
    res.set('ETag','"'+p.rev+'"').type('json').send(p.save);
  });
  api.put('/save',async(req,res)=>{
    const raw=JSON.stringify(req.body);
    check(req.body?.Best && req.body?.Gear && raw.length<=18000 && rules.Valid(raw));
    const tag=req.get('If-Match')||'';
    check(/^(?:"\d+"|\d+)$/.test(tag),428);
    const rev=Number(tag.replaceAll('"',''));
    check(Number.isSafeInteger(rev)&&rev<2147483647,428);
    const r=await query('UPDATE players SET save=?,rev=rev+1 WHERE id=? AND rev=?',[raw,req.player,rev]);
    check(r.affectedRows===1,409);
    res.set('ETag','"'+(rev+1)+'"').sendStatus(204);
  });
  return api;
}
