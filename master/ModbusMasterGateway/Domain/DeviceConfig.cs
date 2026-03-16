namespace ModbusMasterGateway.Domain;

/// <summary>
/// Configuration model for a single Modbus device connection.
///
/// In industrial environments, a gateway often talks to multiple devices
/// on the same network. Each device has its own TCP endpoint and Modbus
/// slave ID. This config is loaded from the "Gateway:Devices" array in
/// appsettings.json.
///
/// Example entry:
///   { "DeviceId": "sensor-1", "Host": "localhost", "Port": 1502, "SlaveId": 1 }
/// </summary>
public class DeviceConfig
{
    /// <summary>
    /// Logical name for this device, used in MQTT topics and log messages.
    /// Convention: lowercase with hyphens (e.g., "sensor-1", "pump-3").
    /// </summary>
    public string DeviceId { get; set; } = string.Empty;

    /// <summary>
    /// Hostname or IP address of the Modbus TCP server (device simulator).
    /// </summary>
    public string Host { get; set; } = "localhost";

    /// <summary>
    /// TCP port the Modbus server is listening on.
    /// Standard Modbus TCP port is 502; simulators often use 1502+ to avoid
    /// requiring elevated privileges.
    /// </summary>
    public int Port { get; set; } = 1502;

    /// <summary>
    /// Modbus slave (unit) ID. In Modbus TCP this identifies the logical device
    /// behind the TCP endpoint. Typically 1 for single-device simulators.
    /// Range: 1-247 per the Modbus specification.
    /// </summary>
    public byte SlaveId { get; set; } = 1;
}
