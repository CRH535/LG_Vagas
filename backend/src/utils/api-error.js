export class ApiError extends Error {
  constructor(status, code, message, details = []) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.details = details;
  }
}

export const notFound = (resource = 'Recurso') => new ApiError(404, 'RECURSO_NAO_ENCONTRADO', `${resource} não encontrado.`);
export const forbidden = (message = 'Você não possui permissão para esta operação.') => new ApiError(403, 'ACESSO_NEGADO', message);
export const conflict = (message) => new ApiError(409, 'CONFLITO', message);
export const unprocessable = (message) => new ApiError(422, 'REGRA_DE_NEGOCIO', message);
