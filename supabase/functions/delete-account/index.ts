type Settings = { url: string; publicKey: string; secretKey: string };
type FileEntry = { bucket: string; name: string };
class OperationError extends Error {
  constructor(readonly code: string, readonly status: number) { super(code); }
}

// No browser secret or third-party SDK. Every caller is validated by Auth and SQL.
export async function handle(request: Request, settings: Settings, send: typeof fetch = fetch): Promise<Response> {
  const reply = (status: number, body: object) => Response.json(body, { status, headers: { 'Cache-Control': 'no-store' } });
  if (request.method !== 'POST') return reply(405, { code: 'method_not_allowed' });
  const authorization = request.headers.get('Authorization');
  if (!authorization?.startsWith('Bearer ')) return reply(401, { code: 'unauthorized' });
  if (!settings.url || !settings.publicKey || !settings.secretKey) return reply(503, { code: 'operation_failed' });
  let target: string | undefined;
  let lease: string | undefined;
  async function call<T = unknown>(route: string, method: string, body: unknown, privileged = false): Promise<T> {
    const headers: Record<string, string> = { apikey: privileged ? settings.secretKey : settings.publicKey, 'Content-Type': 'application/json' };
    if (!privileged) headers.Authorization = authorization!;
    // Legacy JWT service keys need Authorization; new secret keys belong only in apikey.
    else if (!settings.secretKey.startsWith('sb_secret_')) headers.Authorization = 'Bearer ' + settings.secretKey;
    const response = await send(settings.url + route, { method, headers, body: body === undefined ? undefined : JSON.stringify(body), signal: AbortSignal.timeout(20_000) });
    if (!response.ok) {
      const error = await response.json().catch(() => ({}));
      const code = error.message === 'third_party_relationships' ? 'third_party_relationships'
        : error.code === '55P03' ? 'operation_in_progress'
        : error.code === 'P0002' ? 'not_found'
        : response.status === 401 ? 'unauthorized'
        : response.status === 403 || error.code === '42501' ? 'forbidden' : 'operation_failed';
      throw new OperationError(code, code === 'third_party_relationships' || code === 'operation_in_progress' ? 409
        : code === 'not_found' ? 404 : code === 'unauthorized' ? 401 : code === 'forbidden' ? 403 : 503);
    }
    return (response.status === 204 ? null : await response.json()) as T;
  }
  try {
    const raw = await request.text();
    if (raw.length > 4096) return reply(400, { code: 'invalid_request' });
    const body = JSON.parse(raw);
    if (typeof body.target !== 'string' || !/^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(body.target) || body.confirmation !== 'EXCLUIR')
      return reply(400, { code: 'confirmation_required' });
    target = body.target;
    const user = await call<{ id: string }>('/auth/v1/user', 'GET', undefined);
    if (user.id === target) return reply(403, { code: 'forbidden' });
    const task = await call<{ complete: boolean; lease: string }>('/rest/v1/rpc/admin_begin_account_deletion', 'POST', { target });
    if (task.complete === true) return reply(200, { deleted: true });
    if (typeof task.lease !== 'string') throw new OperationError('operation_failed', 503);
    lease = task.lease;
    for (let batch = 0; batch < 10; batch++) {
      const files = await call<FileEntry[]>('/rest/v1/rpc/account_deletion_files', 'POST', { target, lease }, true);
      if (files.length === 0) {
        // The database trigger purges related rows inside Auth's own DELETE transaction.
        await call('/auth/v1/admin/users/' + target, 'DELETE', { should_soft_delete: false }, true);
        return reply(200, { deleted: true });
      }
      for (const bucket of new Set(files.map(file => file.bucket)))
        await call('/storage/v1/object/' + encodeURIComponent(bucket), 'DELETE', { prefixes: files.filter(file => file.bucket === bucket).map(file => file.name) }, true);
    }
    throw new OperationError('cleanup_pending', 503);
  } catch (error) {
    if (lease && target) {
      // Releasing a lease never restores access or claims that cleanup succeeded.
      await call('/rest/v1/rpc/account_deletion_files', 'POST', { target, lease, release: true }, true).catch(() => undefined);
    }
    if (error instanceof SyntaxError) return reply(400, { code: 'invalid_request' });
    return reply(error instanceof OperationError ? error.status : 503,
      { code: error instanceof OperationError ? error.code : 'operation_failed' });
  }
}

if (import.meta.main) {
  const namedKey = (name: string) => JSON.parse(Deno.env.get(name) || '{}').default;
  const settings = {
    url: Deno.env.get('SUPABASE_URL')!,
    publicKey: namedKey('SUPABASE_PUBLISHABLE_KEYS') || Deno.env.get('SUPABASE_ANON_KEY')!,
    secretKey: namedKey('SUPABASE_SECRET_KEYS') || Deno.env.get('SUPABASE_SERVICE_ROLE_KEY')!,
  };
  Deno.serve(request => handle(request, settings));
}
