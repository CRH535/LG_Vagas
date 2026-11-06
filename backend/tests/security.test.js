import { describe, expect, it, vi } from 'vitest';
import { PlatformService } from '../src/services/platform.service.js';
import { jobPatchBody, servicePatchBody } from '../src/validators/schemas.js';
import { uploadFile } from '../src/utils/storage.js';
import { loadEnv } from '../src/config/env.js';

describe('proteções de compatibilidade e autorização', () => {
  it('aceita chaves Supabase modernas e mantém fallback legado', () => {
    const base = {
      FRONTEND_URL: 'http://localhost:5173', ALLOWED_ORIGINS: 'http://localhost:5173',
      SUPABASE_URL: 'https://example.supabase.co', DATABASE_URL: 'postgresql://postgres:password@localhost:5432/postgres',
      PASSWORD_RESET_REDIRECT_URL: 'http://localhost:5173/reset'
    };
    expect(loadEnv({ ...base, SUPABASE_PUBLISHABLE_KEY: 'sb_publishable_test', SUPABASE_SECRET_KEY: 'sb_secret_test' })).toMatchObject({
      supabasePublishableKey: 'sb_publishable_test', supabaseSecretKey: 'sb_secret_test'
    });
    expect(loadEnv({ ...base, SUPABASE_ANON_KEY: 'legacy_anon_test', SUPABASE_SERVICE_ROLE_KEY: 'legacy_service_test' })).toMatchObject({
      supabasePublishableKey: 'legacy_anon_test', supabaseSecretKey: 'legacy_service_test'
    });
  });

  it('não injeta defaults nem permite trocar empresa/status no PATCH de vaga', () => {
    expect(jobPatchBody.parse({ title: 'Título atualizado' })).toEqual({ title: 'Título atualizado' });
    expect(() => jobPatchBody.parse({ company_id: '22222222-2222-4222-8222-222222222222' })).toThrow();
    expect(() => jobPatchBody.parse({ status: 'published' })).toThrow();
  });

  it('não injeta defaults nem permite trocar status no PATCH de serviço', () => {
    expect(servicePatchBody.parse({ title: 'Serviço atualizado' })).toEqual({ title: 'Serviço atualizado' });
    expect(() => servicePatchBody.parse({ status: 'published' })).toThrow();
  });

  it('força somente publicados nas listagens públicas', async () => {
    const repository = {
      listJobs: vi.fn(async (filters) => filters),
      listServices: vi.fn(async (filters) => filters)
    };
    const service = new PlatformService(repository);

    await expect(service.jobs({ status: 'draft', q: 'node' })).resolves.toMatchObject({ status: 'published', q: 'node' });
    await expect(service.services({ status: 'paused' })).resolves.toMatchObject({ status: 'published' });
  });

  it('mantém todos os status visíveis somente para a listagem administrativa', async () => {
    const repository = { listJobs: vi.fn(async (filters) => filters), listServices: vi.fn(async (filters) => filters) };
    const service = new PlatformService(repository);

    await expect(service.adminJobs({})).resolves.toMatchObject({ status: 'all' });
    await expect(service.adminServices({ status: 'paused' })).resolves.toMatchObject({ status: 'paused' });
  });

  it('remove dados privados do perfil público', async () => {
    const repository = { profile: vi.fn(async () => ({ id: 'user', full_name: 'Pessoa', profile_visibility: 'public', phone: '1199', role: 'usuario', account_status: 'active', deleted_at: null })) };
    const service = new PlatformService(repository);

    await expect(service.profile('user')).resolves.toEqual({ id: 'user', full_name: 'Pessoa', profile_visibility: 'public' });
  });

  it('rejeita arquivo cujo conteúdo não corresponde ao MIME antes de acessar o Storage', async () => {
    const file = { buffer: Buffer.from('não é um PDF'), mimetype: 'application/pdf', originalname: 'curriculo.pdf' };
    await expect(uploadFile({ bucket: 'resumes', ownerId: 'user', file, publicFile: false })).rejects.toMatchObject({ status: 400, code: 'TIPO_DE_ARQUIVO_INVALIDO' });
  });
});
