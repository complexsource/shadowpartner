import { Router } from 'express';
import {notice,sharingRoutes,requireSocial} from './sharing.mjs';
import {canInteract,safetyRoutes} from './safety.mjs';
import { check, now, query, today, transaction } from './db.mjs';

const validId=id=>typeof id==='string' && /^[0-9A-F]{16}$/.test(id);
const integer=(n,a,b)=>Number.isInteger(n)&&n>=a&&n<=b;
const friends='((a=? AND b=?) OR (a=? AND b=?))';
const pair=(a,b)=>[a,b,b,a];

// Staff and isolated fixtures do not serve the public player audience.
const internal={sql:'1',args:[]};
async function shared(q,a,b,audience){
  await requireSocial(q,a,b);
  if(audience)check((await q("SELECT 1 FROM players p WHERE p.id=? AND "+audience.sql,[b,...audience.args])).length,403);
}

export async function board(rules,params,id,audience=internal) {
  const {kind,sort,friend='',crew}=params,level=Number(params.level),mode=Number(params.mode);
  const weekly=kind==='weekly',fast=sort==='time',day=today();
  check(['campaign','weekly','daily','relay'].includes(kind)&&integer(mode,0,2)&&integer(level,0,10));
  check(!friend||validId(friend));
  const period=kind==='daily'?day:weekly||kind==='relay'?rules.Week(day):0;
  const terms=['p.hidden=0','s.kind=?','s.period=?','s.mode=?','s.fast=?','s.version=?'];
  const args=[weekly?'relay':kind,period,mode,Number(fast&&!weekly&&kind!=='relay'),rules.Version()];
  if(!weekly){terms.push('s.level=?');args.push(level);}
  if(friend){terms.push('s.id=?');args.push(friend);}
  terms.push('EXISTS(SELECT 1 FROM player_sharing c WHERE c.id=s.id AND c.notice=? AND c.rankings=1)');
  args.push(notice);
  terms.push(audience.sql);args.push(...audience.args);
  if(id){terms.push('NOT EXISTS(SELECT 1 FROM player_blocks x WHERE (x.owner=? AND x.blocked=s.id) OR (x.owner=s.id AND x.blocked=?))');args.push(id,id);}
  if(crew==='true'){
    terms.push('(s.id=? OR EXISTS(SELECT 1 FROM friends WHERE confirmed=1 AND ((a=? AND b=s.id) OR (b=? AND a=s.id))))');
    args.push(id,id,id);
  }
  return query(`SELECT s.id,COALESCE(r.username,p.name) name,p.avatar,SUM(s.points) points,SUM(s.ms) ms
    FROM scores s JOIN players p ON p.id=s.id LEFT JOIN player_registration r ON r.player_id=p.id WHERE ${terms.join(' AND ')}
    GROUP BY s.id,r.username,p.name,p.avatar ${weekly?'HAVING COUNT(*)=3':''}
    ORDER BY ${fast?'ms,points DESC':'points DESC,ms'},s.id LIMIT 20`,args);
}

export function competition(rules) {
  const api=Router(),version=rules.Version();
  api.use(sharingRoutes());
  api.use(safetyRoutes());
  api.post('/friend',async(req,res)=>{
    const id=req.player,other=String(req.body?.id||'').toUpperCase(),action=req.body?.action;
    check(id!==other&&validId(other));
    await transaction(async q=>{
      const players=await q('SELECT id FROM players WHERE id IN (?,?) ORDER BY id FOR UPDATE',[id,other]);
      check(players.length===2);
      if(action!=='remove'){await canInteract(q,id,other);await shared(q,id,other,req.audience);}
      if(action==='remove'){
        await q('DELETE FROM friends WHERE '+friends,pair(id,other));
        await q('DELETE FROM challenges WHERE (sender=? AND recipient=?) OR (sender=? AND recipient=?)',pair(id,other));
      }else if(action==='accept'){
        check((await q('UPDATE friends SET confirmed=1 WHERE a=? AND b=?',[other,id])).affectedRows===1);
      }else if(action==='request'){
        check(!(await q('SELECT a FROM friends WHERE a=? AND b=?',[other,id])).length,409);
        const [size]=await q('SELECT COUNT(*) n FROM friends WHERE a=? OR b=?',[id,id]);
        check(size.n<100,429);
        await q('INSERT INTO friends(a,b) VALUES(?,?) ON DUPLICATE KEY UPDATE a=a',[id,other]);
      }else check(false);
    });
    res.sendStatus(204);
  });
  api.get('/friends',async(req,res)=>{
    const id=req.player;
    const {sql,args}=req.audience||internal;
    const rows=await query(`SELECT p.id,COALESCE(r.username,p.name) name,p.avatar,IF(f.confirmed=1,'friend',IF(f.a=?,'sent','invite')) status
      FROM friends f JOIN players p ON p.id=IF(f.a=?,f.b,f.a) LEFT JOIN player_registration r ON r.player_id=p.id
      WHERE (f.a=? OR f.b=?) AND ${sql} AND
        (SELECT COUNT(*) FROM player_sharing WHERE id IN (f.a,f.b) AND social=1 AND notice=?)=2
        ORDER BY f.confirmed,f.b=? DESC,name`,[id,id,id,id,...args,notice,id]);
    res.json({rows});
  });
  api.post('/challenge',async(req,res)=>{
    const {id:other,level,mode}=req.body||{},id=req.player;
    check(validId(other)&&integer(level,1,10)&&integer(mode,0,2));
    await transaction(async q=>{
      check((await q('SELECT id FROM players WHERE id IN (?,?) ORDER BY id FOR UPDATE',[id,other])).length===2,404);
      await canInteract(q,id,other);
      await shared(q,id,other,req.audience);
      check((await q('SELECT a FROM friends WHERE confirmed=1 AND '+friends+' FOR UPDATE',pair(id,other))).length,403);
      const [s]=await q(`SELECT points,ms,tape FROM scores s JOIN players p ON p.id=s.id LEFT JOIN player_registration r ON r.player_id=p.id WHERE s.id=? AND level=? AND mode=?
        AND kind='campaign' AND version=? AND fast=0 AND p.hidden=0`,[id,level,mode,version]);
      check(s,404);
      await q(`INSERT INTO challenges(sender,recipient,level,mode,points,ms,tape,expires,version) VALUES(?,?,?,?,?,?,?,?,?)
        ON DUPLICATE KEY UPDATE points=VALUES(points),ms=VALUES(ms),tape=VALUES(tape),expires=VALUES(expires),version=VALUES(version)`,
        [id,other,level,mode,s.points,s.ms,s.tape,now()+604800,version]);
    });
    res.sendStatus(204);
  });
  api.get('/challenges',async(req,res)=>{
    const {sql,args}=req.audience||internal;
    const rows=await query(`SELECT sender id,COALESCE(r.username,p.name) name,p.avatar,level,mode,points,ms FROM challenges JOIN players p ON p.id=sender LEFT JOIN player_registration r ON r.player_id=p.id
      WHERE recipient=? AND expires>? AND version=? AND p.hidden=0 AND ${sql} AND
      (SELECT COUNT(*) FROM player_sharing WHERE id IN (sender,recipient) AND social=1 AND notice=?)=2
      ORDER BY expires DESC LIMIT 50`,[req.player,now(),version,...args,notice]);
    res.json({rows});
  });
  api.post('/race',async(req,res)=>{
    const {level,mode,kind,day,leg,tape,version:v=version}=req.body||{};
    const date=today(),week=rules.Week(date),relay=kind==='relay',daily=kind==='daily';
    check(v===version&&integer(level,1,10)&&integer(mode,0,2)&&(daily||relay||kind==='campaign'));
    if(daily)check(day===date && mode===1 && level===rules.Daily(date));
    if(relay)check(mode===1 && integer(day,Math.max(0,date-6),date) && rules.Week(day)===week &&
      integer(leg,0,2) && level===rules.Weekly(week,leg));
    check(typeof tape==='string'&&tape.length>0&&tape.length<=86400);
    const result=rules.Verify(level,mode,kind,date,tape);
    check(result);
    const [score,duration,clean,echo,canonical]=result.split('|');
    const points=Number(score),ms=Number(duration),period=daily?date:relay?week:0,id=req.player;
    const changed=await transaction(async q=>{
      // Serialize only this player's score mutations. The simulation precedes the lock.
      check((await q('SELECT id FROM players WHERE id=? FOR UPDATE',[id])).length,401);
      if(relay){
        const [r]=await q("SELECT COUNT(*) n FROM scores WHERE id=? AND kind='relay' AND period=? AND version=?",[id,week,version]);
        check(leg<=r.n);
        if(leg<r.n)return false;
      }
      let improved=false;
      for(let fast=0;fast<=(relay?0:1);fast++){
        const args=[id,level,mode,kind,period,fast,version];
        const [old]=await q('SELECT points,ms FROM scores WHERE id=? AND level=? AND mode=? AND kind=? AND period=? AND fast=? AND version=?',args);
        const better=fast?(ms<old?.ms||ms===old?.ms&&points>old?.points):(points>old?.points||points===old?.points&&ms<old?.ms);
        if(old&&!better)continue;
        await q(`INSERT INTO scores(id,level,mode,kind,period,fast,version,points,ms,tape) VALUES(?,?,?,?,?,?,?,?,?,?)
          ON DUPLICATE KEY UPDATE points=VALUES(points),ms=VALUES(ms),tape=VALUES(tape)`,[...args,points,ms,canonical]);
        improved=true;
      }
      if(improved)await q(`INSERT INTO wins(id,day,level,kind,clean,echo) VALUES(?,?,?,?,?,?)
        ON DUPLICATE KEY UPDATE clean=GREATEST(clean,VALUES(clean)),echo=GREATEST(echo,VALUES(echo))`,[id,date,level,kind,Number(clean),Number(echo)]);
      return improved;
    });
    res.json({points,ms,changed});
  });
  api.get('/board',async(req,res)=>{
    const rows=await board(rules,req.query,req.player,req.audience);
    res.json(req.query.details==='true'?{rows}:rows.map(({id,points,ms})=>({id,points,ms})));
  });
  api.get('/ghost/:id',async(req,res)=>{
    const id=req.params.id,level=Number(req.query.level),mode=Number(req.query.mode);
    check(validId(id)&&integer(level,1,10)&&integer(mode,0,2));
    await canInteract(query,req.player,id);
    if(req.player!==id)await shared(query,req.player,id,req.audience);
    if(req.player!==id)check((await query('SELECT 1 FROM friends WHERE confirmed=1 AND '+friends,pair(req.player,id))).length,403);
    const [run]=req.query.invite==='true'?
      await query(`SELECT tape FROM challenges JOIN players p ON p.id=sender WHERE sender=? AND recipient=? AND level=?
        AND mode=? AND expires>? AND version=? AND p.hidden=0`,[id,req.player,level,mode,now(),version]):
      await query(`SELECT tape FROM scores s JOIN players p ON p.id=s.id LEFT JOIN player_registration r ON r.player_id=p.id WHERE s.id=? AND level=? AND mode=? AND kind='campaign'
        AND fast=? AND version=? AND p.hidden=0`,[id,level,mode,Number(req.query.sort==='time'),version]);
    check(run,404);
    res.json(run);
  });
  return api;
}
