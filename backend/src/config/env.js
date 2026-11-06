import 'dotenv/config';
import { z } from 'zod';

const envSchema = z.object({
  NODE_ENV: z.enum(['development', 'test', 'production']).default('development'),
  PORT: z.coerce.number().int().min(1).max(65535).default(3000),
  FRONTEND_URL: z.url(),
  ALLOWED_ORIGINS: z.string().min(1),
  SUPABASE_URL: z.url().refine((value) => value.startsWith('https://'), 'Use uma URL HTTPS do Supabase.'),
  SUPABASE_PUBLISHABLE_KEY: z.string().min(10).optional(),
  SUPABASE_SECRET_KEY: z.string().min(10).optional(),
  SUPABASE_ANON_KEY: z.string().min(10).optional(),
  SUPABASE_SERVICE_ROLE_KEY: z.string().min(10).optional(),
  DATABASE_URL: z.string().min(20),
  DATABASE_POOL_MAX: z.coerce.number().int().min(1).max(20).default(5),
  DATABASE_CONNECTION_TIMEOUT_MS: z.coerce.number().int().min(1000).default(10000),
  DATABASE_IDLE_TIMEOUT_MS: z.coerce.number().int().min(1000).default(30000),
  MAX_UPLOAD_SIZE_MB: z.coerce.number().positive().max(20).default(5),
  PASSWORD_RESET_REDIRECT_URL: z.url(),
  SIGNED_URL_TTL_SECONDS: z.coerce.number().int().min(60).max(3600).default(300),
  LOG_LEVEL: z.enum(['fatal', 'error', 'warn', 'info', 'debug', 'trace', 'silent']).default('info')
}).refine((env) => env.SUPABASE_PUBLISHABLE_KEY || env.SUPABASE_ANON_KEY, {
  message: 'Informe SUPABASE_PUBLISHABLE_KEY (recomendado) ou SUPABASE_ANON_KEY.'
}).refine((env) => env.SUPABASE_SECRET_KEY || env.SUPABASE_SERVICE_ROLE_KEY, {
  message: 'Informe SUPABASE_SECRET_KEY (recomendado) ou SUPABASE_SERVICE_ROLE_KEY.'
});

let cached;

export function loadEnv(source = process.env) {
  const parsed = envSchema.safeParse(source);
  if (!parsed.success) {
    const missing = parsed.error.issues.map((issue) => `${issue.path.join('.')}: ${issue.message}`).join('; ');
    throw new Error(`Configuração de ambiente inválida: ${missing}`);
  }
  return Object.freeze({
    ...parsed.data,
    supabasePublishableKey: parsed.data.SUPABASE_PUBLISHABLE_KEY ?? parsed.data.SUPABASE_ANON_KEY,
    supabaseSecretKey: parsed.data.SUPABASE_SECRET_KEY ?? parsed.data.SUPABASE_SERVICE_ROLE_KEY,
    allowedOrigins: parsed.data.ALLOWED_ORIGINS.split(',').map((origin) => origin.trim()).filter(Boolean)
  });
}

export function getEnv() {
  cached ??= loadEnv();
  return cached;
}

export function resetEnvForTests() {
  cached = undefined;
}
