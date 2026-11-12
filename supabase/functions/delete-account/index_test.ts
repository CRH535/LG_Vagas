import { handle } from './index.ts';

const target = '11111111-1111-4111-8111-111111111111';
const actor = '22222222-2222-4222-8222-222222222222';
const lease = '33333333-3333-4333-8333-333333333333';
const settings = { url: 'https://fixture.invalid', publicKey: 'sb_publishable_fixture', secretKey: 'sb_secret_fixture' };
function assert(ok: unknown, message: string) { if (!ok) throw new Error(message); }
function request(confirmation = 'EXCLUIR', auth = true) {
  return new Request('https://fixture.invalid/functions/v1/delete-account', { method: 'POST',
    headers: auth ? { Authorization: 'Bearer caller-jwt' } : {}, body: JSON.stringify({ target, confirmation }) });
}
type Step = { path: string; status?: number; data: unknown; inspect?: (init: RequestInit) => void };
function transport(steps: Step[]) {
  let count = 0;
  const send: typeof fetch = (input, init) => {
    const step = steps[count++];
    assert(step, 'unexpected HTTP request');
    assert(new URL(String(input)).pathname === step.path, 'unexpected request path');
    step.inspect?.(init!);
    return Promise.resolve(Response.json(step.data, { status: step.status || 200 }));
  };
  return { send, finished() { assert(count === steps.length, 'missing HTTP request'); } };
}
const auth = { path: '/auth/v1/user', data: { id: actor } };
const begin = { path: '/rest/v1/rpc/admin_begin_account_deletion', data: { complete: false, lease } };
const empty = { path: '/rest/v1/rpc/account_deletion_files', data: [] };

Deno.test('missing authentication and wrong confirmation cause no remote operations', async () => {
  const t = transport([]);
  assert((await handle(request('EXCLUIR', false), settings, t.send)).status === 401, 'authentication required');
  assert((await handle(request('excluir'), settings, t.send)).status === 400, 'exact confirmation required');
  t.finished();
});
Deno.test('self deletion and nonadministrators cannot reach privileged APIs', async () => {
  const self = transport([{ path: '/auth/v1/user', data: { id: target } }]);
  assert((await handle(request(), settings, self.send)).status === 403, 'self protected'); self.finished();
  const denied = transport([auth, { ...begin, status: 403, data: { code: '42501' } }]);
  assert((await handle(request(), settings, denied.send)).status === 403, 'admin check required'); denied.finished();
});
Deno.test('owned files are removed through Storage before Auth hard delete', async () => {
  const files = [{ bucket: 'resumes', name: target + '/cv.pdf' }, { bucket: 'media', name: target + '/image.png' }];
  const t = transport([auth, begin, { ...empty, data: files },
    ...files.map(file => ({ path: '/storage/v1/object/' + file.bucket, data: {}, inspect(init: RequestInit) {
      assert(init.method === 'DELETE', 'Storage API delete required');
      assert(JSON.parse(String(init.body)).prefixes[0] === file.name, 'exact manifest path required');
      const headers = init.headers as Record<string, string>;
      assert(headers.apikey === settings.secretKey && !headers.Authorization, 'new secret key stays in apikey');
    } })), empty,
    { path: '/auth/v1/admin/users/' + target, data: {}, inspect(init) {
      assert(init.method === 'DELETE' && JSON.parse(String(init.body)).should_soft_delete === false, 'hard Auth deletion required');
    } }]);
  const response = await handle(request(), settings, t.send);
  assert(response.status === 200 && (await response.json()).deleted === true, 'confirmed deletion'); t.finished();
});
Deno.test('Storage failure leaves resumable operation without deleting Auth', async () => {
  const t = transport([auth, begin, { ...empty, data: [{ bucket: 'resumes', name: target + '/cv.pdf' }] },
    { path: '/storage/v1/object/resumes', status: 500, data: { message: 'private upstream details' } },
    { ...empty, inspect(init) { assert(JSON.parse(String(init.body)).release === true, 'lease release required'); } }]);
  const response = await handle(request(), settings, t.send);
  assert(response.status === 503 && !JSON.stringify(await response.json()).includes('private upstream'), 'no false success or upstream data leak'); t.finished();
});
Deno.test('Auth failure and lost success responses can be retried safely', async () => {
  const t = transport([auth, begin, empty, { path: '/auth/v1/admin/users/' + target, status: 500, data: {} }, empty]);
  assert((await handle(request(), settings, t.send)).status === 503, 'Auth failure visible'); t.finished();
  const retry = transport([auth, { ...begin, data: { complete: true } }]);
  const response = await handle(request(), settings, retry.send);
  assert(response.status === 200 && (await response.json()).deleted === true, 'completed retry idempotent'); retry.finished();
});
Deno.test('concurrent requests, relationship conflicts and expired leases stop safely', async () => {
  for (const error of [{ code: '55P03' }, { code: '23503', message: 'third_party_relationships' }]) {
    const t = transport([auth, { ...begin, status: 409, data: error }]);
    assert((await handle(request(), settings, t.send)).status === 409, 'conflict expected'); t.finished();
  }
  const expired = transport([auth, begin, { ...empty, status: 409, data: { code: '55P03' } }, { ...empty, status: 409, data: { code: '55P03' } }]);
  assert((await handle(request(), settings, expired.send)).status === 409, 'expired lease cannot delete Auth'); expired.finished();
});
Deno.test('communication failure does not claim success', async () => {
  const send: typeof fetch = () => { throw new TypeError('Network unavailable'); };
  assert((await handle(request(), settings, send)).status === 503, 'network failure visible');
});
