using ModbusMasterGateway.Domain;

namespace ModbusMasterGateway.Application.Interfaces;

/// <summary>
/// Abstraction over the telemetry publishing mechanism (MQTT in this case).
///
/// By depending on this interface rather than MQTTnet directly, the polling
/// service remains decoupled from the message broker implementation. You could
/// swap MQTT for Azure IoT Hub, AWS IoT Core, or even a simple HTTP endpoint
/// without touching the polling logic.
/// </summary>
public interface ITelemetryPublisher
{
    /// <summary>
    /// Establishes a connection to the message broker.
    /// Should be called once at startup before any PublishAsync calls.
    /// </summary>
    Task ConnectAsync();

    /// <summary>
    /// Serializes and publishes a telemetry reading to the broker.
    /// The implementation determines the topic structure and QoS level.
    /// </summary>
    /// <param name="reading">The telemetry snapshot to publish.</param>
    Task PublishAsync(TelemetryReading reading);

    /// <summary>
    /// Gracefully disconnects from the message broker.
    /// Called during application shutdown.
    /// </summary>
    Task DisconnectAsync();
}
