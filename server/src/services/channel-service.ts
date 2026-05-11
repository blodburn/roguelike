import { randomBytes } from "node:crypto";

import {
  ChannelStatus,
  CurrencyEventType,
  CurrencyFlowDirection,
  ItemAuditEventType,
  MembershipStatus,
  Prisma,
  PrismaClient,
  SessionStatus
} from "@prisma/client";

export class AppError extends Error {
  constructor(
    message: string,
    public readonly statusCode = 400
  ) {
    super(message);
  }
}

type JsonInput = Prisma.InputJsonValue | typeof Prisma.JsonNull;

type InventoryItemKeySnapshot = {
  itemKey: string;
  quantity: number;
};

type InventoryItemSnapshot = {
  itemId: string;
  quantity: number;
  itemKeys: InventoryItemKeySnapshot[];
};

type InventorySnapshot = {
  items: InventoryItemSnapshot[];
};

type EquipmentSnapshot = {
  entries: Array<{ slot: string; itemId: string; itemKey?: string }>;
};

const userSelect = {
  id: true,
  deviceId: true,
  displayName: true,
  level: true,
  experience: true,
  gold: true,
  lastStageId: true,
  lastStageCellX: true,
  lastStageCellZ: true,
  inventory: true,
  equipment: true,
  metadata: true,
  lastLoginAt: true,
  createdAt: true,
  updatedAt: true
} satisfies Prisma.UserSelect;

const itemAuditEventSelect = {
  id: true,
  userId: true,
  itemInstanceId: true,
  templateId: true,
  quantity: true,
  eventType: true,
  sourceState: true,
  targetState: true,
  sourceLabel: true,
  actorUserId: true,
  otherUserId: true,
  requestId: true,
  metadata: true,
  createdAt: true
} satisfies Prisma.ItemAuditEventSelect;

const currencyLedgerEntrySelect = {
  id: true,
  userId: true,
  direction: true,
  eventType: true,
  amount: true,
  balanceAfter: true,
  sourceLabel: true,
  actorUserId: true,
  otherUserId: true,
  requestId: true,
  metadata: true,
  createdAt: true,
  createdLots: {
    select: {
      id: true,
      amountCreated: true,
      amountRemaining: true,
      sourceEventType: true,
      sourceLabel: true
    }
  },
  consumedLots: {
    select: {
      id: true,
      amount: true,
      lotId: true,
      lot: {
        select: {
          id: true,
          sourceEventType: true,
          sourceLabel: true,
          amountCreated: true
        }
      }
    }
  }
} satisfies Prisma.CurrencyLedgerEntrySelect;

const currencyBalanceLotSelect = {
  id: true,
  userId: true,
  createdByEntryId: true,
  sourceEventType: true,
  sourceLabel: true,
  actorUserId: true,
  otherUserId: true,
  amountCreated: true,
  amountRemaining: true,
  metadata: true,
  createdAt: true,
  updatedAt: true
} satisfies Prisma.CurrencyBalanceLotSelect;

export interface GuestLoginInput {
  deviceId: string;
  displayName?: string;
}

export interface SaveUserStateInput {
  displayName?: string;
  level?: number;
  experience?: number;
  gold?: number;
  lastStageId?: string | null;
  lastStageCellX?: number | null;
  lastStageCellZ?: number | null;
  inventory?: unknown;
  equipment?: unknown;
  metadata?: unknown;
}

export interface ValidateUserInventoryKeysInput {
  inventory?: unknown;
  equipment?: unknown;
}

export interface RecordItemAcquisitionInput {
  templateId: string;
  quantity?: number;
  sourceLabel?: string;
  clientRequestId?: string;
  metadata?: unknown;
}

export interface RecordItemAuditEventInput {
  itemInstanceId: string;
  templateId: string;
  quantity?: number;
  eventType: ItemAuditEventType;
  sourceState?: string;
  targetState?: string;
  sourceLabel?: string;
  actorUserId?: string;
  otherUserId?: string;
  requestId?: string;
  metadata?: unknown;
}

export interface ListItemAuditEventsInput {
  limit?: number;
  itemInstanceId?: string;
}

export interface RecordCurrencyEventInput {
  direction: CurrencyFlowDirection;
  eventType: CurrencyEventType;
  amount: number;
  sourceLabel?: string;
  actorUserId?: string;
  otherUserId?: string;
  requestId?: string;
  metadata?: unknown;
}

export interface TransferCurrencyInput {
  fromUserId: string;
  toUserId: string;
  amount: number;
  sourceLabel?: string;
  actorUserId?: string;
  requestId?: string;
  metadata?: unknown;
}

export interface ListCurrencyLedgerInput {
  limit?: number;
}

export interface CreateChannelInput {
  hostUserId: string;
  name?: string;
  maxPlayers: 2 | 3;
}

export interface JoinChannelInput {
  channelId: string;
  userId: string;
}

export interface LeaveChannelInput {
  channelId: string;
  userId: string;
}

export interface AttachSocketInput {
  channelId: string;
  userId: string;
  socketId: string;
}

export interface ReadyStateInput {
  channelId: string;
  userId: string;
  ready: boolean;
}

export interface StartSessionInput {
  userId: string;
  channelId?: string;
  clientVersion?: string;
  metadata?: unknown;
}

export interface EndSessionInput {
  sessionId: string;
  metadata?: unknown;
}

export interface SessionHeartbeatInput {
  sessionId: string;
  metadata?: unknown;
}

export class ChannelService {
  constructor(private readonly prisma: PrismaClient) {}

  async guestLogin(input: GuestLoginInput) {
    const deviceId = input.deviceId.trim();
    const displayName =
      input.displayName?.trim() ||
      `Player-${deviceId.slice(Math.max(0, deviceId.length - 4))}`;

    return this.prisma.user.upsert({
      where: { deviceId },
      update: {
        displayName,
        lastLoginAt: new Date()
      },
      create: {
        deviceId,
        displayName,
        lastLoginAt: new Date()
      },
      select: userSelect
    });
  }

  async getUserState(userId: string) {
    const user = await this.prisma.user.findUnique({
      where: { id: userId },
      select: userSelect
    });

    if (!user)
      throw new AppError("사용자를 찾을 수 없습니다.", 404);

    return user;
  }

  async saveUserState(userId: string, input: SaveUserStateInput) {
    if (input.inventory !== undefined || input.equipment !== undefined) {
      const validation = await this.validateUserInventoryKeys(userId, {
        inventory: input.inventory,
        equipment: input.equipment
      });

      if (!validation.isValid)
        throw new AppError("아이템 키 검증에 실패해 유저 상태를 저장하지 않았습니다.", 409);
    }

    const existingUser = await this.ensureUser(userId);

    return this.prisma.$transaction(async (tx) => {
      if (input.gold !== undefined && input.gold !== existingUser.gold) {
        const delta = input.gold - existingUser.gold;
        await this.appendCurrencyEventTx(tx, userId, {
          direction: delta >= 0 ? CurrencyFlowDirection.CREDIT : CurrencyFlowDirection.DEBIT,
          eventType: CurrencyEventType.CLIENT_STATE_SYNC,
          amount: Math.abs(delta),
          sourceLabel: "Client State Sync",
          metadata: {
            requestedGold: input.gold,
            previousGold: existingUser.gold
          }
        });
      }

      return tx.user.update({
        where: { id: userId },
        data: {
          ...(input.displayName !== undefined ? { displayName: input.displayName.trim() } : {}),
          ...(input.level !== undefined ? { level: input.level } : {}),
          ...(input.experience !== undefined ? { experience: input.experience } : {}),
          ...(input.lastStageId !== undefined ? { lastStageId: input.lastStageId } : {}),
          ...(input.lastStageCellX !== undefined ? { lastStageCellX: input.lastStageCellX } : {}),
          ...(input.lastStageCellZ !== undefined ? { lastStageCellZ: input.lastStageCellZ } : {}),
          ...(input.inventory !== undefined
            ? { inventory: this.toJson(this.normalizeInventorySnapshot(input.inventory)) }
            : {}),
          ...(input.equipment !== undefined
            ? { equipment: this.toJson(this.normalizeEquipmentSnapshot(input.equipment)) }
            : {}),
          ...(input.metadata !== undefined ? { metadata: this.toJson(input.metadata) } : {})
        },
        select: userSelect
      });
    });
  }

  async validateUserInventoryKeys(userId: string, input: ValidateUserInventoryKeysInput) {
    const user = await this.getUserState(userId);

    const clientInventory = this.normalizeInventorySnapshot(input.inventory);
    const clientEquipment = this.normalizeEquipmentSnapshot(input.equipment);
    const serverInventory = this.normalizeInventorySnapshot(user.inventory);
    const serverEquipment = this.normalizeEquipmentSnapshot(user.equipment);

    const clientInventoryKeys = this.extractInventoryKeys(clientInventory);
    const clientEquipmentKeys = this.extractEquipmentKeys(clientEquipment);
    const serverInventoryKeys = this.extractInventoryKeys(serverInventory);
    const serverEquipmentKeys = this.extractEquipmentKeys(serverEquipment);

    const clientOwnedItemKeys = this.mergeItemKeys(clientInventoryKeys, clientEquipmentKeys);
    const serverOwnedItemKeys = this.mergeItemKeys(serverInventoryKeys, serverEquipmentKeys);
    const missingOnServer = this.diffItemKeys(clientOwnedItemKeys, serverOwnedItemKeys);
    const missingOnClient = this.diffItemKeys(serverOwnedItemKeys, clientOwnedItemKeys);
    const unkeyedClientItems = this.findUnkeyedInventoryItems(clientInventory);

    return {
      userId,
      comparedAt: new Date().toISOString(),
      isValid: missingOnServer.length === 0 && missingOnClient.length === 0 && unkeyedClientItems.length === 0,
      clientOwnedItemKeys,
      serverOwnedItemKeys,
      missingOnServer,
      missingOnClient,
      unkeyedClientItems,
      inventory: {
        clientItemKeys: clientInventoryKeys,
        serverItemKeys: serverInventoryKeys
      },
      equipment: {
        clientItemKeys: clientEquipmentKeys,
        serverItemKeys: serverEquipmentKeys
      }
    };
  }

  async recordItemAcquisition(userId: string, input: RecordItemAcquisitionInput) {
    await this.ensureUser(userId);

    const templateId = this.requireNonBlank(input.templateId, "templateId");
    const quantity = this.normalizeQuantity(input.quantity);
    const sourceLabel = this.normalizeOptionalText(input.sourceLabel) ?? "Client Pickup";
    const requestId = this.normalizeOptionalText(input.clientRequestId);

    return this.prisma.$transaction(async (tx) => {
      if (requestId) {
        const existingEvent = await tx.itemAuditEvent.findFirst({
          where: {
            userId,
            requestId
          },
          orderBy: {
            createdAt: "desc"
          },
          select: itemAuditEventSelect
        });

        if (existingEvent) {
          return {
            itemKey: existingEvent.itemInstanceId,
            templateId: existingEvent.templateId,
            quantity: existingEvent.quantity,
            event: existingEvent,
            replayed: true
          };
        }
      }

      const itemKey = this.generateItemKey();
      const metadata = this.isRecord(input.metadata)
        ? {
            ...input.metadata,
            clientRequestId: requestId ?? null
          }
        : {
            clientRequestId: requestId ?? null
          };

      const event = await tx.itemAuditEvent.create({
        data: {
          userId,
          itemInstanceId: itemKey,
          templateId,
          quantity,
          eventType: ItemAuditEventType.PICKUP,
          sourceState: "WORLD",
          targetState: "INVENTORY",
          sourceLabel,
          requestId,
          metadata: this.toJson(metadata)
        },
        select: itemAuditEventSelect
      });

      const user = await tx.user.findUnique({
        where: { id: userId },
        select: { inventory: true }
      });
      const nextInventory = this.addItemKeyToInventory(user?.inventory, templateId, quantity, itemKey);
      await tx.user.update({
        where: { id: userId },
        data: {
          inventory: this.toJson(nextInventory)
        }
      });

      return {
        itemKey,
        templateId,
        quantity,
        event,
        replayed: false
      };
    });
  }

  async recordItemAuditEvent(userId: string, input: RecordItemAuditEventInput) {
    await this.ensureUser(userId);

    const itemInstanceId = this.requireNonBlank(input.itemInstanceId, "itemInstanceId");
    const templateId = this.requireNonBlank(input.templateId, "templateId");

    return this.prisma.itemAuditEvent.create({
      data: {
        userId,
        itemInstanceId,
        templateId,
        quantity: this.normalizeQuantity(input.quantity),
        eventType: input.eventType,
        sourceState: this.normalizeOptionalText(input.sourceState),
        targetState: this.normalizeOptionalText(input.targetState),
        sourceLabel: this.normalizeOptionalText(input.sourceLabel),
        actorUserId: this.normalizeOptionalText(input.actorUserId),
        otherUserId: this.normalizeOptionalText(input.otherUserId),
        requestId: this.normalizeOptionalText(input.requestId),
        metadata: input.metadata !== undefined ? this.toJson(input.metadata) : undefined
      },
      select: itemAuditEventSelect
    });
  }

  async listItemAuditEvents(userId: string, input: ListItemAuditEventsInput = {}) {
    await this.ensureUser(userId);

    const limit = this.normalizeListLimit(input.limit);
    const itemInstanceId = this.normalizeOptionalText(input.itemInstanceId);

    return this.prisma.itemAuditEvent.findMany({
      where: {
        userId,
        ...(itemInstanceId ? { itemInstanceId } : {})
      },
      orderBy: { createdAt: "desc" },
      take: limit,
      select: itemAuditEventSelect
    });
  }

  async getItemAuditTrail(itemInstanceId: string) {
    const normalizedItemInstanceId = this.requireNonBlank(itemInstanceId, "itemInstanceId");

    return this.prisma.itemAuditEvent.findMany({
      where: {
        itemInstanceId: normalizedItemInstanceId
      },
      orderBy: { createdAt: "asc" },
      select: itemAuditEventSelect
    });
  }

  async recordCurrencyEvent(userId: string, input: RecordCurrencyEventInput) {
    await this.ensureUser(userId);

    return this.prisma.$transaction(async (tx) =>
      this.appendCurrencyEventTx(tx, userId, input)
    );
  }

  async transferCurrency(input: TransferCurrencyInput) {
    const fromUserId = this.requireNonBlank(input.fromUserId, "fromUserId");
    const toUserId = this.requireNonBlank(input.toUserId, "toUserId");
    if (fromUserId === toUserId)
      throw new AppError("같은 사용자에게는 송금할 수 없습니다.", 400);

    const amount = this.normalizePositiveAmount(input.amount, "amount");
    await this.ensureUser(fromUserId);
    await this.ensureUser(toUserId);

    return this.prisma.$transaction(async (tx) => {
      const debit = await this.appendCurrencyEventTx(tx, fromUserId, {
        direction: CurrencyFlowDirection.DEBIT,
        eventType: CurrencyEventType.PLAYER_TRANSFER_OUT,
        amount,
        sourceLabel: input.sourceLabel ?? "Player Transfer Out",
        actorUserId: this.normalizeOptionalText(input.actorUserId) ?? fromUserId,
        otherUserId: toUserId,
        requestId: input.requestId,
        metadata: input.metadata
      });

      const creditMetadata = this.isRecord(input.metadata)
        ? {
            ...input.metadata,
            transfer: {
              fromUserId,
              senderLedgerEntryId: debit.id
            }
          }
        : {
            transfer: {
              fromUserId,
              senderLedgerEntryId: debit.id
            }
          };

      const credit = await this.appendCurrencyEventTx(tx, toUserId, {
        direction: CurrencyFlowDirection.CREDIT,
        eventType: CurrencyEventType.PLAYER_TRANSFER_IN,
        amount,
        sourceLabel: input.sourceLabel ?? "Player Transfer In",
        actorUserId: this.normalizeOptionalText(input.actorUserId) ?? fromUserId,
        otherUserId: fromUserId,
        requestId: input.requestId,
        metadata: creditMetadata
      });

      return {
        debit,
        credit
      };
    });
  }

  async listCurrencyLedger(userId: string, input: ListCurrencyLedgerInput = {}) {
    await this.ensureUser(userId);

    return this.prisma.currencyLedgerEntry.findMany({
      where: { userId },
      orderBy: { createdAt: "desc" },
      take: this.normalizeListLimit(input.limit),
      select: currencyLedgerEntrySelect
    });
  }

  async getCurrencyProvenance(userId: string) {
    const user = await this.ensureUser(userId);
    const lots = await this.prisma.currencyBalanceLot.findMany({
      where: {
        userId,
        amountRemaining: {
          gt: 0
        }
      },
      orderBy: [
        { createdAt: "asc" },
        { id: "asc" }
      ],
      select: currencyBalanceLotSelect
    });

    const trackedAmount = lots.reduce((sum, lot) => sum + lot.amountRemaining, 0);
    const untrackedAmount = Math.max(0, user.gold - trackedAmount);

    return {
      userId,
      gold: user.gold,
      trackedAmount,
      untrackedAmount,
      lots
    };
  }

  async startGameSession(input: StartSessionInput) {
    await this.ensureUser(input.userId);

    if (input.channelId) {
      await this.ensureChannel(input.channelId);
      await this.prisma.channel.update({
        where: { id: input.channelId },
        data: { status: ChannelStatus.IN_GAME }
      });
    }

    return this.prisma.gameSession.create({
      data: {
        userId: input.userId,
        channelId: input.channelId,
        clientVersion: input.clientVersion,
        metadata: input.metadata !== undefined ? this.toJson(input.metadata) : undefined,
        status: SessionStatus.ACTIVE
      }
    });
  }

  async endGameSession(input: EndSessionInput) {
    const existing = await this.prisma.gameSession.findUnique({
      where: { id: input.sessionId }
    });

    if (!existing)
      throw new AppError("게임 세션을 찾을 수 없습니다.", 404);

    const session = await this.prisma.gameSession.update({
      where: { id: input.sessionId },
      data: {
        status: SessionStatus.ENDED,
        endedAt: new Date(),
        ...(input.metadata !== undefined ? { metadata: this.toJson(input.metadata) } : {})
      }
    });

    if (session.channelId) {
      const activeSessions = await this.prisma.gameSession.count({
        where: {
          channelId: session.channelId,
          status: SessionStatus.ACTIVE
        }
      });

      if (activeSessions === 0) {
        await this.prisma.channel.update({
          where: { id: session.channelId },
          data: { status: ChannelStatus.OPEN }
        });
      }
    }

    return session;
  }

  async heartbeatGameSession(input: SessionHeartbeatInput) {
    const existing = await this.prisma.gameSession.findUnique({
      where: { id: input.sessionId }
    });

    if (!existing)
      throw new AppError("게임 세션을 찾을 수 없습니다.", 404);

    if (existing.status !== SessionStatus.ACTIVE)
      throw new AppError("활성 게임 세션만 heartbeat를 보낼 수 있습니다.", 409);

    const mergedMetadata = this.mergeSessionMetadata(existing.metadata, input.metadata);
    const session = await this.prisma.gameSession.update({
      where: { id: input.sessionId },
      data: {
        metadata: this.toJson(mergedMetadata)
      }
    });

    return {
      session,
      heartbeat: this.extractHeartbeatSnapshot(mergedMetadata)
    };
  }

  async createChannel(input: CreateChannelInput) {
    await this.ensureUser(input.hostUserId);

    const channel = await this.prisma.channel.create({
      data: {
        code: await this.generateUniqueChannelCode(),
        name: input.name?.trim() || "SAMSARA Channel",
        maxPlayers: input.maxPlayers,
        participants: {
          create: {
            userId: input.hostUserId,
            isHost: true,
            status: MembershipStatus.DISCONNECTED
          }
        }
      }
    });

    return this.getChannelState(channel.id);
  }

  async joinChannel(input: JoinChannelInput) {
    await this.ensureUser(input.userId);
    const channel = await this.ensureChannel(input.channelId);

    const existing = await this.prisma.channelMembership.findUnique({
      where: {
        channelId_userId: {
          channelId: input.channelId,
          userId: input.userId
        }
      }
    });

    if (existing && existing.status !== MembershipStatus.LEFT)
      return this.getChannelState(input.channelId);

    const memberCount = await this.prisma.channelMembership.count({
      where: {
        channelId: input.channelId,
        status: {
          in: [MembershipStatus.CONNECTED, MembershipStatus.DISCONNECTED]
        }
      }
    });

    if (memberCount >= channel.maxPlayers)
      throw new AppError("채널 인원이 가득 찼습니다.", 409);

    if (existing) {
      await this.prisma.channelMembership.update({
        where: { id: existing.id },
        data: {
          status: MembershipStatus.DISCONNECTED,
          socketId: null,
          readyState: false,
          leftAt: null
        }
      });
    } else {
      await this.prisma.channelMembership.create({
        data: {
          channelId: input.channelId,
          userId: input.userId,
          status: MembershipStatus.DISCONNECTED
        }
      });
    }

    return this.getChannelState(input.channelId);
  }

  async leaveChannel(input: LeaveChannelInput) {
    const membership = await this.prisma.channelMembership.findUnique({
      where: {
        channelId_userId: {
          channelId: input.channelId,
          userId: input.userId
        }
      }
    });

    if (!membership || membership.status === MembershipStatus.LEFT)
      throw new AppError("채널 참여 정보를 찾을 수 없습니다.", 404);

    await this.prisma.channelMembership.update({
      where: { id: membership.id },
      data: {
        status: MembershipStatus.LEFT,
        socketId: null,
        readyState: false,
        leftAt: new Date()
      }
    });

    await this.refreshChannelStatus(input.channelId);
    return this.getChannelState(input.channelId);
  }

  async attachSocket(input: AttachSocketInput) {
    const membership = await this.prisma.channelMembership.findUnique({
      where: {
        channelId_userId: {
          channelId: input.channelId,
          userId: input.userId
        }
      }
    });

    if (!membership || membership.status === MembershipStatus.LEFT)
      throw new AppError("채널에 먼저 참가해야 합니다.", 403);

    await this.prisma.channelMembership.update({
      where: { id: membership.id },
      data: {
        socketId: input.socketId,
        status: MembershipStatus.CONNECTED,
        leftAt: null
      }
    });

    return this.getChannelState(input.channelId);
  }

  async setReadyState(input: ReadyStateInput) {
    const membership = await this.prisma.channelMembership.findUnique({
      where: {
        channelId_userId: {
          channelId: input.channelId,
          userId: input.userId
        }
      }
    });

    if (!membership || membership.status === MembershipStatus.LEFT)
      throw new AppError("채널 참여 정보를 찾을 수 없습니다.", 404);

    await this.prisma.channelMembership.update({
      where: { id: membership.id },
      data: { readyState: input.ready }
    });

    return this.getChannelState(input.channelId);
  }

  async detachSocket(socketId: string) {
    const memberships = await this.prisma.channelMembership.findMany({
      where: { socketId },
      select: { channelId: true }
    });

    if (memberships.length === 0)
      return [];

    await this.prisma.channelMembership.updateMany({
      where: { socketId },
      data: {
        socketId: null,
        readyState: false,
        status: MembershipStatus.DISCONNECTED
      }
    });

    return [...new Set(memberships.map((membership) => membership.channelId))];
  }

  async getChannelState(channelId: string) {
    const channel = await this.prisma.channel.findUnique({
      where: { id: channelId },
      select: {
        id: true,
        code: true,
        name: true,
        status: true,
        maxPlayers: true,
        createdAt: true,
        updatedAt: true,
        participants: {
          where: {
            status: {
              not: MembershipStatus.LEFT
            }
          },
          orderBy: { joinedAt: "asc" },
          select: {
            userId: true,
            socketId: true,
            isHost: true,
            readyState: true,
            status: true,
            joinedAt: true,
            user: {
              select: {
                id: true,
                displayName: true,
                level: true,
                lastStageId: true
              }
            }
          }
        }
      }
    });

    if (!channel)
      throw new AppError("채널을 찾을 수 없습니다.", 404);

    return channel;
  }

  private async ensureUser(userId: string) {
    const user = await this.prisma.user.findUnique({
      where: { id: userId },
      select: {
        id: true,
        gold: true
      }
    });

    if (!user)
      throw new AppError("사용자를 찾을 수 없습니다.", 404);

    return user;
  }

  private async ensureChannel(channelId: string) {
    const channel = await this.prisma.channel.findUnique({
      where: { id: channelId }
    });

    if (!channel)
      throw new AppError("채널을 찾을 수 없습니다.", 404);

    if (channel.status === ChannelStatus.CLOSED)
      throw new AppError("닫힌 채널에는 참가할 수 없습니다.", 409);

    return channel;
  }

  private async refreshChannelStatus(channelId: string) {
    const memberCount = await this.prisma.channelMembership.count({
      where: {
        channelId,
        status: {
          in: [MembershipStatus.CONNECTED, MembershipStatus.DISCONNECTED]
        }
      }
    });

    await this.prisma.channel.update({
      where: { id: channelId },
      data: {
        status: memberCount === 0 ? ChannelStatus.CLOSED : ChannelStatus.OPEN
      }
    });
  }

  private async generateUniqueChannelCode() {
    for (let attempt = 0; attempt < 10; attempt += 1) {
      const code = randomBytes(3).toString("hex").toUpperCase();
      const exists = await this.prisma.channel.findUnique({
        where: { code },
        select: { id: true }
      });

      if (!exists)
        return code;
    }

    throw new AppError("채널 코드를 생성하지 못했습니다. 다시 시도해 주세요.", 500);
  }

  private async appendCurrencyEventTx(
    tx: Prisma.TransactionClient,
    userId: string,
    input: RecordCurrencyEventInput
  ) {
    const amount = this.normalizePositiveAmount(input.amount, "amount");
    const user = await tx.user.findUnique({
      where: { id: userId },
      select: {
        id: true,
        gold: true
      }
    });

    if (!user)
      throw new AppError("사용자를 찾을 수 없습니다.", 404);

    await this.ensureCurrencyLotCoverageTx(tx, userId, user.gold);

    const previousGold = user.gold;
    const direction = input.direction;
    const balanceAfter = direction === CurrencyFlowDirection.CREDIT
      ? previousGold + amount
      : previousGold - amount;

    if (balanceAfter < 0)
      throw new AppError("보유 금액이 부족합니다.", 409);

    const metadataJson = input.metadata !== undefined ? this.toJson(input.metadata) : undefined;
    const sourceLabel = this.normalizeOptionalText(input.sourceLabel);
    const actorUserId = this.normalizeOptionalText(input.actorUserId);
    const otherUserId = this.normalizeOptionalText(input.otherUserId);
    const requestId = this.normalizeOptionalText(input.requestId);

    const entry = await tx.currencyLedgerEntry.create({
      data: {
        userId,
        direction,
        eventType: input.eventType,
        amount,
        balanceAfter,
        sourceLabel,
        actorUserId,
        otherUserId,
        requestId,
        metadata: metadataJson
      },
      select: {
        id: true,
        userId: true,
        direction: true,
        eventType: true,
        amount: true,
        balanceAfter: true,
        sourceLabel: true,
        actorUserId: true,
        otherUserId: true,
        requestId: true,
        metadata: true,
        createdAt: true
      }
    });

    if (direction === CurrencyFlowDirection.CREDIT) {
      await tx.currencyBalanceLot.create({
        data: {
          userId,
          createdByEntryId: entry.id,
          sourceEventType: input.eventType,
          sourceLabel,
          actorUserId,
          otherUserId,
          amountCreated: amount,
          amountRemaining: amount,
          metadata: metadataJson
        }
      });
    } else {
      await this.consumeCurrencyLotsTx(tx, userId, entry.id, amount);
    }

    await tx.user.update({
      where: { id: userId },
      data: {
        gold: balanceAfter
      }
    });

    return tx.currencyLedgerEntry.findUniqueOrThrow({
      where: { id: entry.id },
      select: currencyLedgerEntrySelect
    });
  }

  private async ensureCurrencyLotCoverageTx(
    tx: Prisma.TransactionClient,
    userId: string,
    currentGold: number
  ) {
    const aggregate = await tx.currencyBalanceLot.aggregate({
      where: {
        userId,
        amountRemaining: {
          gt: 0
        }
      },
      _sum: {
        amountRemaining: true
      }
    });

    const trackedAmount = aggregate._sum.amountRemaining ?? 0;
    const missingAmount = Math.max(0, currentGold - trackedAmount);
    if (missingAmount <= 0)
      return;

    const restoreEntry = await tx.currencyLedgerEntry.create({
      data: {
        userId,
        direction: CurrencyFlowDirection.CREDIT,
        eventType: CurrencyEventType.RESTORE,
        amount: missingAmount,
        balanceAfter: currentGold,
        sourceLabel: "Legacy Balance Restore",
        metadata: this.toJson({
          kind: "legacy-balance-coverage",
          currentGold,
          trackedAmount
        })
      },
      select: {
        id: true
      }
    });

    await tx.currencyBalanceLot.create({
      data: {
        userId,
        createdByEntryId: restoreEntry.id,
        sourceEventType: CurrencyEventType.RESTORE,
        sourceLabel: "Legacy Balance Restore",
        amountCreated: missingAmount,
        amountRemaining: missingAmount,
        metadata: this.toJson({
          kind: "legacy-balance-coverage"
        })
      }
    });
  }

  private async consumeCurrencyLotsTx(
    tx: Prisma.TransactionClient,
    userId: string,
    consumedByEntryId: string,
    amount: number
  ) {
    let remaining = amount;
    const lots = await tx.currencyBalanceLot.findMany({
      where: {
        userId,
        amountRemaining: {
          gt: 0
        }
      },
      orderBy: [
        { createdAt: "asc" },
        { id: "asc" }
      ],
      select: {
        id: true,
        amountRemaining: true
      }
    });

    for (const lot of lots) {
      if (remaining <= 0)
        break;

      const consumed = Math.min(remaining, lot.amountRemaining);
      if (consumed <= 0)
        continue;

      await tx.currencyBalanceLot.update({
        where: { id: lot.id },
        data: {
          amountRemaining: {
            decrement: consumed
          }
        }
      });

      await tx.currencyLotAllocation.create({
        data: {
          lotId: lot.id,
          consumedByEntryId,
          amount: consumed
        }
      });

      remaining -= consumed;
    }

    if (remaining > 0)
      throw new AppError("소비할 금액 provenance lot이 부족합니다.", 409);
  }

  private toJson(value: unknown): JsonInput {
    if (value === null)
      return Prisma.JsonNull;

    return value as Prisma.InputJsonValue;
  }

  private mergeSessionMetadata(existing: unknown, incoming: unknown) {
    const baseMetadata = this.isRecord(existing) ? this.cloneRecord(existing) : {};
    const incomingMetadata = this.isRecord(incoming) ? this.cloneRecord(incoming) : {};
    const nextHeartbeat = this.isRecord(incomingMetadata.heartbeat)
      ? this.cloneRecord(incomingMetadata.heartbeat)
      : {};
    const previousHeartbeatCount = this.readInt(baseMetadata.heartbeatCount);
    const nextHeartbeatCount = previousHeartbeatCount + 1;

    baseMetadata.heartbeat = nextHeartbeat;
    baseMetadata.heartbeatCount = nextHeartbeatCount;
    baseMetadata.lastHeartbeatAt =
      typeof nextHeartbeat.sentAt === "string" && nextHeartbeat.sentAt.trim().length > 0
        ? nextHeartbeat.sentAt.trim()
        : new Date().toISOString();

    for (const [key, value] of Object.entries(incomingMetadata)) {
      if (key === "heartbeat")
        continue;
      baseMetadata[key] = value;
    }

    return baseMetadata;
  }

  private extractHeartbeatSnapshot(metadata: Record<string, unknown>) {
    const heartbeat = this.isRecord(metadata.heartbeat) ? metadata.heartbeat : {};

    return {
      count: this.readInt(metadata.heartbeatCount),
      lastHeartbeatAt:
        typeof metadata.lastHeartbeatAt === "string" ? metadata.lastHeartbeatAt : null,
      reason: typeof heartbeat.reason === "string" ? heartbeat.reason : null,
      scene: typeof heartbeat.scene === "string" ? heartbeat.scene : null,
      stageId: this.isRecord(heartbeat.stage) && typeof heartbeat.stage.stageId === "string"
        ? heartbeat.stage.stageId
        : null
    };
  }

  private normalizeInventorySnapshot(value: unknown): InventorySnapshot | null {
    if (value === null || value === undefined)
      return null;

    const sourceItems = Array.isArray(value)
      ? value
      : this.isRecord(value) && Array.isArray(value.items)
        ? value.items
        : [];

    const itemsByItemId = new Map<string, InventoryItemSnapshot>();
    for (const entry of sourceItems) {
      if (!this.isRecord(entry))
        continue;

      const itemId = this.normalizeItemId(entry.itemId);
      if (!itemId)
        continue;

      const quantity = this.normalizeQuantity(entry.quantity);
      const existing = itemsByItemId.get(itemId) ?? {
        itemId,
        quantity: 0,
        itemKeys: []
      };

      existing.quantity += quantity;
      existing.itemKeys.push(...this.extractItemKeySnapshots(entry, quantity));
      itemsByItemId.set(itemId, existing);
    }

    const items = [...itemsByItemId.values()]
      .sort((left, right) => left.itemId.localeCompare(right.itemId))
      .map((entry) => ({
        itemId: entry.itemId,
        quantity: entry.quantity,
        itemKeys: this.mergeItemKeySnapshots(entry.itemKeys)
      }));

    return { items };
  }

  private normalizeEquipmentSnapshot(value: unknown): EquipmentSnapshot | null {
    if (value === null || value === undefined)
      return null;

    const itemsBySlot = new Map<string, { itemId: string; itemKey?: string }>();

    if (Array.isArray(value)) {
      this.collectEquipmentEntries(value, itemsBySlot);
    } else if (this.isRecord(value) && Array.isArray(value.entries)) {
      this.collectEquipmentEntries(value.entries, itemsBySlot);
    } else if (this.isRecord(value)) {
      for (const [slotRaw, itemValue] of Object.entries(value)) {
        if (slotRaw === "entries")
          continue;

        const slot = this.normalizeEquipmentSlot(slotRaw);
        if (!slot)
          continue;

        itemsBySlot.set(slot, { itemId: this.normalizeItemId(itemValue) ?? "" });
      }
    }

    const entries = [...itemsBySlot.entries()]
      .sort(([left], [right]) => left.localeCompare(right))
      .map(([slot, entry]) => ({
        slot,
        itemId: entry.itemId,
        ...(entry.itemKey ? { itemKey: entry.itemKey } : {})
      }));

    return { entries };
  }

  private collectEquipmentEntries(
    entries: unknown[],
    itemsBySlot: Map<string, { itemId: string; itemKey?: string }>
  ) {
    for (const entry of entries) {
      if (!this.isRecord(entry))
        continue;

      const slot = this.normalizeEquipmentSlot(entry.slot);
      if (!slot)
        continue;

      const itemKey = this.normalizeItemKey(entry.itemKey) ?? this.normalizeItemKey(entry.key);
      itemsBySlot.set(slot, {
        itemId: this.normalizeItemId(entry.itemId) ?? "",
        ...(itemKey ? { itemKey } : {})
      });
    }
  }

  private extractInventoryKeys(snapshot: InventorySnapshot | null) {
    if (!snapshot)
      return [];

    const itemKeys: string[] = [];
    for (const entry of snapshot.items) {
      for (const key of entry.itemKeys) {
        if (!this.isBlank(key.itemKey))
          itemKeys.push(key.itemKey);
      }
    }

    return [...new Set(itemKeys)].sort((left, right) => left.localeCompare(right));
  }

  private extractEquipmentKeys(snapshot: EquipmentSnapshot | null) {
    if (!snapshot)
      return [];

    const ownedKeys = snapshot.entries
      .map((entry) => entry.itemKey ?? "")
      .filter((itemKey) => !this.isBlank(itemKey));

    return [...new Set(ownedKeys)].sort((left, right) => left.localeCompare(right));
  }

  private mergeItemKeys(...sets: string[][]) {
    const merged = new Set<string>();
    for (const set of sets) {
      for (const itemId of set)
        merged.add(itemId);
    }

    return [...merged].sort((left, right) => left.localeCompare(right));
  }

  private diffItemKeys(source: string[], target: string[]) {
    const targetSet = new Set(target);
    return source.filter((itemId) => !targetSet.has(itemId));
  }

  private findUnkeyedInventoryItems(snapshot: InventorySnapshot | null) {
    if (!snapshot)
      return [];

    return snapshot.items
      .map((entry) => {
        const keyedQuantity = entry.itemKeys.reduce((sum, key) => sum + key.quantity, 0);
        return {
          itemId: entry.itemId,
          quantity: entry.quantity,
          keyedQuantity,
          missingQuantity: Math.max(0, entry.quantity - keyedQuantity)
        };
      })
      .filter((entry) => entry.missingQuantity > 0);
  }

  private extractItemKeySnapshots(entry: Record<string, unknown>, fallbackQuantity: number) {
    const snapshots: InventoryItemKeySnapshot[] = [];

    const directKey = this.normalizeItemKey(entry.itemKey) ?? this.normalizeItemKey(entry.key);
    if (directKey) {
      snapshots.push({
        itemKey: directKey,
        quantity: fallbackQuantity
      });
    }

    if (Array.isArray(entry.itemKeys)) {
      for (const rawKey of entry.itemKeys) {
        if (typeof rawKey === "string") {
          const itemKey = this.normalizeItemKey(rawKey);
          if (itemKey)
            snapshots.push({ itemKey, quantity: 1 });
          continue;
        }

        if (!this.isRecord(rawKey))
          continue;

        const itemKey = this.normalizeItemKey(rawKey.itemKey) ?? this.normalizeItemKey(rawKey.key);
        if (!itemKey)
          continue;

        snapshots.push({
          itemKey,
          quantity: this.normalizeQuantity(rawKey.quantity)
        });
      }
    }

    return snapshots;
  }

  private mergeItemKeySnapshots(itemKeys: InventoryItemKeySnapshot[]) {
    const quantitiesByKey = new Map<string, number>();
    for (const entry of itemKeys) {
      const itemKey = this.normalizeItemKey(entry.itemKey);
      if (!itemKey)
        continue;

      quantitiesByKey.set(itemKey, (quantitiesByKey.get(itemKey) ?? 0) + this.normalizeQuantity(entry.quantity));
    }

    return [...quantitiesByKey.entries()]
      .sort(([left], [right]) => left.localeCompare(right))
      .map(([itemKey, quantity]) => ({
        itemKey,
        quantity
      }));
  }

  private addItemKeyToInventory(value: unknown, itemId: string, quantity: number, itemKey: string): InventorySnapshot {
    const snapshot = this.normalizeInventorySnapshot(value) ?? { items: [] };
    const normalizedItemId = this.requireNonBlank(itemId, "itemId");
    const normalizedItemKey = this.requireNonBlank(itemKey, "itemKey");
    const normalizedQuantity = this.normalizeQuantity(quantity);

    let target = snapshot.items.find((entry) => entry.itemId === normalizedItemId);
    if (!target) {
      target = {
        itemId: normalizedItemId,
        quantity: 0,
        itemKeys: []
      };
      snapshot.items.push(target);
    }

    target.quantity += normalizedQuantity;
    target.itemKeys = this.mergeItemKeySnapshots([
      ...target.itemKeys,
      {
        itemKey: normalizedItemKey,
        quantity: normalizedQuantity
      }
    ]);

    snapshot.items.sort((left, right) => left.itemId.localeCompare(right.itemId));
    return snapshot;
  }

  private generateItemKey() {
    return `ik_${Date.now().toString(36)}_${randomBytes(16).toString("hex")}`;
  }

  private normalizeItemId(value: unknown) {
    if (typeof value !== "string")
      return null;

    const trimmed = value.trim();
    return trimmed.length > 0 ? trimmed : null;
  }

  private normalizeItemKey(value: unknown) {
    if (typeof value !== "string")
      return null;

    const trimmed = value.trim();
    return trimmed.length > 0 ? trimmed : null;
  }

  private normalizeQuantity(value: unknown) {
    if (typeof value === "number" && Number.isFinite(value))
      return Math.max(1, Math.trunc(value));
    if (typeof value === "string") {
      const parsed = Number.parseInt(value, 10);
      if (Number.isFinite(parsed))
        return Math.max(1, parsed);
    }

    return 1;
  }

  private normalizePositiveAmount(value: unknown, label: string) {
    if (typeof value === "number" && Number.isFinite(value)) {
      const normalized = Math.trunc(value);
      if (normalized > 0)
        return normalized;
    }

    if (typeof value === "string") {
      const parsed = Number.parseInt(value, 10);
      if (Number.isFinite(parsed) && parsed > 0)
        return parsed;
    }

    throw new AppError(`${label} 값은 1 이상의 정수여야 합니다.`, 400);
  }

  private normalizeListLimit(value: unknown) {
    if (typeof value === "number" && Number.isFinite(value))
      return Math.min(100, Math.max(1, Math.trunc(value)));
    if (typeof value === "string") {
      const parsed = Number.parseInt(value, 10);
      if (Number.isFinite(parsed))
        return Math.min(100, Math.max(1, parsed));
    }

    return 50;
  }

  private normalizeOptionalText(value: unknown) {
    if (typeof value !== "string")
      return null;

    const trimmed = value.trim();
    return trimmed.length > 0 ? trimmed : null;
  }

  private requireNonBlank(value: unknown, label: string) {
    const normalized = this.normalizeOptionalText(value);
    if (!normalized)
      throw new AppError(`${label} 값은 비어 있을 수 없습니다.`, 400);
    return normalized;
  }

  private normalizeEquipmentSlot(value: unknown) {
    if (typeof value !== "string")
      return null;

    const normalized = value.trim().replace(/\s+/g, "").toLowerCase();
    switch (normalized) {
      case "weapon":
      case "mainhand":
      case "rightarm":
      case "righthand":
        return "RightArm";
      case "hands":
      case "hand":
      case "shield":
      case "lefthand":
      case "leftarm":
      case "offhand":
        return "LeftArm";
      case "feet":
      case "foot":
      case "legs":
      case "leg":
      case "shoes":
        return "Legs";
      case "body":
      case "chest":
      case "armor":
        return "Body";
      case "head":
      case "helmet":
        return "Head";
      case "accessory1":
      case "ring1":
        return "Accessory1";
      case "accessory2":
      case "ring2":
        return "Accessory2";
      default:
        return value.trim().length > 0 ? value.trim() : null;
    }
  }

  private isRecord(value: unknown): value is Record<string, unknown> {
    return typeof value === "object" && value !== null && !Array.isArray(value);
  }

  private isBlank(value: string | null | undefined) {
    return !value || value.trim().length === 0;
  }

  private cloneRecord(value: Record<string, unknown>) {
    return JSON.parse(JSON.stringify(value)) as Record<string, unknown>;
  }

  private readInt(value: unknown) {
    if (typeof value === "number" && Number.isFinite(value))
      return Math.max(0, Math.trunc(value));
    if (typeof value === "string") {
      const parsed = Number.parseInt(value, 10);
      if (Number.isFinite(parsed))
        return Math.max(0, parsed);
    }

    return 0;
  }
}
