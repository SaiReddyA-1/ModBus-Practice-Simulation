#!/bin/bash
# =============================================================================
# Start Multiple Modbus Device Simulators
# =============================================================================
# Each simulator runs on a different port, simulating separate industrial sensors.
#
#   sensor-1: port 1502 (default)
#   sensor-2: port 1503
#   sensor-3: port 1504
# =============================================================================

DEVICE_DIR="devices/ModbusDeviceSimulator"
PIDS=()

cleanup() {
    echo ""
    echo "[Launcher] Shutting down all device simulators..."
    for pid in "${PIDS[@]}"; do
        kill "$pid" 2>/dev/null
    done
    wait
    echo "[Launcher] All devices stopped."
}

trap cleanup EXIT INT TERM

echo "=============================================="
echo "  Starting 3 Modbus Device Simulators"
echo "=============================================="
echo ""

# Sensor 1 (default config, port 1502)
echo "[Launcher] Starting sensor-1 on port 1502..."
cd "$DEVICE_DIR" && dotnet run -- appsettings.json &
PIDS+=($!)
cd - > /dev/null

# Sensor 2 (port 1503)
echo "[Launcher] Starting sensor-2 on port 1503..."
cd "$DEVICE_DIR" && dotnet run -- appsettings.sensor-2.json &
PIDS+=($!)
cd - > /dev/null

# Sensor 3 (port 1504)
echo "[Launcher] Starting sensor-3 on port 1504..."
cd "$DEVICE_DIR" && dotnet run -- appsettings.sensor-3.json &
PIDS+=($!)
cd - > /dev/null

echo ""
echo "[Launcher] All 3 device simulators starting..."
echo "[Launcher] Press Ctrl+C to stop all devices."
echo ""

wait
