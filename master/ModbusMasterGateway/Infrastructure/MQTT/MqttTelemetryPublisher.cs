using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Client;
using ModbusMasterGateway.Application.Interfaces;
using ModbusMasterGateway.Domain;

namespace ModbusMasterGateway.Infrastructure.MQTT;

/// <summary>
/// Publishes telemetry readings to an MQTT broker using the MQTTnet library.
///
/// MQTT Topic Structure:
/// =====================
/// Topics follow a hierarchical convention commonly used in industrial IoT:
///
///   factory/sensors/{deviceId}/telemetry
///
/// This structure enables flexible subscription patterns:
///   - factory/#                         -> ALL factory messages
///   - factory/sensors/#                 -> ALL sensor messages
///   - factory/sensors/sensor-1/#        -> ALL messages from sensor-1
///   - factory/sensors/+/telemetry       -> Telemetry from ALL sensors
///   - factory/sensors/sensor-1/telemetry -> Just sensor-1 telemetry
///
/// The '+' wildcard matches a single level, '#' matches multiple levels.
/// This convention scales well: adding new device types (pumps, valves) or
/// message types (alerts, status) fits naturally into the hierarchy.
///
/// QoS Levels:
/// ===========
///   QoS 0 (At most once)  - Fire and forget. Fast but may lose messages.
///   QoS 1 (At least once) - Broker acknowledges receipt. May deliver duplicates.
///   QoS 2 (Exactly once)  - Four-step handshake. Slowest but guaranteed unique delivery.
///
/// We use QoS 1 as the best trade-off for telemetry: we want reliable delivery
/// (sensor data is valuable) but can tolerate occasional duplicates (downstream
/// systems can deduplicate by timestamp).
/// </summary>
public class MqttTelemetryPublisher : ITelemetryPublisher
{
    private readonly IMqttClient _mqttClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MqttTelemetryPublisher> _logger;

    /// <summary>
    /// JSON serialization options for consistent output formatting.
    /// Using camelCase property names aligns with common MQTT/REST conventions.
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false // Compact JSON to minimize bandwidth usage
    };

    public MqttTelemetryPublisher(IConfiguration configuration, ILogger<MqttTelemetryPublisher> logger)
    {
        _configuration = configuration;
        _logger = logger;

        // MqttFactory is the entry point for creating MQTT clients in MQTTnet 4.x.
        var factory = new MqttFactory();
        _mqttClient = factory.CreateMqttClient();
    }

    /// <summary>
    /// Connects to the MQTT broker using settings from appsettings.json.
    /// The connection is persistent and reused for all publish operations.
    /// </summary>
    public async Task ConnectAsync()
    {
        var mqttHost = _configuration.GetValue<string>("Gateway:Mqtt:Host") ?? "localhost";
        var mqttPort = _configuration.GetValue<int>("Gateway:Mqtt:Port", 1883);

        _logger.LogInformation("[MQTT] Connecting to broker at {Host}:{Port}...", mqttHost, mqttPort);

        // Build the MQTT connection options.
        // ClientId identifies this gateway to the broker; using a descriptive name
        // makes it easy to identify connections in broker admin tools.
        var options = new MqttClientOptionsBuilder()
            .WithTcpServer(mqttHost, mqttPort)
            .WithClientId($"modbus-gateway-{Environment.MachineName}")
            .WithCleanSession(true)
            .Build();

        var result = await _mqttClient.ConnectAsync(options);

        if (result.ResultCode == MqttClientConnectResultCode.Success)
        {
            _logger.LogInformation("[MQTT] Successfully connected to broker at {Host}:{Port}", mqttHost, mqttPort);
        }
        else
        {
            throw new InvalidOperationException(
                $"Failed to connect to MQTT broker: {result.ResultCode}");
        }
    }

    /// <summary>
    /// Serializes a TelemetryReading to JSON and publishes it to the
    /// device-specific MQTT topic with QoS 1 (at least once delivery).
    /// </summary>
    public async Task PublishAsync(TelemetryReading reading)
    {
        // Build the topic path using the hierarchical convention:
        //   factory/sensors/{deviceId}/telemetry
        //
        // Each device gets its own topic, allowing subscribers to filter
        // by device or listen to all devices using wildcards.
        var topic = $"factory/sensors/{reading.DeviceId}/telemetry";

        // Serialize the reading to compact JSON.
        // Example output:
        // {"deviceId":"sensor-1","temperature":23.5,"humidity":45,"pressure":1013,
        //  "voltage":220,"current":5.2,"power":1144,"timestamp":"2025-01-15T10:30:00Z"}
        var payload = JsonSerializer.Serialize(reading, JsonOptions);

        // Build and publish the MQTT message.
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(Encoding.UTF8.GetBytes(payload))
            .WithQualityOfServiceLevel(MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce) // QoS 1
            .WithRetainFlag(false) // Don't retain; we want live telemetry, not last-known-value
            .Build();

        await _mqttClient.PublishAsync(message);

        _logger.LogDebug("[MQTT] Published to '{Topic}': {Payload}", topic, payload);
    }

    /// <summary>
    /// Gracefully disconnects from the MQTT broker.
    /// Sends an MQTT DISCONNECT packet so the broker knows this is intentional
    /// (as opposed to a network failure, which would trigger the Last Will).
    /// </summary>
    public async Task DisconnectAsync()
    {
        if (_mqttClient.IsConnected)
        {
            await _mqttClient.DisconnectAsync();
            _logger.LogInformation("[MQTT] Disconnected from broker");
        }
    }
}
