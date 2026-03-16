using ModbusMasterGateway.Domain;

namespace ModbusMasterGateway.Application.Interfaces;

/// <summary>
/// Converts raw Modbus register values into a typed TelemetryReading.
///
/// This is the "data transformation pipeline" step that sits between
/// the raw protocol layer and the application domain:
///
///   Modbus registers (ushort[]) --> IRegisterTransformer --> TelemetryReading
///
/// Why a separate interface?
///   - Register layouts vary between devices. A temperature sensor might put
///     temp at register 0, while a power meter puts voltage at register 0.
///   - Scaling factors differ: some devices store temp * 10, others * 100.
///   - By isolating this logic, you can support multiple device types by
///     swapping transformer implementations without changing the polling loop.
/// </summary>
public interface IRegisterTransformer
{
    /// <summary>
    /// Transforms an array of raw 16-bit holding register values into a
    /// structured TelemetryReading.
    /// </summary>
    /// <param name="deviceId">Logical device identifier to stamp on the reading.</param>
    /// <param name="registers">Raw register values from a batch read (expected: 6 registers).</param>
    /// <returns>A fully populated TelemetryReading with scaled values and timestamp.</returns>
    TelemetryReading Transform(string deviceId, ushort[] registers);
}
