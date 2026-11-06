export function success(res, data, message = 'Operação realizada com sucesso.', status = 200) {
  return res.status(status).json({ success: true, data, message });
}
