import multer from 'multer';
import { ApiError } from '../utils/api-error.js';

export function notFoundMiddleware(req, _res, next) {
  next(new ApiError(404, 'ROTA_NAO_ENCONTRADA', `Rota ${req.method} ${req.originalUrl} não encontrada.`));
}

export function errorMiddleware(error, req, res, _next) {
  if (error instanceof multer.MulterError && error.code === 'LIMIT_FILE_SIZE') {
    error = new ApiError(413, 'ARQUIVO_MUITO_GRANDE', 'O arquivo excede o limite configurado.');
  }
  if (error.code === '23505') {
    error = new ApiError(409, 'REGISTRO_DUPLICADO', 'Já existe um registro com estes dados.');
  }
  if (error.code === '23503') {
    error = new ApiError(422, 'REFERENCIA_INVALIDA', 'Um recurso relacionado não existe.');
  }
  if (error.code === '23514') {
    error = new ApiError(422, 'REGRA_DE_NEGOCIO', 'A alteração viola uma regra de negócio ou transição de status.');
  }
  const status = error.status ?? 500;
  if (status >= 500) {
    req.log?.error({ err: error }, 'Erro interno da API');
  }
  return res.status(status).json({
    success: false,
    error: {
      code: error.code ?? 'ERRO_INTERNO',
      message: status >= 500 && process.env.NODE_ENV === 'production' ? 'Ocorreu um erro interno.' : error.message,
      details: error.details ?? []
    }
  });
}
