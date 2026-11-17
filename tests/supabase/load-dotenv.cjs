const fs = require('node:fs');
const path = require('node:path');
const { parseEnv } = require('node:util');

function loadDotEnv() {
  const projectFile = path.join(__dirname, '../../LG_Vagas/LG_Vagas/.env');
  const file = fs.existsSync(projectFile) ? projectFile : path.join(__dirname, '../../.env');
  if (!fs.existsSync(file)) throw new Error('Arquivo .env não encontrado. Copie .env.example para .env e preencha os valores.');
  let config;
  try {
    config = Object.fromEntries(Object.entries(parseEnv(fs.readFileSync(file, 'utf8')))
      .map(([key, value]) => [key.replaceAll('__', ':'), value]));
  } catch {
    throw new Error('Não foi possível ler o .env. Confira a sintaxe e as permissões.');
  }
  for (const key of ['Supabase:Url', 'Supabase:PublishableKey', 'ConnectionStrings:SupabasePostgres']) {
    if (!config[key]?.trim()) throw new Error(`Preencha ${key.replaceAll(':', '__')} no .env.`);
  }
  return config;
}

module.exports = { loadDotEnv };
