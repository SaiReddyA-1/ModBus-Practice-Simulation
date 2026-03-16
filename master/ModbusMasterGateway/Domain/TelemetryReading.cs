namespace ModbusMasterGateway.Domain;

/// <summary>
/// Represents a single telemetry snapshot from a Modbus device.
///
/// This is the core domain model that flows through the entire pipeline:
///   Raw Modbus registers -> TelemetryReading -> JSON over MQTT
///
/// Each field maps to a specific holding register on the device simulator.
/// The register-to-property mapping is handled by IRegisterTransformer,
/// keeping this model free of any protocol-specific concerns.
/// </summary>
public class TelemetryReading
{
    /// <summary>
    /// Logical identifier for the source device (e.g., "sensor-1").
    /// Used to route MQTT messages to device-specific topics.
    /// </summary>
    public string DeviceId { get; set; } = string.Empty;

    /// <summary>Temperature in degrees Celsius. Stored as value * 10 in the device register.</summary>
    public double Temperature { get; set; }

    /// <summary>Relative humidity as a percentage (0-100).</summary>
    public double Humidity { get; set; }

    /// <summary>Atmospheric pressure in hPa (hectopascals).</summary>
    public double Pressure { get; set; }

    /// <summary>Voltage in volts.</summary>
    public double Voltage { get; set; }

    /// <summary>Current in amps. Stored as value * 10 in the device register.</summary>
    public double Current { get; set; }

    /// <summary>Power in watts.</summary>
    public double Power { get; set; }

    /// <summary>UTC timestamp of when this reading was captured by the gateway.</summary>
    public DateTime Timestamp { get; set; }
}
