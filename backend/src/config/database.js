import pg from 'pg';
import { getEnv } from './env.js';

const { Pool } = pg;
let pool;

export function getPool() {
  if (!pool) {
    const env = getEnv();
    const databaseUrl = new URL(env.DATABASE_URL);
    databaseUrl.searchParams.delete('sslmode');
    pool = new Pool({
      connectionString: databaseUrl.toString(),
      max: env.DATABASE_POOL_MAX,
      connectionTimeoutMillis: env.DATABASE_CONNECTION_TIMEOUT_MS,
      idleTimeoutMillis: env.DATABASE_IDLE_TIMEOUT_MS,
      allowExitOnIdle: env.NODE_ENV === 'test',
      ssl: { rejectUnauthorized: false }
    });
    pool.on('error', (error) => console.error(JSON.stringify({ level: 'error', msg: 'Erro inesperado no pool PostgreSQL', error: error.message })));
  }
  return pool;
}

export async function query(text, values = []) {
  return getPool().query(text, values);
}

export async function transaction(work) {
  const client = await getPool().connect();
  try {
    await client.query('begin');
    const result = await work(client);
    await client.query('commit');
    return result;
  } catch (error) {
    await client.query('rollback');
    throw error;
  } finally {
    client.release();
  }
}

export async function checkDatabase() {
  const result = await query('select 1 as connected');
  return result.rows[0]?.connected === 1;
}

export async function closeDatabase() {
  if (pool) {
    await pool.end();
    pool = undefined;
  }
}
