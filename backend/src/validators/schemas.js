import { z } from 'zod';

export const uuid = z.uuid('Identificador inválido.');
export const idParams = z.object({ id: uuid });
export const profileIdParams = z.object({ profileId: uuid });
export const itemIdParams = z.object({ itemId: uuid });
export const jobIdParams = z.object({ jobId: uuid });
export const serviceIdParams = z.object({ serviceId: uuid });
export const requestIdParams = z.object({ requestId: uuid });
export const mediaParams = z.object({ id: uuid, mediaId: uuid });

export const pagination = z.object({
  page: z.coerce.number().int().min(1).default(1),
  limit: z.coerce.number().int().min(1).max(100).default(20),
  q: z.string().trim().max(120).optional(),
  city: z.string().trim().max(120).optional(),
  state: z.string().trim().length(2).transform((v) => v.toUpperCase()).optional(),
  status: z.string().max(30).optional(),
  sort: z.enum(['recent', 'oldest', 'relevance', 'price_asc', 'price_desc', 'salary_desc']).default('recent')
}).passthrough();

export const registerBody = z.object({
  email: z.email(), password: z.string().min(8).max(72), full_name: z.string().trim().min(2).max(150)
});
export const loginBody = z.object({ email: z.email(), password: z.string().min(1).max(72) });
export const emailBody = z.object({ email: z.email() });
export const resetBody = z.object({ access_token: z.string().min(20), refresh_token: z.string().min(20), password: z.string().min(8).max(72) });
export const refreshBody = z.object({ refresh_token: z.string().min(20) });

export const profileBody = z.object({
  full_name: z.string().trim().min(2).max(150).optional(), phone: z.string().trim().max(30).nullable().optional(),
  city: z.string().trim().max(120).nullable().optional(), state: z.string().trim().length(2).transform((v) => v.toUpperCase()).nullable().optional(),
  bio: z.string().trim().max(3000).nullable().optional(), professional_title: z.string().trim().max(150).nullable().optional(),
  profile_visibility: z.enum(['public', 'restricted']).optional()
}).strict();
export const accessRequestBody = z.object({ permission: z.enum(['publicar_vaga', 'publicar_servico']), justification: z.string().trim().min(10).max(2000) });
export const decisionBody = z.object({ reason: z.string().trim().min(3).max(1000).optional() });

export const companyBody = z.object({
  legal_name: z.string().trim().min(2).max(200), trade_name: z.string().trim().min(2).max(200), cnpj: z.string().trim().max(18).nullable().optional(),
  description: z.string().trim().max(4000).nullable().optional(), website: z.url().nullable().optional(), email: z.email().nullable().optional(),
  phone: z.string().max(30).nullable().optional(), city: z.string().max(120).nullable().optional(),
  state: z.string().trim().length(2).transform((v) => v.toUpperCase()).nullable().optional()
}).strict();
const jobShape = {
  company_id: uuid, title: z.string().trim().min(3).max(200), description: z.string().trim().min(20).max(20000), category: z.string().trim().min(2).max(100),
  employment_type: z.string().max(50), work_model: z.enum(['presencial', 'remoto', 'hibrido']), city: z.string().max(120).nullable().optional(),
  state: z.string().trim().length(2).transform((v) => v.toUpperCase()).nullable().optional(),
  salary_min: z.coerce.number().nonnegative().nullable().optional(), salary_max: z.coerce.number().nonnegative().nullable().optional(), show_salary: z.boolean().default(false),
  experience_level: z.string().max(80).nullable().optional(), requirements: z.array(z.string().max(500)).default([]), benefits: z.array(z.string().max(500)).default([]),
  openings: z.coerce.number().int().min(1).max(1000).default(1), application_deadline: z.iso.date().nullable().optional(), status: z.enum(['draft', 'published']).default('draft')
};
const validSalaryRange = (v) => v.salary_min === null || v.salary_min === undefined || v.salary_max === null || v.salary_max === undefined || v.salary_max >= v.salary_min;
export const jobBody = z.object(jobShape).strict().refine(validSalaryRange, { message: 'Salário máximo deve ser maior ou igual ao mínimo.', path: ['salary_max'] });
export const jobPatchBody = z.object({
  title: jobShape.title, description: jobShape.description, category: jobShape.category, employment_type: jobShape.employment_type,
  work_model: jobShape.work_model, city: jobShape.city, state: jobShape.state, salary_min: jobShape.salary_min,
  salary_max: jobShape.salary_max, show_salary: z.boolean(), experience_level: jobShape.experience_level,
  requirements: z.array(z.string().max(500)), benefits: z.array(z.string().max(500)),
  openings: z.coerce.number().int().min(1).max(1000), application_deadline: jobShape.application_deadline
}).partial().strict().refine(validSalaryRange, { message: 'Salário máximo deve ser maior ou igual ao mínimo.', path: ['salary_max'] });
export const statusBody = z.object({ status: z.string().min(2).max(30), note: z.string().max(1000).optional() });
export const applicationBody = z.object({ cover_message: z.string().trim().max(4000).nullable().optional() });
export const serviceBody = z.object({
  title: z.string().trim().min(3).max(200), category: z.string().trim().min(2).max(100), description: z.string().trim().min(20).max(10000),
  starting_price: z.coerce.number().nonnegative().nullable().optional(), billing_type: z.enum(['fixo', 'hora', 'orcamento']), city: z.string().max(120).nullable().optional(),
  state: z.string().trim().length(2).transform((v) => v.toUpperCase()).nullable().optional(), remote_available: z.boolean().default(false), availability: z.string().max(500).nullable().optional(), status: z.enum(['draft', 'published']).default('draft')
}).strict();
export const servicePatchBody = z.object({
  title: z.string().trim().min(3).max(200), category: z.string().trim().min(2).max(100), description: z.string().trim().min(20).max(10000),
  starting_price: z.coerce.number().nonnegative().nullable(), billing_type: z.enum(['fixo', 'hora', 'orcamento']), city: z.string().max(120).nullable(),
  state: z.string().trim().length(2).transform((v) => v.toUpperCase()).nullable(), remote_available: z.boolean(), availability: z.string().max(500).nullable()
}).partial().strict();
export const serviceRequestBody = z.object({ need_description: z.string().trim().min(10).max(5000), proposed_budget: z.coerce.number().nonnegative().nullable().optional(), desired_date: z.iso.date().nullable().optional() });
export const reviewBody = z.object({ rating: z.coerce.number().int().min(1).max(5), comment: z.string().trim().max(3000).nullable().optional() });
export const conversationBody = z.object({ participant_id: uuid, initial_message: z.string().trim().min(1).max(5000).optional() });
export const messageBody = z.object({ content: z.string().trim().min(1).max(5000) });
export const portfolioBody = z.object({ title: z.string().trim().min(2).max(200), description: z.string().max(3000).nullable().optional(), image_url: z.url().nullable().optional(), link_url: z.url().nullable().optional() });
export const preferencesBody = z.object({ notification_settings: z.record(z.string(), z.boolean()).optional(), privacy_settings: z.record(z.string(), z.unknown()).optional(), interest_categories: z.array(z.string().max(100)).optional(), preferred_work_models: z.array(z.string().max(50)).optional(), preferred_city: z.string().max(120).nullable().optional(), salary_min: z.coerce.number().nonnegative().nullable().optional(), salary_max: z.coerce.number().nonnegative().nullable().optional(), service_availability: z.boolean().optional() }).strict();
export const searchQuery = pagination.extend({ type: z.enum(['all', 'jobs', 'services', 'professionals', 'companies']).default('all') });
