import { getSupabaseAdmin } from '../config/supabase.js';
import { query } from '../config/database.js';
import { ApiError } from '../utils/api-error.js';

export function createAuthMiddleware({ supabase = getSupabaseAdmin, dbQuery = query } = {}) {
  return async function authenticate(req, _res, next) {
    try {
      const header = req.get('authorization');
      if (!header?.startsWith('Bearer ')) {
        throw new ApiError(401, 'NAO_AUTENTICADO', 'Token Bearer ausente.');
      }
      const token = header.slice(7).trim();
      const { data, error } = await supabase().auth.getUser(token);
      if (error || !data.user) {
        throw new ApiError(401, 'TOKEN_INVALIDO', 'Token ausente, inválido ou expirado.');
      }
      const result = await dbQuery(
        `select id, full_name, role, account_status from profiles where id = $1 and deleted_at is null`,
        [data.user.id]
      );
      const profile = result.rows[0];
      if (!profile) {
        throw new ApiError(403, 'PERFIL_INDISPONIVEL', 'Perfil não encontrado ou removido.');
      }
      if (profile.account_status !== 'active') {
        throw new ApiError(403, 'CONTA_BLOQUEADA', 'A conta está bloqueada ou excluída.');
      }
      req.user = { ...profile, email: data.user.email, token };
      next();
    } catch (error) {
      next(error);
    }
  };
}

export const authenticate = createAuthMiddleware();
