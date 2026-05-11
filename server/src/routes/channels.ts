import { FastifyInstance } from "fastify";
import { z } from "zod";

import { ChannelService } from "../services/channel-service.js";

const createChannelSchema = z.object({
  hostUserId: z.string().min(1),
  name: z.string().min(1).max(60).optional(),
  maxPlayers: z.union([z.literal(2), z.literal(3)]).default(3)
});

const joinLeaveSchema = z.object({
  userId: z.string().min(1)
});

export const registerChannelRoutes = async (
  app: FastifyInstance,
  channelService: ChannelService
) => {
  app.post("/api/channels", async (request) => {
    const body = createChannelSchema.parse(request.body);
    const channel = await channelService.createChannel(body);

    return { channel };
  });

  app.get("/api/channels/:channelId", async (request) => {
    const params = z.object({ channelId: z.string().min(1) }).parse(request.params);
    const channel = await channelService.getChannelState(params.channelId);

    return { channel };
  });

  app.post("/api/channels/:channelId/join", async (request) => {
    const params = z.object({ channelId: z.string().min(1) }).parse(request.params);
    const body = joinLeaveSchema.parse(request.body);
    const channel = await channelService.joinChannel({
      channelId: params.channelId,
      userId: body.userId
    });

    return { channel };
  });

  app.post("/api/channels/:channelId/leave", async (request) => {
    const params = z.object({ channelId: z.string().min(1) }).parse(request.params);
    const body = joinLeaveSchema.parse(request.body);
    const channel = await channelService.leaveChannel({
      channelId: params.channelId,
      userId: body.userId
    });

    return { channel };
  });
};
