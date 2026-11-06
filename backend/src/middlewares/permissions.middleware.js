import { query } from '../config/database.js';
import { forbidden } from '../utils/api-error.js';

export const requirePermission = (permission, dbQuery = query) => async (req, _res, next) => {
  try {
    if (req.user?.role === 'administrador') {
      return next();
    }
    const result = await dbQuery(
      `select 1 from access_requests where user_id = $1 and permission = $2 and status = 'aprovada' limit 1`,
      [req.user.id, permission]
    );
    if (!result.rowCount) {
      throw forbidden(`A permissão ${permission} precisa estar aprovada.`);
    }
    return next();
  } catch (error) {
    return next(error);
  }
};
