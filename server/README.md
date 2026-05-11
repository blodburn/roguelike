# SAMSARA Server

Unity 클라이언트용 백엔드 초안입니다. 현재 목표는 다음 3가지를 바로 받치는 것입니다.

1. 게임 시작/종료를 서버에서 기록
2. 기본 유저 데이터 저장
3. 2~3인 채널 기반 동시 플레이

## Stack

- Node.js + TypeScript
- Fastify
- Socket.IO
- Prisma
- MySQL

## Folder Layout

```text
server
├── prisma/schema.prisma
├── src/app.ts
├── src/config/env.ts
├── src/lib/prisma.ts
├── src/lib/realtime.ts
├── src/routes
└── src/services/channel-service.ts
```

## Quick Start

```bash
cd server
cp .env.example .env
npm install
npx prisma generate
npx prisma db push
npm run dev
```

## REST API

### 1. 게스트 로그인 / 유저 확보

`POST /api/users/guest-login`

```json
{
  "deviceId": "unity-device-001",
  "displayName": "Yacha"
}
```

### 2. 게임 시작 / 종료 확인

`POST /api/game-sessions/start`

```json
{
  "userId": "USER_ID",
  "channelId": "CHANNEL_ID",
  "clientVersion": "0.1.0"
}
```

`POST /api/game-sessions/end`

```json
{
  "sessionId": "SESSION_ID"
}
```

### 3. 유저 데이터 저장

`PUT /api/users/:userId/state`

```json
{
  "level": 5,
  "experience": 130,
  "gold": 200,
  "lastStageId": "stage_forest_01",
  "lastStageCellX": 12,
  "lastStageCellZ": 4,
  "inventory": {
    "items": [
      { "itemId": "weapon_yacha_basic", "quantity": 1 }
    ]
  },
  "equipment": {
    "weapon": "weapon_yacha_basic"
  }
}
```

### 4. 채널 생성 / 참가 / 이탈

`POST /api/channels`

```json
{
  "hostUserId": "USER_ID",
  "name": "Village Run",
  "maxPlayers": 3
}
```

`POST /api/channels/:channelId/join`

```json
{
  "userId": "USER_ID"
}
```

`POST /api/channels/:channelId/leave`

```json
{
  "userId": "USER_ID"
}
```

## Socket Events

클라이언트는 소켓 연결 시 `auth.userId`를 넘겨야 합니다.

```ts
const socket = io("http://localhost:4000", {
  auth: { userId }
});
```

지원 이벤트:

- `channel:join`
- `channel:leave`
- `player:ready`
- `player:sync`
- `channel:state`
- `connection:ready`
- `error:message`

`player:sync`는 현재 플레이어 위치/상태를 같은 채널 다른 사용자에게 전달하는 최소 relay입니다. 완전한 authoritative 전투 판정 서버는 아직 아닙니다.

## Recommended Next Steps

1. Unity에서 `PlayerPrefs` 기반 체크포인트를 서버 저장으로 교체
2. 인벤토리/장비 변경 시 `PUT /api/users/:userId/state` 호출
3. 채널 입장 후 소켓으로 위치/애니메이션 상태 동기화
4. 나중에 Redis adapter를 붙여 멀티 인스턴스 확장
