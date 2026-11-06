import { createClient } from '@supabase/supabase-js';
import { getEnv } from './env.js';

let adminClient;
const options = { auth: { persistSession: false, autoRefreshToken: false, detectSessionInUrl: false } };

export function getSupabasePublic() {
  const env = getEnv();
  return createClient(env.SUPABASE_URL, env.supabasePublishableKey, options);
}

export function getSupabaseAdmin() {
  const env = getEnv();
  adminClient ??= createClient(env.SUPABASE_URL, env.supabaseSecretKey, options);
  return adminClient;
}
