# 2D Multiplayer Game

> **Language**: English | [한국어](README_KR.md)

A **server-authoritative** 2D multiplayer game built with **Unity 6** client and **.NET 10** TCP server. Supports up to 2 players with real-time synchronization at 20Hz tick rate.

## Tech Stack

| Layer | Technology |
|-------|-----------|
| Client | Unity 6 (6000.3.6f1), Input System, URP 2D |
| Server | .NET 10, C# Top-level statements |
| Shared | netstandard2.1, Google.Protobuf 3.25.1 |
| Protocol | Protocol Buffers (proto3) |
| Transport | Raw TCP (custom framing) |

## Architecture

### Networking Model

```
Client                          Server
  │                               │
  │──── C2S_MoveInput ──────────▶│  Client sends input only
  │                               │  Server simulates movement
  │◀──── S2C_GameState ──────────│  Server broadcasts state @20Hz
  │                               │
```

- **Server-Authoritative Movement** — The server owns all game state. Clients send target positions; the server simulates movement at a fixed tick rate.
- **Client-side Prediction** — The local player moves immediately without waiting for server response, then reconciles with server state.
- **Server Reconciliation** — When server position diverges from predicted position, the client smoothly interpolates to correct. Teleports if the gap exceeds the threshold.
- **Entity Interpolation** — Remote players are rendered using Source Engine-style snapshot interpolation with a 100ms buffer delay (cl_interp_ratio=2 at 20Hz).

### Packet Framing

```
[4 bytes: payload length][2 bytes: packet type][N bytes: protobuf data]
```

- `PacketRouter<T>` — Generic handler-based packet dispatch
- `PacketSerializer` — ArrayPool-based buffer pooling to minimize GC

### Server Threading

```
Main Thread ──▶ AcceptLoop (client connections)
             ──▶ GameLoop  (tick every 50ms)
                    └── ConcurrentQueue → single-thread event processing
Per Client   ──▶ ReceiveLoop (packet reading)
```

## Project Structure

```
Game/
├── Client/                 # Unity 6 project
│   └── Assets/Script/
│       ├── GameManager.cs          # Player lifecycle & spawn management
│       ├── SceneSetup.cs           # Scene bootstrapper (Camera, Managers)
│       ├── Constants.cs            # Client-side constants
│       ├── Network/
│       │   ├── NetworkManager.cs   # TCP connection & packet dispatch
│       │   └── ClientPacketHandlers.cs
│       ├── Player/
│       │   ├── LocalPlayer.cs      # Prediction + Reconciliation
│       │   └── RemotePlayer.cs     # Snapshot Interpolation
│       └── Shared/                 # Auto-synced from Shared/
│
├── Server/                 # .NET 10 console app
│   ├── Program.cs                  # Entry point
│   ├── NetworkServer.cs            # TCP listener & thread management
│   ├── GameRoom.cs                 # Game loop, tick simulation, state broadcast
│   ├── ClientSession.cs            # Per-client TCP session
│   ├── Constants.cs                # Server-side constants
│   └── Handlers/
│       └── ServerPacketHandlers.cs
│
├── Shared/                 # Shared library (netstandard2.1)
│   ├── Constants/
│   │   └── SharedConstants.cs      # PORT=7777, TICK=50ms, SPEED=5
│   ├── Packet/
│   │   ├── PacketRouter.cs         # Generic packet routing
│   │   └── PacketSerializer.cs     # Framing & serialization
│   └── Generated/
│       ├── Game.cs                 # protoc output
│       └── PacketType.cs           # Auto-generated enum
│
├── Proto/
│   └── game.proto          # Protocol Buffers schema
│
├── generate.sh             # Code generation & sync script
└── Game.sln                # Solution file
```

## Getting Started

### Prerequisites

- [Unity 6](https://unity.com/) (6000.3.6f1 or later)
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [protoc](https://github.com/protocolbuffers/protobuf/releases) (Protocol Buffers compiler)

### 1. Generate Code

```bash
./generate.sh
```

This script:
- Compiles `Proto/game.proto` → `Shared/Generated/Game.cs`
- Auto-generates `PacketType.cs` enum from proto message names
- Syncs `Shared/` sources → `Client/Assets/Script/Shared/`

### 2. Run Server

```bash
cd Server
dotnet run
```

The server starts on **port 7777** and waits for up to 2 players.

### 3. Run Client

1. Open `Client/` folder in Unity Hub
2. Open `Scenes/` and load the main scene
3. Enter Play mode
4. Click anywhere to move your character

### 4. Multiplayer Test

Build the client (`File > Build Settings`) and run two instances — one in the editor and one as a standalone build — both connecting to `127.0.0.1:7777`.

## Game Controls

| Input | Action |
|-------|--------|
| Left Mouse Click | Move to target position |

## Configuration

Key constants defined in `Shared/Constants/SharedConstants.cs`:

| Constant | Value | Description |
|----------|-------|-------------|
| `PORT` | 7777 | Server listen port |
| `MOVE_SPEED` | 5.0 | Player movement speed |
| `TICK_DELTA` | 0.05 | Server tick interval (seconds) |
| `TICK_INTERVAL_MS` | 50 | Server tick interval (milliseconds) |
| `BUFFER_SIZE` | 4096 | Network buffer size |

## License

This project is licensed under the [MIT License](LICENSE).
