import { FastifyInstance } from "fastify";
import {
  CurrencyEventType,
  CurrencyFlowDirection,
  ItemAuditEventType
} from "@prisma/client";
import { z } from "zod";

import { ChannelService } from "../services/channel-service.js";

const userParamsSchema = z.object({
  userId: z.string().min(1)
});

const itemTrailParamsSchema = z.object({
  itemInstanceId: z.string().min(1)
});

const itemAuditEventSchema = z.object({
  itemInstanceId: z.string().min(1),
  templateId: z.string().min(1),
  quantity: z.number().int().min(1).optional(),
  eventType: z.nativeEnum(ItemAuditEventType),
  sourceState: z.string().min(1).optional(),
  targetState: z.string().min(1).optional(),
  sourceLabel: z.string().min(1).optional(),
  actorUserId: z.string().min(1).optional(),
  otherUserId: z.string().min(1).optional(),
  requestId: z.string().min(1).optional(),
  metadata: z.unknown().optional()
});

const itemAuditListQuerySchema = z.object({
  limit: z.coerce.number().int().min(1).max(100).optional(),
  itemInstanceId: z.string().min(1).optional()
});

const currencyEventSchema = z.object({
  direction: z.nativeEnum(CurrencyFlowDirection),
  eventType: z.nativeEnum(CurrencyEventType),
  amount: z.number().int().min(1),
  sourceLabel: z.string().min(1).optional(),
  actorUserId: z.string().min(1).optional(),
  otherUserId: z.string().min(1).optional(),
  requestId: z.string().min(1).optional(),
  metadata: z.unknown().optional()
});

const currencyTransferSchema = z.object({
  fromUserId: z.string().min(1),
  toUserId: z.string().min(1),
  amount: z.number().int().min(1),
  sourceLabel: z.string().min(1).optional(),
  actorUserId: z.string().min(1).optional(),
  requestId: z.string().min(1).optional(),
  metadata: z.unknown().optional()
});

const currencyLedgerQuerySchema = z.object({
  limit: z.coerce.number().int().min(1).max(100).optional()
});

export const registerAuditRoutes = async (
  app: FastifyInstance,
  channelService: ChannelService
) => {
  app.post("/api/users/:userId/item-audit-events", async (request) => {
    const params = userParamsSchema.parse(request.params);
    const body = itemAuditEventSchema.parse(request.body);
    const event = await channelService.recordItemAuditEvent(params.userId, body);

    return { event };
  });

  app.get("/api/users/:userId/item-audit-events", async (request) => {
    const params = userParamsSchema.parse(request.params);
    const query = itemAuditListQuerySchema.parse(request.query);
    const events = await channelService.listItemAuditEvents(params.userId, query);

    return { events };
  });

  app.get("/api/item-audit/:itemInstanceId", async (request) => {
    const params = itemTrailParamsSchema.parse(request.params);
    const events = await channelService.getItemAuditTrail(params.itemInstanceId);

    return { events };
  });

  app.post("/api/users/:userId/currency-events", async (request) => {
    const params = userParamsSchema.parse(request.params);
    const body = currencyEventSchema.parse(request.body);
    const entry = await channelService.recordCurrencyEvent(params.userId, body);

    return { entry };
  });

  app.post("/api/currency-transfers", async (request) => {
    const body = currencyTransferSchema.parse(request.body);
    const transfer = await channelService.transferCurrency(body);

    return { transfer };
  });

  app.get("/api/users/:userId/currency-ledger", async (request) => {
    const params = userParamsSchema.parse(request.params);
    const query = currencyLedgerQuerySchema.parse(request.query);
    const entries = await channelService.listCurrencyLedger(params.userId, query);

    return { entries };
  });

  app.get("/api/users/:userId/currency-provenance", async (request) => {
    const params = userParamsSchema.parse(request.params);
    const provenance = await channelService.getCurrencyProvenance(params.userId);

    return { provenance };
  });
};
