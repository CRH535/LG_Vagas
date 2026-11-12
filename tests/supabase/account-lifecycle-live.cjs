// Non-destructive hosted checks. Never passes an existing deletable target.
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const config = JSON.parse(fs.readFileSync(path.join(process.env.APPDATA,
  'Microsoft/UserSecrets/LG_Vagas-Unificacao-LinkedIn-Local/secrets.json'), 'utf8').replace(/^\uFEFF/, ''));
const sessions = [];
let checks = 0;
async function api(route, token, body) {
  const headers = { apikey: config['Supabase:PublishableKey'], 'Content-Type': 'application/json' };
  if (token) headers.Authorization = 'Bearer ' + token;
  const response = await fetch(config['Supabase:Url'] + route, { method: body ? 'POST' : 'GET', headers,
    body: body ? JSON.stringify(body) : undefined, signal: AbortSignal.timeout(30_000) });
  return { status: response.status, data: response.status === 204 ? null : await response.json() };
}
function check(ok, name) { if (!ok) throw new Error('FAIL: ' + name); checks++; console.log('PASS hosted: ' + name); }
async function login(prefix) {
  const result = await api('/auth/v1/token?grant_type=password', null,
    { email: config[prefix + ':Email'], password: config[prefix + ':Password'] });
  if (result.status !== 200) throw new Error('Authorized fixture login failed: HTTP ' + result.status);
  sessions.push(result.data.access_token);
  return result.data.access_token;
}
(async () => {
  try {
    const missing = crypto.randomUUID();
    const body = { target: missing, confirmation: 'EXCLUIR' };
    check((await api('/functions/v1/delete-account', null, body)).status === 401, 'Edge function requires authenticated caller');
    const admin = await login('IntegrationTest');
    const me = await api('/auth/v1/user', admin);
    check((await api('/functions/v1/delete-account', admin, { ...body, confirmation: 'excluir' })).status === 400, 'exact confirmation required');
    check((await api('/functions/v1/delete-account', admin, { target: me.data.id, confirmation: 'EXCLUIR' })).status === 403, 'administrator self deletion rejected');
    const ordinary = await login('AuditTest:Candidate');
    check((await api('/functions/v1/delete-account', ordinary, body)).status === 403, 'approved employer has no deletion privilege');
    check((await api('/rest/v1/rpc/admin_set_account_state', ordinary, { target: missing, reactivate: true })).status === 403, 'ordinary identity cannot reactivate accounts');
    const absent = await api('/functions/v1/delete-account', admin, body);
    check(absent.status === 404 && absent.data.code === 'not_found', 'authorized Edge request reaches private SQL guard without modifying a real account');
    const dry = await api('/rest/v1/rpc/admin_set_account_state', admin, { target: missing, reactivate: true });
    check(dry.status === 200 && dry.data === 0, 'state RPC wired; nonexistent target remains untouched');
    const protectedState = await api('/rest/v1/rpc/admin_set_account_state', admin, { target: me.data.id, reactivate: false });
    check(protectedState.status === 403, 'administrator status protected in database');
    console.log('SUCCESS: ' + checks + ' non-destructive hosted checks; no existing account was deactivated or deleted.');
  } finally {
    for (const token of sessions) await api('/auth/v1/logout?scope=local', token, {}).catch(() => undefined);
  }
})().catch(error => { console.error(error.message); process.exitCode = 1; });
