import { FastifyInstance } from "fastify";
import { z } from "zod";

import { ChannelService } from "../services/channel-service.js";

const startSessionSchema = z.object({
  userId: z.string().min(1),
  channelId: z.string().min(1).optional(),
  clientVersion: z.string().min(1).max(50).optional(),
  metadata: z.unknown().optional()
});

const endSessionSchema = z.object({
  sessionId: z.string().min(1),
  metadata: z.unknown().optional()
});

const heartbeatSessionSchema = z.object({
  sessionId: z.string().min(1),
  metadata: z.unknown().optional()
});

export const registerSessionRoutes = async (
  app: FastifyInstance,
  channelService: ChannelService
) => {
  app.post("/api/game-sessions/start", async (request) => {
    const body = startSessionSchema.parse(request.body);
    const session = await channelService.startGameSession(body);

    return { session };
  });

  app.post("/api/game-sessions/end", async (request) => {
    const body = endSessionSchema.parse(request.body);
    const session = await channelService.endGameSession(body);

    return { session };
  });

  app.post("/api/game-sessions/heartbeat", async (request) => {
    const body = heartbeatSessionSchema.parse(request.body);
    const result = await channelService.heartbeatGameSession(body);

    return result;
  });
};
