using ModbusMasterGateway.Application.Interfaces;
using ModbusMasterGateway.Domain;

namespace ModbusMasterGateway.Application.Services;

/// <summary>
/// Converts raw Modbus holding registers into a TelemetryReading.
///
/// Data Transformation Pipeline:
/// ==============================
/// The device simulator stores sensor values in consecutive holding registers.
/// Some values are scaled (multiplied by 10) to preserve one decimal place of
/// precision in a 16-bit integer register. This transformer reverses that scaling.
///
/// Register Map (must match the device simulator's layout):
///   Register 0 -> Temperature (stored as value * 10, so we divide by 10.0)
///   Register 1 -> Humidity    (stored as-is, whole number percentage)
///   Register 2 -> Pressure    (stored as-is in hPa)
///   Register 3 -> Voltage     (stored as-is in volts)
///   Register 4 -> Current     (stored as value * 10, so we divide by 10.0)
///   Register 5 -> Power       (stored as-is in watts)
///
/// Why multiply-then-divide?
///   Modbus registers are 16-bit unsigned integers (0-65535). To represent
///   a temperature of 23.5C, the device stores 235 (23.5 * 10). The gateway
///   divides by 10.0 to recover the original floating-point value. This is a
///   common pattern in industrial protocols that predate IEEE 754 floating point.
/// </summary>
public class RegisterTransformer : IRegisterTransformer
{
    // Register index constants for clarity and maintainability.
    // If the device register layout changes, update these indices.
    private const int TemperatureIndex = 0;
    private const int HumidityIndex = 1;
    private const int PressureIndex = 2;
    private const int VoltageIndex = 3;
    private const int CurrentIndex = 4;
    private const int PowerIndex = 5;

    /// <summary>
    /// Expected number of registers in a batch read.
    /// A mismatch indicates a misconfigured read or a different device type.
    /// </summary>
    private const int ExpectedRegisterCount = 6;

    public TelemetryReading Transform(string deviceId, ushort[] registers)
    {
        // Guard: ensure we received the expected number of registers.
        // In production, you might want to handle partial reads gracefully.
        if (registers.Length < ExpectedRegisterCount)
        {
            throw new ArgumentException(
                $"Expected at least {ExpectedRegisterCount} registers, but received {registers.Length}.",
                nameof(registers));
        }

        return new TelemetryReading
        {
            DeviceId = deviceId,

            // Temperature: divide by 10.0 to reverse the device's scaling.
            // Example: register value 235 -> 23.5 degrees Celsius.
            Temperature = registers[TemperatureIndex] / 10.0,

            // Humidity: stored as a whole number percentage, no scaling needed.
            Humidity = registers[HumidityIndex],

            // Pressure: stored directly in hPa, no scaling needed.
            Pressure = registers[PressureIndex],

            // Voltage: stored directly in volts, no scaling needed.
            Voltage = registers[VoltageIndex],

            // Current: divide by 10.0 to reverse the device's scaling.
            // Example: register value 52 -> 5.2 amps.
            Current = registers[CurrentIndex] / 10.0,

            // Power: stored directly in watts, no scaling needed.
            Power = registers[PowerIndex],

            // Stamp with the current UTC time so downstream consumers know
            // exactly when the gateway captured this reading.
            Timestamp = DateTime.UtcNow
        };
    }
}
