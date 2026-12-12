import mysql from 'mysql2/promise';
import { readFile } from 'node:fs/promises';
import { createHash, randomBytes } from 'node:crypto';

export function required(key) {
  if(!process.env[key]) throw Error('Missing '+key);
  return process.env[key];
}
export const key=(n=32)=>randomBytes(n).toString('hex').toUpperCase();
export const hash=s=>createHash('sha256').update(s).digest('hex').toUpperCase();
export const now=()=>Math.floor(Date.now()/1000);
export const today=()=>Math.floor((Date.now()-Date.UTC(2025,0,1))/86400000);
export function check(condition,status=400) {
  if(!condition) throw Object.assign(Error('Request rejected'),{status});
}
export const pool=mysql.createPool({
  host:required('DB_HOST'),port:Number(process.env.DB_PORT||3306),database:required('DB_NAME'),
  user:required('DB_USER'),password:required('DB_PASSWORD'),charset:'utf8mb4_bin',
  connectionLimit:4,queueLimit:48,connectTimeout:7000,decimalNumbers:true,
  ...(process.env.DB_TLS==='1'?{ssl:{rejectUnauthorized:true}}:{})
});
const queryFor=client=>async(sql,params=[])=> (await client.execute(sql,params))[0];
export const query=queryFor(pool);
export async function transaction(fn) {
  const c=await pool.getConnection();
  try {
    await c.beginTransaction();
    const result=await fn(queryFor(c));
    await c.commit();
    return result;
  } catch(e) { await c.rollback();throw e; }
  finally { c.release(); }
}
export async function init() {
  const schema=await readFile(new URL('./schema.sql',import.meta.url),'utf8');
  // A restored database can have a newer default collation than its player IDs.
  // Foreign keys must match the parent column without rewriting any saved data.
  const ids=await query(`SELECT TABLE_NAME AS parentName, CHARACTER_SET_NAME AS charsetName, COLLATION_NAME AS collationName
    FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND ((TABLE_NAME='players' AND COLUMN_NAME='id') OR (TABLE_NAME='sessions' AND COLUMN_NAME='hash'))`);
  for(const id of ids)if(![id.charsetName,id.collationName].every(s=>typeof s==='string' && /^[a-z0-9_]+$/i.test(s)))
    throw Error('Unsupported player identifier collation');
  for(const statement of schema.split(';')){
    const sql=statement.trim();
    if(!sql)continue;
    const parent=sql.match(/REFERENCES (players|sessions)\(/i)?.[1];
    // On partial restores a newly created sessions table inherits players.id.
    const id=ids.find(col=>col.parentName===parent) || (parent==='sessions' && ids.find(col=>col.parentName==='players'));
    const suffix=id && /^CREATE TABLE /i.test(sql)
      ? ` DEFAULT CHARACTER SET ${id.charsetName} COLLATE ${id.collationName}` : '';
    await pool.query(sql+suffix);
  }
}
export async function cleanup() {
  await query('DELETE FROM admin_activity WHERE occurred<? LIMIT 500',[now()-90*86400]);
  await query('DELETE FROM access_revocations WHERE revoked<? LIMIT 500',[now()-86400]);
  await query('DELETE FROM mail_cooldowns WHERE available<? LIMIT 500',[now()]);
  for(const t of ['google_return_flow','google_pending_defaults','google_signin_attempts','sign_in_codes','access_checks','online_access','sessions','admin_sessions','challenges','login_codes'])
    await query('DELETE FROM '+t+' WHERE expires<? LIMIT 500',[now()]);
}
export async function login(q,id) {
  const token=key();
  await q('INSERT INTO sessions(hash,id,expires) VALUES(?,?,?)',[hash(token),id,now()+180*86400]);
  return {id,token};
}
