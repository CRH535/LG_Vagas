-- Políticas públicas consultam este guard. Para anon, auth.uid() é nulo e o resultado é sempre false.
grant execute on function private.is_admin() to anon;
