import React, { useState, useEffect, useRef, useCallback } from "react";
import TelemetryChart from "./components/TelemetryChart";
import StatusIndicator from "./components/StatusIndicator";
import CurrentValue from "./components/CurrentValue";
import "./App.css";

const WS_URL = process.env.REACT_APP_WS_URL || "ws://localhost:3001";
const MAX_HISTORY = 60;

const EMPTY_DEVICE_DATA = {
  temperature: [],
  humidity: [],
  pressure: [],
  voltage: [],
  current: [],
  power: [],
};

function App() {
  const [connected, setConnected] = useState(false);
  // devices: { "sensor-1": { temperature: [...], humidity: [...], ... }, ... }
  const [devices, setDevices] = useState({});
  const [selectedDevice, setSelectedDevice] = useState(null);
  const wsRef = useRef(null);
  const reconnectTimer = useRef(null);

  const addReading = useCallback((data) => {
    const deviceId = data.deviceId;
    if (!deviceId) return;

    const timestamp = new Date(
      data.receivedAt || data.timestamp || Date.now()
    ).toLocaleTimeString();

    setDevices((prev) => {
      const deviceData = prev[deviceId] || { ...EMPTY_DEVICE_DATA };
      const next = { ...prev };

      const updated = {
        temperature: [...deviceData.temperature],
        humidity: [...deviceData.humidity],
        pressure: [...deviceData.pressure],
        voltage: [...deviceData.voltage],
        current: [...deviceData.current],
        power: [...deviceData.power],
      };

      if (data.temperature !== undefined) {
        updated.temperature = [
          ...deviceData.temperature.slice(-(MAX_HISTORY - 1)),
          { time: timestamp, value: data.temperature },
        ];
      }
      if (data.humidity !== undefined) {
        updated.humidity = [
          ...deviceData.humidity.slice(-(MAX_HISTORY - 1)),
          { time: timestamp, value: data.humidity },
        ];
      }
      if (data.pressure !== undefined) {
        updated.pressure = [
          ...deviceData.pressure.slice(-(MAX_HISTORY - 1)),
          { time: timestamp, value: data.pressure },
        ];
      }
      if (data.voltage !== undefined) {
        updated.voltage = [
          ...deviceData.voltage.slice(-(MAX_HISTORY - 1)),
          { time: timestamp, value: data.voltage },
        ];
      }
      if (data.current !== undefined) {
        updated.current = [
          ...deviceData.current.slice(-(MAX_HISTORY - 1)),
          { time: timestamp, value: data.current },
        ];
      }
      if (data.power !== undefined) {
        updated.power = [
          ...deviceData.power.slice(-(MAX_HISTORY - 1)),
          { time: timestamp, value: data.power },
        ];
      }

      next[deviceId] = updated;
      return next;
    });

    // Auto-select the first device that comes in
    setSelectedDevice((prev) => prev || deviceId);
  }, []);

  const connectWebSocket = useCallback(() => {
    if (wsRef.current && wsRef.current.readyState === WebSocket.OPEN) return;

    const ws = new WebSocket(WS_URL);
    wsRef.current = ws;

    ws.onopen = () => {
      setConnected(true);
      if (reconnectTimer.current) {
        clearTimeout(reconnectTimer.current);
        reconnectTimer.current = null;
      }
    };

    ws.onmessage = (event) => {
      try {
        const msg = JSON.parse(event.data);
        if (msg.type === "telemetry" && msg.data) {
          addReading(msg.data);
        } else if (msg.type === "init" && msg.devices) {
          Object.values(msg.devices).forEach((deviceData) => {
            addReading(deviceData);
          });
        }
      } catch (err) {
        console.error("[WS] Parse error:", err);
      }
    };

    ws.onclose = () => {
      setConnected(false);
      reconnectTimer.current = setTimeout(connectWebSocket, 3000);
    };

    ws.onerror = () => {
      ws.close();
    };
  }, [addReading]);

  useEffect(() => {
    connectWebSocket();
    return () => {
      if (reconnectTimer.current) clearTimeout(reconnectTimer.current);
      if (wsRef.current) wsRef.current.close();
    };
  }, [connectWebSocket]);

  const deviceIds = Object.keys(devices).sort((a, b) => {
    const numA = parseInt(a.replace(/\D/g, "")) || 0;
    const numB = parseInt(b.replace(/\D/g, "")) || 0;
    return numA - numB;
  });

  const telemetry = selectedDevice
    ? devices[selectedDevice] || EMPTY_DEVICE_DATA
    : EMPTY_DEVICE_DATA;

  const getLatest = (arr) =>
    arr.length > 0 ? arr[arr.length - 1].value : null;

  const latest = {
    temperature: getLatest(telemetry.temperature),
    humidity: getLatest(telemetry.humidity),
    pressure: getLatest(telemetry.pressure),
    voltage: getLatest(telemetry.voltage),
    current: getLatest(telemetry.current),
    power: getLatest(telemetry.power),
  };

  return (
    <div className="app-layout">
      {/* Sidebar: Device List */}
      <aside className="device-sidebar">
        <div className="sidebar-header">
          <h2 className="sidebar-title">Devices</h2>
          <span className="device-count">{deviceIds.length}</span>
        </div>
        <div className="device-list">
          {deviceIds.length === 0 && (
            <div className="no-devices">Waiting for devices...</div>
          )}
          {deviceIds.map((id) => {
            const devData = devices[id];
            const temp = getLatest(devData.temperature);
            const power = getLatest(devData.power);
            return (
              <button
                key={id}
                className={`device-item ${selectedDevice === id ? "active" : ""}`}
                onClick={() => setSelectedDevice(id)}
              >
                <div className="device-item-header">
                  <span className="device-dot" />
                  <span className="device-name">{id}</span>
                </div>
                <div className="device-item-stats">
                  {temp !== null && (
                    <span className="device-stat temp">
                      {temp.toFixed(1)}°C
                    </span>
                  )}
                  {power !== null && (
                    <span className="device-stat power">{power.toFixed(0)}W</span>
                  )}
                </div>
              </button>
            );
          })}
        </div>
      </aside>

      {/* Main Content */}
      <main className="dashboard">
        <header className="dashboard-header">
          <div className="header-left">
            <h1 className="dashboard-title">
              Modbus Lab - Industrial Telemetry
            </h1>
            <p className="dashboard-subtitle">
              {selectedDevice
                ? `Viewing: ${selectedDevice}`
                : "Select a device from the sidebar"}
            </p>
          </div>
          <StatusIndicator connected={connected} />
        </header>

        {selectedDevice ? (
          <>
            <section className="current-values-row">
              <CurrentValue
                label="Temperature"
                value={latest.temperature}
                unit="°C"
                color="#ff6b6b"
              />
              <CurrentValue
                label="Humidity"
                value={latest.humidity}
                unit="%"
                color="#4ecdc4"
              />
              <CurrentValue
                label="Pressure"
                value={latest.pressure}
                unit="hPa"
                color="#a29bfe"
              />
              <CurrentValue
                label="Voltage"
                value={latest.voltage}
                unit="V"
                color="#d97706"
              />
              <CurrentValue
                label="Current"
                value={latest.current}
                unit="A"
                color="#fd79a8"
              />
              <CurrentValue
                label="Power"
                value={latest.power}
                unit="W"
                color="#6c5ce7"
              />
            </section>

            <section className="charts-grid">
              <TelemetryChart
                title="Temperature"
                data={telemetry.temperature}
                dataKey="value"
                color="#ff6b6b"
                unit="°C"
                min={15}
                max={40}
              />
              <TelemetryChart
                title="Humidity"
                data={telemetry.humidity}
                dataKey="value"
                color="#4ecdc4"
                unit="%"
                min={30}
                max={90}
              />
              <TelemetryChart
                title="Pressure"
                data={telemetry.pressure}
                dataKey="value"
                color="#a29bfe"
                unit="hPa"
                min={990}
                max={1060}
              />
              <TelemetryChart
                title="Voltage"
                data={telemetry.voltage}
                dataKey="value"
                color="#d97706"
                unit="V"
                min={200}
                max={250}
              />
              <TelemetryChart
                title="Current"
                data={telemetry.current}
                dataKey="value"
                color="#fd79a8"
                unit="A"
                min={0}
                max={20}
              />
              <TelemetryChart
                title="Power"
                data={telemetry.power}
                dataKey="value"
                color="#6c5ce7"
                unit="W"
                min={0}
                max={4000}
              />
            </section>
          </>
        ) : (
          <div className="no-selection">
            <div className="no-selection-icon">&#9881;</div>
            <p>Select a device from the sidebar to view telemetry</p>
          </div>
        )}
      </main>
    </div>
  );
}

export default App;
