# 2D 멀티플레이어 게임

> **언어**: [English](README.md) | 한국어

**서버 권위적(Server-Authoritative)** 모델 기반의 2D 멀티플레이어 게임입니다. **Unity 6** 클라이언트와 **.NET 10** TCP 서버로 구성되어 있으며, 최대 2명의 플레이어가 20Hz 틱 레이트로 실시간 동기화됩니다.

## 기술 스택

| 레이어 | 기술 |
|--------|------|
| 클라이언트 | Unity 6 (6000.3.6f1), Input System, URP 2D |
| 서버 | .NET 10, C# Top-level statements |
| 공유 라이브러리 | netstandard2.1, Google.Protobuf 3.25.1 |
| 프로토콜 | Protocol Buffers (proto3) |
| 전송 계층 | Raw TCP (커스텀 프레이밍) |

## 아키텍처

### 네트워킹 모델

```
클라이언트                        서버
  │                               │
  │──── C2S_MoveInput ──────────▶│  클라이언트는 입력만 전송
  │                               │  서버가 이동을 시뮬레이션
  │◀──── S2C_GameState ──────────│  서버가 @20Hz로 상태 브로드캐스트
  │                               │
```

- **서버 권위적 이동** — 서버가 모든 게임 상태를 소유합니다. 클라이언트는 타겟 좌표만 전송하고, 서버가 고정 틱 레이트로 이동을 시뮬레이션합니다.
- **클라이언트 사이드 예측(Client-side Prediction)** — 로컬 플레이어는 서버 응답을 기다리지 않고 즉시 이동하며, 이후 서버 상태와 보정합니다.
- **서버 보정(Server Reconciliation)** — 서버 위치와 예측 위치의 차이가 발생하면 부드럽게 보간하여 보정합니다. 임계값을 초과하면 텔레포트합니다.
- **엔티티 보간(Entity Interpolation)** — 리모트 플레이어는 Source Engine 스타일의 스냅샷 보간으로 렌더링됩니다. 100ms 버퍼 딜레이를 사용합니다 (cl_interp_ratio=2, 20Hz 기준).

### 패킷 프레이밍

```
[4바이트: 페이로드 길이][2바이트: 패킷 타입][N바이트: protobuf 데이터]
```

- `PacketRouter<T>` — 제네릭 핸들러 기반 패킷 디스패치
- `PacketSerializer` — ArrayPool 기반 버퍼 풀링으로 GC 최소화

### 서버 스레딩 구조

```
메인 스레드 ──▶ AcceptLoop (클라이언트 연결 수락)
             ──▶ GameLoop  (50ms 간격 틱)
                    └── ConcurrentQueue → 단일 스레드 이벤트 처리
클라이언트별 ──▶ ReceiveLoop (패킷 수신)
```

## 프로젝트 구조

```
Game/
├── Client/                 # Unity 6 프로젝트
│   └── Assets/Script/
│       ├── GameManager.cs          # 플레이어 생명주기 & 스폰 관리
│       ├── SceneSetup.cs           # 씬 부트스트래퍼 (카메라, 매니저)
│       ├── Constants.cs            # 클라이언트 상수
│       ├── Network/
│       │   ├── NetworkManager.cs   # TCP 연결 & 패킷 디스패치
│       │   └── ClientPacketHandlers.cs
│       ├── Player/
│       │   ├── LocalPlayer.cs      # 예측 + 서버 보정
│       │   └── RemotePlayer.cs     # 스냅샷 보간
│       └── Shared/                 # Shared/에서 자동 동기화
│
├── Server/                 # .NET 10 콘솔 앱
│   ├── Program.cs                  # 진입점
│   ├── NetworkServer.cs            # TCP 리스너 & 스레드 관리
│   ├── GameRoom.cs                 # 게임 루프, 틱 시뮬레이션, 상태 브로드캐스트
│   ├── ClientSession.cs            # 클라이언트별 TCP 세션
│   ├── Constants.cs                # 서버 상수
│   └── Handlers/
│       └── ServerPacketHandlers.cs
│
├── Shared/                 # 공유 라이브러리 (netstandard2.1)
│   ├── Constants/
│   │   └── SharedConstants.cs      # PORT=7777, TICK=50ms, SPEED=5
│   ├── Packet/
│   │   ├── PacketRouter.cs         # 제네릭 패킷 라우팅
│   │   └── PacketSerializer.cs     # 프레이밍 & 직렬화
│   └── Generated/
│       ├── Game.cs                 # protoc 출력
│       └── PacketType.cs           # 자동 생성된 enum
│
├── Proto/
│   └── game.proto          # Protocol Buffers 스키마
│
├── generate.sh             # 코드 생성 & 동기화 스크립트
└── Game.sln                # 솔루션 파일
```

## 시작하기

### 사전 요구사항

- [Unity 6](https://unity.com/) (6000.3.6f1 이상)
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [protoc](https://github.com/protocolbuffers/protobuf/releases) (Protocol Buffers 컴파일러)

### 1. 코드 생성

```bash
./generate.sh
```

이 스크립트는 다음을 수행합니다:
- `Proto/game.proto` → `Shared/Generated/Game.cs` 컴파일
- proto 메시지 이름에서 `PacketType.cs` enum 자동 생성
- `Shared/` 소스를 `Client/Assets/Script/Shared/`로 동기화

### 2. 서버 실행

```bash
cd Server
dotnet run
```

서버가 **포트 7777**에서 시작되며 최대 2명의 플레이어를 대기합니다.

### 3. 클라이언트 실행

1. Unity Hub에서 `Client/` 폴더를 엽니다
2. `Scenes/`에서 메인 씬을 로드합니다
3. Play 모드로 진입합니다
4. 아무 곳이나 클릭하여 캐릭터를 이동합니다

### 4. 멀티플레이어 테스트

클라이언트를 빌드(`File > Build Settings`)한 뒤, 에디터와 스탠드얼론 빌드를 동시에 실행하여 `127.0.0.1:7777`로 접속합니다.

## 조작법

| 입력 | 동작 |
|------|------|
| 마우스 좌클릭 | 타겟 위치로 이동 |

## 설정

주요 상수는 `Shared/Constants/SharedConstants.cs`에 정의되어 있습니다:

| 상수 | 값 | 설명 |
|------|-----|------|
| `PORT` | 7777 | 서버 수신 포트 |
| `MOVE_SPEED` | 5.0 | 플레이어 이동 속도 |
| `TICK_DELTA` | 0.05 | 서버 틱 간격 (초) |
| `TICK_INTERVAL_MS` | 50 | 서버 틱 간격 (밀리초) |
| `BUFFER_SIZE` | 4096 | 네트워크 버퍼 크기 |

## 라이선스

이 프로젝트는 [MIT 라이선스](LICENSE)에 따라 라이선스가 부여됩니다.
