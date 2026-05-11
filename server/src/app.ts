import Fastify from "fastify";
import cors from "@fastify/cors";
import { ZodError } from "zod";
import { Server } from "socket.io";

import { env } from "./config/env.js";
import { prisma } from "./lib/prisma.js";
import { registerRealtime } from "./lib/realtime.js";
import { registerAuditRoutes } from "./routes/audit.js";
import { registerChannelRoutes } from "./routes/channels.js";
import { registerHealthRoutes } from "./routes/health.js";
import { registerSessionRoutes } from "./routes/sessions.js";
import { registerUserRoutes } from "./routes/users.js";
import { AppError, ChannelService } from "./services/channel-service.js";

const bootstrap = async () => {
  const app = Fastify({
    logger: true
  });

  const corsOrigin =
    env.corsOrigin === "*"
      ? true
      : env.corsOrigin.split(",").map((value) => value.trim());

  await app.register(cors, {
    origin: corsOrigin
  });

  app.setErrorHandler((error, _request, reply) => {
    if (error instanceof ZodError) {
      reply.status(400).send({
        error: "잘못된 요청 형식입니다.",
        details: error.flatten()
      });
      return;
    }

    if (error instanceof AppError) {
      reply.status(error.statusCode).send({
        error: error.message
      });
      return;
    }

    app.log.error(error);
    reply.status(500).send({
      error: "서버 내부 오류가 발생했습니다."
    });
  });

  const channelService = new ChannelService(prisma);

  await registerHealthRoutes(app);
  await registerUserRoutes(app, channelService);
  await registerSessionRoutes(app, channelService);
  await registerAuditRoutes(app, channelService);
  await registerChannelRoutes(app, channelService);

  const io = new Server(app.server, {
    cors: {
      origin: corsOrigin
    }
  });

  registerRealtime(io, channelService);

  app.addHook("onClose", async () => {
    io.close();
    await prisma.$disconnect();
  });

  await app.listen({
    port: env.port,
    host: env.host
  });

  app.log.info(`SAMSARA server listening on ${env.host}:${env.port}`);
};

bootstrap().catch((error) => {
  console.error(error);
  process.exit(1);
});
