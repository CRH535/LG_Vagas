import { ApiError } from '../utils/api-error.js';

export const validate = (schemas) => async (req, _res, next) => {
  try {
    for (const key of ['body', 'params', 'query']) {
      if (schemas[key]) {
        const parsed = await schemas[key].parseAsync(req[key]);
        if (key === 'query') {
          Object.defineProperty(req, 'query', { value: parsed, writable: true, configurable: true, enumerable: true });
        } else {
          req[key] = parsed;
        }
      }
    }
    next();
  } catch (error) {
    const details = error.issues?.map((issue) => ({ field: issue.path.join('.'), message: issue.message })) ?? [];
    next(new ApiError(400, 'DADOS_INVALIDOS', 'Os dados enviados são inválidos.', details));
  }
};
