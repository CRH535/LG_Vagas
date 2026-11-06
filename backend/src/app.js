import express from 'express';
import cors from 'cors';
import helmet from 'helmet';
import rateLimit from 'express-rate-limit';
import pino from 'pino';
import pinoHttp from 'pino-http';
import swaggerUi from 'swagger-ui-express';
import { getEnv } from './config/env.js';
import { PlatformService } from './services/platform.service.js';
import { createApiRouter } from './routes/index.js';
import { errorMiddleware, notFoundMiddleware } from './middlewares/error.middleware.js';
import { loadOpenApi } from './docs/openapi.js';

export function createApp({ service = new PlatformService(), routerDependencies = {}, env = getEnv() } = {}) {
  const app = express();
  const logger = pino({ level: env.LOG_LEVEL, redact: ['req.headers.authorization', 'req.body.password', 'req.body.access_token', 'req.body.refresh_token'] });
  app.disable('x-powered-by');
  app.use(pinoHttp({ logger }));
  app.use(helmet({ contentSecurityPolicy: false }));
  app.use(cors({ origin(origin, callback) { if (!origin || env.allowedOrigins.includes(origin)) {return callback(null, true);} return callback(new Error('Origem não permitida pelo CORS.')); }, credentials: true }));
  app.use(rateLimit({ windowMs: 15 * 60 * 1000, limit: 300, standardHeaders: 'draft-8', legacyHeaders: false }));
  app.use(express.json({ limit: '1mb' }));
  app.use(express.urlencoded({ extended: false, limit: '1mb' }));
  const openapi = loadOpenApi();
  app.use('/api/docs', swaggerUi.serve, swaggerUi.setup(openapi, { explorer: true }));
  app.use('/api', createApiRouter(service, routerDependencies));
  app.use(notFoundMiddleware);
  app.use(errorMiddleware);
  return app;
}
