#!/bin/bash
# =============================================================================
# Start the Entire Modbus Lab Pipeline
# =============================================================================
# 1. MQTT Broker (Docker)
# 2. 10 Device Simulators (ports 1502-1511)
# 3. Master Gateway
# 4. Dashboard Backend
#
# Frontend: cd dashboard/frontend && npm start
# =============================================================================

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
cd "$SCRIPT_DIR"

PIDS=()

cleanup() {
    echo ""
    echo "[Pipeline] Shutting down..."
    for pid in "${PIDS[@]}"; do
        kill "$pid" 2>/dev/null
    done
    cd "$SCRIPT_DIR/mqtt" && docker compose down 2>/dev/null
    wait 2>/dev/null
    echo "[Pipeline] Done."
}

trap cleanup EXIT INT TERM

echo "=============================================="
echo "  Modbus Lab - Full Pipeline"
echo "=============================================="

# --- Step 1: MQTT ---
echo "[1/4] Starting MQTT Broker..."
cd "$SCRIPT_DIR/mqtt" && docker compose up -d 2>&1
sleep 2

# --- Step 2: Build device simulator once, run 10 instances ---
echo "[2/4] Building & starting 10 device simulators..."
cd "$SCRIPT_DIR/devices/ModbusDeviceSimulator"
dotnet build -c Release -o "$SCRIPT_DIR/.build/device" --nologo 2>&1

DEVICE_BIN="$SCRIPT_DIR/.build/device/ModbusDeviceSimulator"

for i in $(seq 1 10); do
    PORT=$((1501 + i))
    "$DEVICE_BIN" --port $PORT --id 1 --interval 500 &
    PIDS+=($!)
done
sleep 3
echo "[2/4] 10 devices running (ports 1502-1511)"

# --- Step 3: Master Gateway ---
echo "[3/4] Starting Master Gateway..."
cd "$SCRIPT_DIR/master/ModbusMasterGateway"
dotnet run --no-build 2>/dev/null || dotnet run &
PIDS+=($!)
sleep 3
echo "[3/4] Gateway polling 10 devices @ 500ms"

# --- Step 4: Dashboard Backend ---
echo "[4/4] Starting Dashboard Backend..."
cd "$SCRIPT_DIR/dashboard/backend"
npm install --silent 2>/dev/null
node server.js &
PIDS+=($!)

echo ""
echo "=============================================="
echo "  Pipeline Running!"
echo "=============================================="
echo "  MQTT:       localhost:1883"
echo "  Devices:    10 sensors (ports 1502-1511)"
echo "  Gateway:    polling all 10 @ 500ms"
echo "  WebSocket:  localhost:3001"
echo "  API:        localhost:3002/health"
echo ""
echo "  Start frontend separately:"
echo "    cd dashboard/frontend && npm start"
echo "    Open http://localhost:3000"
echo ""
echo "  Ctrl+C to stop everything."
echo ""

wait
