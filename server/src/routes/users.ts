import { FastifyInstance } from "fastify";
import { z } from "zod";

import { ChannelService } from "../services/channel-service.js";

const guestLoginSchema = z.object({
  deviceId: z.string().min(4).max(120),
  displayName: z.string().min(1).max(40).optional()
});

const saveUserStateSchema = z.object({
  displayName: z.string().min(1).max(40).optional(),
  level: z.number().int().min(1).optional(),
  experience: z.number().int().min(0).optional(),
  gold: z.number().int().min(0).optional(),
  lastStageId: z.string().min(1).nullable().optional(),
  lastStageCellX: z.number().int().nullable().optional(),
  lastStageCellZ: z.number().int().nullable().optional(),
  inventory: z.unknown().optional(),
  equipment: z.unknown().optional(),
  metadata: z.unknown().optional()
});

const validateInventoryKeysSchema = z.object({
  inventory: z.unknown().optional(),
  equipment: z.unknown().optional()
});

const itemAcquisitionSchema = z.object({
  templateId: z.string().min(1),
  quantity: z.number().int().min(1).optional(),
  sourceLabel: z.string().min(1).optional(),
  clientRequestId: z.string().min(1).optional(),
  metadata: z.unknown().optional()
});

export const registerUserRoutes = async (
  app: FastifyInstance,
  channelService: ChannelService
) => {
  app.post("/api/users/guest-login", async (request) => {
    const body = guestLoginSchema.parse(request.body);
    const user = await channelService.guestLogin(body);

    return { user };
  });

  app.get("/api/users/:userId", async (request) => {
    const params = z.object({ userId: z.string().min(1) }).parse(request.params);
    const user = await channelService.getUserState(params.userId);

    return { user };
  });

  app.put("/api/users/:userId/state", async (request) => {
    const params = z.object({ userId: z.string().min(1) }).parse(request.params);
    const body = saveUserStateSchema.parse(request.body);
    const user = await channelService.saveUserState(params.userId, body);

    return { user };
  });

  app.post("/api/users/:userId/inventory-key-validation", async (request) => {
    const params = z.object({ userId: z.string().min(1) }).parse(request.params);
    const body = validateInventoryKeysSchema.parse(request.body);
    const validation = await channelService.validateUserInventoryKeys(params.userId, body);

    return { validation };
  });

  app.post("/api/users/:userId/item-acquisitions", async (request) => {
    const params = z.object({ userId: z.string().min(1) }).parse(request.params);
    const body = itemAcquisitionSchema.parse(request.body);
    const acquisition = await channelService.recordItemAcquisition(params.userId, body);

    return { acquisition };
  });
};
