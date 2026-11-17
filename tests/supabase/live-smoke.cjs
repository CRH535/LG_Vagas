// Opt-in HTTP checks against the real configured project using the explicitly authorized test account.
// Credentials come from .env; temporary state stays in ignored output/, never in test output.
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const config = require('./load-dotenv.cjs').loadDotEnv();
const stateFile = path.join(__dirname, '../../output/live-smoke-state.json');
const state = fs.existsSync(stateFile) ? JSON.parse(fs.readFileSync(stateFile, 'utf8')) : {};
const base = 'http://localhost:5087';
const cookies = new Map(state['IntegrationTest:Cookies'] || []);
function persist() { fs.mkdirSync(path.dirname(stateFile), { recursive: true }); fs.writeFileSync(stateFile, JSON.stringify(state, null, 2)); }
function decode(value) { return value.replace(/&#x([0-9a-f]+);/gi, (_, v) => String.fromCodePoint(parseInt(v, 16))).replace(/&#([0-9]+);/g, (_, v) => String.fromCodePoint(+v)).replace(/&quot;/g, '"').replace(/&amp;/g, '&').replace(/&lt;/g, '<').replace(/&gt;/g, '>'); }
async function request(route, form) {
  const response = await fetch(base + route, { redirect: 'manual', method: form ? 'POST' : 'GET',
    headers: { Cookie: [...cookies].map(([k, v]) => `${k}=${v}`).join('; ') }, body: form ? new URLSearchParams(form) : undefined });
  for (const value of response.headers.getSetCookie()) { const pair = value.split(';')[0]; const at = pair.indexOf('='); cookies.set(pair.slice(0, at), pair.slice(at + 1)); }
  return { status: response.status, location: response.headers.get('location'), html: await response.text(), setCookies: response.headers.getSetCookie() };
}
function csrf(html) { return decode(html.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/)[1]); }
const fields = ['Area','Cidade','Apresentacao','TituloProfissional','LinkedInUrl','Experiencias','Formacao','Competencias','Certificacoes','Projetos','SiteProfissional'];
function profileForm(html) {
  const result = {};
  for (const field of fields) {
    const textarea = html.match(new RegExp(`<textarea[^>]*name="${field}"[^>]*>([\\s\\S]*?)</textarea>`));
    const input = html.match(new RegExp(`<input[^>]*name="${field}"[^>]*value="([^"]*)"`));
    result[field] = decode(textarea?.[1] ?? input?.[1] ?? '');
  }
  result.Publico = /<input[^>]*name="Publico"[^>]*checked/.test(html) || /<input[^>]*checked[^>]*name="Publico"/.test(html) ? 'true' : 'false';
  return result;
}
async function main() {
  const mode = process.argv[2] || 'write';
  if (mode === 'write') {
    const login = await request('/Account/Login');
    const result = await request('/Account/Login', { Email: config['IntegrationTest:Email'], Senha: config['IntegrationTest:Password'], LembrarMe: 'true', __RequestVerificationToken: csrf(login.html) });
    assert.equal(result.status, 302, 'real Supabase login must succeed');
    assert(result.setCookies.some(v => v.includes('LGVagas.Supabase') && /httponly/i.test(v)), 'auth cookie must be HttpOnly');
    console.log('PASS: confirmed account logs in through real Supabase Auth; HttpOnly cookie issued');
    const profile = await request('/Portal/Perfil'); assert.equal(profile.status, 200);
    state['IntegrationTest:OriginalProfile'] = profileForm(profile.html);
    const form = { ...state['IntegrationTest:OriginalProfile'], Experiencias: 'Verificação técnica de persistência\nDados temporários de teste', Certificacoes: 'Validação JSONB LG Vagas', Publico: 'false' };
    const saved = await request('/Portal/Perfil', { ...form, __RequestVerificationToken: csrf(profile.html) });
    assert.equal(saved.status, 302, 'profile update must commit');
    const loaded = await request('/Portal/Perfil'); assert.equal(loaded.status, 200); assert(loaded.html.includes('persist') && loaded.html.includes('JSONB LG Vagas'));
    console.log('PASS: real profile fields persist and reload through Razor/EF/PostgreSQL/RLS');
    const denied = await request('/Portal/PublicarVaga', { Titulo: 'Unauthorized' }); assert.equal(denied.status, 400, 'missing antiforgery token is rejected');
    const deniedRole = await request('/Portal/PublicarVaga', { __RequestVerificationToken: csrf(loaded.html) }); assert.equal(deniedRole.status, 403, 'candidate cannot publish job');
    console.log('PASS: antiforgery and employer authorization enforced by HTTP endpoints');
    const id = (await request('/Account/MinhaConta')).html; assert(id.includes(config['IntegrationTest:Email']));
    state['IntegrationTest:Cookies'] = [...cookies]; persist();
  } else if (mode === 'admin') {
    const login = await request('/Account/Login');
    const signed = await request('/Account/Login', { Email: config['IntegrationTest:Email'], Senha: config['IntegrationTest:Password'], __RequestVerificationToken: csrf(login.html) });
    assert.equal(signed.status, 302);
    for (const route of ['/Admin','/Admin/Usuarios','/Admin/Moderacao','/Portal/PublicarVaga','/Portal/PublicarServico','/api/database/status','/api/supabase/status']) {
      const result = await request(route); assert.equal(result.status, 200, route);
      console.log('PASS: authorized administrator ' + route);
    }
    const account = await request('/Account/MinhaConta');
    await request('/Account/Logout', { __RequestVerificationToken: csrf(account.html) });
    console.log('PASS: initial administrator validated and signed out');
  } else if (mode === 'verify-restart') {
    const profile = await request('/Portal/Perfil'); assert.equal(profile.status, 200); assert(profile.html.includes('JSONB LG Vagas'));
    console.log('PASS: encrypted login cookie and PostgreSQL profile survive application restart');
    state['IntegrationTest:Cookies'] = [...cookies]; persist();
  } else if (mode === 'restore-logout') {
    const profile = await request('/Portal/Perfil'); assert.equal(profile.status, 200);
    const result = await request('/Portal/Perfil', { ...state['IntegrationTest:OriginalProfile'], __RequestVerificationToken: csrf(profile.html) }); assert.equal(result.status, 302);
    const after = await request('/Portal/Perfil'); assert.equal(after.status, 200);
    assert(!after.html.includes('JSONB LG Vagas'));
    const loggedOut = await request('/Account/Logout', { __RequestVerificationToken: csrf(after.html) }); assert.equal(loggedOut.status, 302);
    const denied = await request('/Portal/Perfil'); assert.equal(denied.status, 302);
    delete state['IntegrationTest:Cookies']; delete state['IntegrationTest:OriginalProfile']; persist();
    console.log('PASS: original profile restored; logout revokes session and authenticated access');
  } else throw new Error('Unknown mode');
}
main().catch(error => { console.error('FAIL: ' + error.message); process.exitCode = 1; });
