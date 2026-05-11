import { Server } from "socket.io";

import { AppError, ChannelService } from "../services/channel-service.js";

const roomName = (channelId: string) => `channel:${channelId}`;

const errorMessage = (error: unknown) => {
  if (error instanceof AppError)
    return error.message;

  if (error instanceof Error)
    return error.message;

  return "알 수 없는 오류가 발생했습니다.";
};

export const registerRealtime = (
  io: Server,
  channelService: ChannelService
) => {
  io.on("connection", (socket) => {
    const userId =
      typeof socket.handshake.auth.userId === "string"
        ? socket.handshake.auth.userId
        : undefined;

    if (!userId) {
      socket.emit("error:message", {
        message: "소켓 연결에는 userId가 필요합니다."
      });
      socket.disconnect();
      return;
    }

    socket.emit("connection:ready", {
      userId,
      socketId: socket.id
    });

    socket.on(
      "channel:join",
      async (
        payload: { channelId: string },
        ack?: (response: Record<string, unknown>) => void
      ) => {
        try {
          const channel = await channelService.attachSocket({
            channelId: payload.channelId,
            userId,
            socketId: socket.id
          });

          await socket.join(roomName(payload.channelId));
          io.to(roomName(payload.channelId)).emit("channel:state", channel);
          ack?.({ ok: true, channel });
        } catch (error) {
          ack?.({ ok: false, error: errorMessage(error) });
        }
      }
    );

    socket.on(
      "channel:leave",
      async (
        payload: { channelId: string },
        ack?: (response: Record<string, unknown>) => void
      ) => {
        try {
          const channel = await channelService.leaveChannel({
            channelId: payload.channelId,
            userId
          });

          await socket.leave(roomName(payload.channelId));
          io.to(roomName(payload.channelId)).emit("channel:state", channel);
          ack?.({ ok: true, channel });
        } catch (error) {
          ack?.({ ok: false, error: errorMessage(error) });
        }
      }
    );

    socket.on(
      "player:ready",
      async (
        payload: { channelId: string; ready: boolean },
        ack?: (response: Record<string, unknown>) => void
      ) => {
        try {
          const channel = await channelService.setReadyState({
            channelId: payload.channelId,
            userId,
            ready: payload.ready
          });

          io.to(roomName(payload.channelId)).emit("channel:state", channel);
          ack?.({ ok: true, channel });
        } catch (error) {
          ack?.({ ok: false, error: errorMessage(error) });
        }
      }
    );

    socket.on("player:sync", (payload: { channelId: string; state: unknown }) => {
      socket.to(roomName(payload.channelId)).emit("player:sync", {
        userId,
        state: payload.state,
        sentAt: new Date().toISOString()
      });
    });

    socket.on("disconnect", async () => {
      const channelIds = await channelService.detachSocket(socket.id);

      await Promise.all(
        channelIds.map(async (channelId) => {
          const channel = await channelService.getChannelState(channelId);
          io.to(roomName(channelId)).emit("channel:state", channel);
        })
      );
    });
  });
};
