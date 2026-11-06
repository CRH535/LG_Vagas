import { createApp } from './app.js';
import { getEnv } from './config/env.js';
import { closeDatabase } from './config/database.js';

try {
  const env = getEnv();
  const app = createApp({ env });
  const server = app.listen(env.PORT, () => console.log(`LG Vagas API disponível em http://localhost:${env.PORT}/api`));
  const shutdown = (signal) => { console.log(`${signal} recebido; encerrando.`); server.close(async () => { await closeDatabase(); process.exit(0); }); };
  process.on('SIGTERM', () => shutdown('SIGTERM'));
  process.on('SIGINT', () => shutdown('SIGINT'));
} catch (error) {
  console.error(error.message);
  process.exit(1);
}
