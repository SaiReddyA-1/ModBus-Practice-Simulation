const mqtt = require("mqtt");
const WebSocket = require("ws");
const express = require("express");

// --- Configuration ---
const MQTT_BROKER = process.env.MQTT_BROKER || "mqtt://localhost:1883";
const MQTT_TOPIC = "factory/sensors/+/telemetry";
const WS_PORT = parseInt(process.env.WS_PORT, 10) || 3001;
const HTTP_PORT = parseInt(process.env.HTTP_PORT, 10) || 3002;

// --- State: last known values per device ---
const lastValues = new Map();

// --- MQTT Client ---
const mqttClient = mqtt.connect(MQTT_BROKER, {
  reconnectPeriod: 5000, // Retry every 5 seconds instead of spamming
  connectTimeout: 10000,
});

mqttClient.on("connect", () => {
  console.log(`[MQTT] Connected to broker at ${MQTT_BROKER}`);
  mqttClient.subscribe(MQTT_TOPIC, (err) => {
    if (err) {
      console.error(`[MQTT] Subscribe error: ${err.message}`);
    } else {
      console.log(`[MQTT] Subscribed to ${MQTT_TOPIC}`);
    }
  });
});

mqttClient.on("error", (err) => {
  console.error(`[MQTT] Error: ${err.message}`);
});

mqttClient.on("reconnect", () => {
  console.log("[MQTT] Reconnecting...");
});

mqttClient.on("message", (topic, message) => {
  try {
    const payload = JSON.parse(message.toString());
    // Extract device ID from topic: factory/sensors/<deviceId>/telemetry
    const parts = topic.split("/");
    const deviceId = parts[2] || "unknown";

    const enriched = {
      ...payload,
      deviceId,
      topic,
      receivedAt: new Date().toISOString(),
    };

    // Store last known value
    lastValues.set(deviceId, enriched);

    console.log(`[MQTT] Message from ${deviceId}: ${JSON.stringify(payload)}`);

    // Broadcast to all connected WebSocket clients
    broadcastToClients(enriched);
  } catch (err) {
    console.error(`[MQTT] Failed to parse message: ${err.message}`);
  }
});

// --- WebSocket Server ---
const wss = new WebSocket.Server({ port: WS_PORT });

wss.on("listening", () => {
  console.log(`[WebSocket] Server listening on port ${WS_PORT}`);
});

wss.on("connection", (ws) => {
  console.log(
    `[WebSocket] Client connected (total: ${wss.clients.size})`
  );

  // Send last known values to the new client for initialization
  if (lastValues.size > 0) {
    const initPayload = {
      type: "init",
      devices: Object.fromEntries(lastValues),
    };
    ws.send(JSON.stringify(initPayload));
    console.log(
      `[WebSocket] Sent init data for ${lastValues.size} device(s)`
    );
  }

  ws.on("close", () => {
    console.log(
      `[WebSocket] Client disconnected (total: ${wss.clients.size})`
    );
  });

  ws.on("error", (err) => {
    console.error(`[WebSocket] Client error: ${err.message}`);
  });
});

function broadcastToClients(data) {
  const payload = JSON.stringify({ type: "telemetry", data });
  let sent = 0;
  wss.clients.forEach((client) => {
    if (client.readyState === WebSocket.OPEN) {
      client.send(payload);
      sent++;
    }
  });
  if (sent > 0) {
    console.log(`[WebSocket] Broadcast to ${sent} client(s)`);
  }
}

// --- Express Health Endpoint ---
const app = express();

app.get("/health", (_req, res) => {
  res.json({
    status: "ok",
    mqttConnected: mqttClient.connected,
    wsClients: wss.clients.size,
    devicesTracked: lastValues.size,
    uptime: process.uptime(),
  });
});

app.get("/devices", (_req, res) => {
  res.json(Object.fromEntries(lastValues));
});

app.listen(HTTP_PORT, () => {
  console.log(`[HTTP] Health endpoint listening on port ${HTTP_PORT}`);
});
