# Modbus Lab — Industrial IoT Telemetry Simulation

A complete local simulation of a **Modbus-based industrial telemetry pipeline** with 10 sensor devices, a .NET gateway, MQTT messaging, and a real-time React dashboard.

Built for learning, demos, and understanding how industrial data flows from sensors to dashboards.

---

## Architecture

```
┌─────────────────────────────────────────────────────────────────────┐
│                                                                     │
│  ┌──────────┐ ┌──────────┐       ┌──────────┐                      │
│  │ Sensor 1 │ │ Sensor 2 │  ...  │ Sensor 10│   10 Simulated       │
│  │ Port 1502│ │ Port 1503│       │ Port 1511│   Modbus TCP Devices  │
│  └────┬─────┘ └────┬─────┘       └────┬─────┘                      │
│       │             │                  │                            │
│       └─────────────┼──────────────────┘                            │
│                     │                                               │
│              Modbus TCP (Fn 0x03)                                   │
│              Batch Register Read                                    │
│                     │                                               │
│       ┌─────────────▼──────────────────┐                            │
│       │     MASTER GATEWAY (.NET)      │  Polls every 500ms         │
│       │  10 parallel TCP connections   │  Transforms registers      │
│       │  Raw registers → JSON          │  Publishes to MQTT         │
│       └─────────────┬──────────────────┘                            │
│                     │                                               │
│              MQTT Publish (QoS 1)                                   │
│                     │                                               │
│       ┌─────────────▼──────────────────┐                            │
│       │   MQTT BROKER (Mosquitto)      │  Port 1883                 │
│       │   factory/sensors/+/telemetry  │                            │
│       └─────────────┬──────────────────┘                            │
│                     │                                               │
│              MQTT Subscribe                                         │
│                     │                                               │
│       ┌─────────────▼──────────────────┐                            │
│       │   DASHBOARD BACKEND (Node.js)  │  Port 3001 (WebSocket)     │
│       │   MQTT → WebSocket bridge      │  Port 3002 (HTTP API)      │
│       └─────────────┬──────────────────┘                            │
│                     │                                               │
│              WebSocket (real-time)                                   │
│                     │                                               │
│       ┌─────────────▼──────────────────┐                            │
│       │   DASHBOARD (React + Recharts) │  Port 3000                 │
│       │   Live charts · Device sidebar │                            │
│       │   6 metrics per device         │                            │
│       └────────────────────────────────┘                            │
│                                                                     │
└─────────────────────────────────────────────────────────────────────┘
```

---

## Quick Start (Docker Compose)

**Run the entire stack with a single command:**

```bash
docker compose up --build
```

Then open **http://localhost:3000** in your browser.

That's it. All 10 sensors, the gateway, MQTT broker, and dashboard will start automatically.

### Stop everything

```bash
docker compose down
```

---

## Quick Start (Local Development)

### Prerequisites

| Tool | Version | Purpose |
|------|---------|---------|
| [.NET SDK](https://dotnet.microsoft.com/download) | 10.0+ | Device simulator & gateway |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | Any | MQTT broker |
| [Node.js](https://nodejs.org/) | 18+ | Dashboard backend & frontend |

### Step-by-step (5 terminals)

**Terminal 1 — MQTT Broker**
```bash
cd mqtt
docker compose up
```

**Terminal 2 — Build & start 10 device simulators**
```bash
cd devices/ModbusDeviceSimulator
dotnet build -c Release -o ../../.build/device

for i in $(seq 1 10); do
  ../../.build/device/ModbusDeviceSimulator --port $((1501 + i)) &
done
```

**Terminal 3 — Master Gateway**
```bash
cd master/ModbusMasterGateway
dotnet run
```

**Terminal 4 — Dashboard Backend**
```bash
cd dashboard/backend
npm install
node server.js
```

**Terminal 5 — Dashboard Frontend**
```bash
cd dashboard/frontend
npm install
npm start
```

Open **http://localhost:3000**

### Or use the all-in-one script

```bash
chmod +x start-all.sh
./start-all.sh
# Then separately: cd dashboard/frontend && npm install && npm start
```

---

## What Each Component Does

### 1. Device Simulator (Modbus Slave)

**Path:** `devices/ModbusDeviceSimulator/`
**Tech:** .NET 10 + NModbus

Simulates an industrial sensor device that:
- Runs a **Modbus TCP server** on a configurable port
- Stores 6 sensor readings in **holding registers** (Modbus standard)
- Updates values every 500ms using a smooth **random walk** algorithm (realistic gradual changes)

```bash
# Run with custom port
./ModbusDeviceSimulator --port 1503 --id 1 --interval 500
```

| Flag | Default | Description |
|------|---------|-------------|
| `--port` | 1502 | Modbus TCP port |
| `--id` | 1 | Modbus slave ID (1-247) |
| `--interval` | 500 | Register update interval (ms) |

### 2. Master Gateway (Modbus Master → MQTT)

**Path:** `master/ModbusMasterGateway/`
**Tech:** .NET 10 + NModbus + MQTTnet
**Architecture:** Clean Architecture (Domain / Application / Infrastructure)

The gateway:
- Opens **persistent TCP connections** to all 10 devices (in parallel)
- **Batch reads** 6 registers per device every 500ms (single Modbus request per device)
- Transforms raw `ushort[]` registers into structured `TelemetryReading` JSON
- Publishes to MQTT topic `factory/sensors/{deviceId}/telemetry`
- Auto-reconnects on connection loss

### 3. MQTT Broker

**Path:** `mqtt/`
**Tech:** Eclipse Mosquitto 2 (Docker)

Standard MQTT message broker. Anonymous connections enabled for lab use.

### 4. Dashboard

**Path:** `dashboard/`
**Tech:** Node.js backend + React frontend + Recharts

- **Backend** subscribes to MQTT and bridges messages to WebSocket
- **Frontend** shows a device sidebar (all 10 sensors), 6 metric cards, and 6 live charts
- Click any device in the sidebar to view its telemetry

---

## Modbus Register Map

Each device exposes 6 holding registers:

| Modbus Address | Wire Address | Sensor | Unit | Range | Scaling |
|---------------|-------------|--------|------|-------|---------|
| 40001 | 0 | Temperature | °C | 20–35 | ×10 (25.3°C → 253) |
| 40002 | 1 | Humidity | % | 40–80 | None |
| 40003 | 2 | Pressure | hPa | 1000–1050 | None |
| 40004 | 3 | Voltage | V | 210–240 | None |
| 40005 | 4 | Current | A | 1–15 | ×10 (8.5A → 85) |
| 40006 | 5 | Power | W | Computed | V × A |

**Why ×10 scaling?** Modbus registers are 16-bit unsigned integers. To preserve one decimal place (e.g., 25.3°C), the device stores 253. The gateway divides by 10.0 to recover the real value. This is standard in industrial protocols.

---

## MQTT Topics

```
factory/sensors/{deviceId}/telemetry
```

Example payload:
```json
{
  "deviceId": "sensor-3",
  "temperature": 24.7,
  "humidity": 55,
  "pressure": 1013,
  "voltage": 229,
  "current": 4.8,
  "power": 1103,
  "timestamp": "2026-03-16T07:30:00Z"
}
```

Subscribe patterns:
| Pattern | Matches |
|---------|---------|
| `factory/sensors/+/telemetry` | All sensors' telemetry |
| `factory/sensors/sensor-1/telemetry` | Only sensor-1 |
| `factory/#` | Everything |

---

## Timing & Intervals

| Parameter | Value | Configuration |
|-----------|-------|---------------|
| Device register update | **500ms** | `--interval` CLI arg |
| Gateway polling | **500ms** | `appsettings.json` → `PollingIntervalMs` |
| MQTT publish rate | **500ms per device** (= 20 msg/sec for 10 devices) | Tied to polling |
| Dashboard update | **Real-time** via WebSocket | Immediate on MQTT message |
| Modbus register sync | **100ms** | Device internal sync loop |
| End-to-end latency | **< 50ms** | Register → Dashboard |

---

## Configuration

### Gateway — `master/ModbusMasterGateway/appsettings.json`

```json
{
  "Gateway": {
    "PollingIntervalMs": 500,
    "Mqtt": { "Host": "localhost", "Port": 1883 },
    "Devices": [
      { "DeviceId": "sensor-1", "Host": "localhost", "Port": 1502, "SlaveId": 1 },
      { "DeviceId": "sensor-2", "Host": "localhost", "Port": 1503, "SlaveId": 1 }
    ]
  }
}
```

### Adding more devices

1. Start a new device simulator on a new port:
   ```bash
   ./ModbusDeviceSimulator --port 1512
   ```
2. Add the device to the gateway config:
   ```json
   { "DeviceId": "sensor-11", "Host": "localhost", "Port": 1512, "SlaveId": 1 }
   ```
3. Restart the gateway

### Changing polling interval

Edit `PollingIntervalMs` in `appsettings.json`. Lower = faster updates, more network traffic.

---

## Port Map

| Port | Service |
|------|---------|
| 1502–1511 | Modbus TCP devices (sensor-1 through sensor-10) |
| 1883 | MQTT Broker (Mosquitto) |
| 3000 | Dashboard Frontend (React) |
| 3001 | Dashboard Backend (WebSocket) |
| 3002 | Dashboard Backend (HTTP health API) |

---

## Project Structure

```
modbus-lab/
├── devices/
│   ├── Dockerfile
│   └── ModbusDeviceSimulator/
│       ├── DeviceCore/
│       │   ├── RegisterMap.cs          # Register address definitions
│       │   ├── DeviceState.cs          # Thread-safe register storage
│       │   └── SensorValueGenerator.cs # Smooth random walk simulation
│       ├── DeviceHost/
│       │   └── ModbusTcpDeviceHost.cs  # NModbus TCP server
│       ├── Program.cs                  # Entry point (CLI args)
│       └── ModbusDeviceSimulator.csproj
│
├── master/
│   ├── Dockerfile
│   └── ModbusMasterGateway/
│       ├── Domain/
│       │   ├── TelemetryReading.cs     # Telemetry data model
│       │   └── DeviceConfig.cs         # Device connection config
│       ├── Application/
│       │   ├── Interfaces/             # IModbusClient, ITelemetryPublisher
│       │   └── Services/
│       │       ├── PollingService.cs    # Core polling loop
│       │       └── RegisterTransformer.cs
│       ├── Infrastructure/
│       │   ├── Modbus/NModbusClient.cs # NModbus TCP client wrapper
│       │   └── MQTT/MqttTelemetryPublisher.cs
│       ├── Program.cs                  # DI composition root
│       ├── appsettings.json            # Local dev config
│       └── appsettings.Docker.json     # Docker config (container hostnames)
│
├── mqtt/
│   ├── docker-compose.yml              # Standalone MQTT broker
│   └── mosquitto.conf
│
├── dashboard/
│   ├── backend/
│   │   ├── Dockerfile
│   │   ├── server.js                   # MQTT→WebSocket bridge
│   │   └── package.json
│   └── frontend/
│       ├── Dockerfile
│       ├── nginx.conf
│       ├── src/
│       │   ├── App.js                  # Multi-device dashboard
│       │   ├── App.css                 # Light theme styling
│       │   └── components/
│       │       ├── TelemetryChart.js   # Recharts line chart
│       │       ├── CurrentValue.js     # Metric card
│       │       └── StatusIndicator.js  # Connection status
│       └── package.json
│
├── docs/
│   └── modbus-primer.md               # Modbus protocol guide
│
├── docker-compose.yml                  # Full stack (single command)
├── start-all.sh                        # Local dev launcher
└── README.md
```

---

## Key Design Decisions

| Decision | Rationale |
|----------|-----------|
| **Persistent Modbus connections** | Avoids TCP handshake per poll. Critical for industrial low-latency systems. |
| **Batch register reads** | 1 request reads 6 registers vs 6 separate requests. 6× fewer round-trips. |
| **Parallel device polling** | Each device gets its own TCP connection via `Task.WhenAll`. Slow devices don't block fast ones. |
| **MQTT QoS 1** | "At least once" — reliable for telemetry without QoS 2 overhead. |
| **WebSocket to browser** | Push-based, sub-100ms latency. No HTTP polling. |
| **Clean Architecture (.NET)** | Domain/Application/Infrastructure separation. Easy to swap NModbus or MQTTnet. |
| **×10 register scaling** | Industry standard for decimal precision in 16-bit Modbus registers. |

---

## Learning Resources

- `docs/modbus-primer.md` — Comprehensive guide to the Modbus protocol
- Source code is heavily commented with educational explanations
- Each `.cs` file explains the "why" behind design choices

---

## Tech Stack

| Component | Technology |
|-----------|-----------|
| Device Simulator | .NET 10, NModbus |
| Master Gateway | .NET 10, NModbus, MQTTnet 4.x |
| MQTT Broker | Eclipse Mosquitto 2 |
| Dashboard Backend | Node.js, mqtt.js, ws |
| Dashboard Frontend | React 18, Recharts |
| Containerization | Docker, Docker Compose |

---

## Tests

The simulator and the gateway are separate programs that agree on the register layout only by convention, so the tests pin that contract.

```
dotnet test tests/ModbusLab.Tests/ModbusLab.Tests.csproj
```

- Register contract: whatever the simulator writes, the gateway decodes back to the same temperature, current and power (x10 scaling round trip).
- Sensor generator: seeded and deterministic in tests; values stay inside their bounds over 20k ticks, step changes stay small, power matches voltage times current within truncation error.
- Device state: snapshots are copies, wrong-sized writes are rejected, and a concurrent writer/reader check shows a block write is never seen half applied.

CI (`.github/workflows/ci.yml`) builds and runs these tests and syntax-checks the dashboard backend on every push.
