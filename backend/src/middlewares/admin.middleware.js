import { forbidden } from '../utils/api-error.js';

export function requireAdmin(req, _res, next) {
  if (req.user?.role !== 'administrador') {
    return next(forbidden('Esta operação é exclusiva para administradores.'));
  }
  return next();
}
