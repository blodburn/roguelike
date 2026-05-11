import { FastifyInstance } from "fastify";

export const registerHealthRoutes = async (app: FastifyInstance) => {
  app.get("/health", async () => ({
    ok: true,
    service: "samsara-server",
    now: new Date().toISOString()
  }));
};
