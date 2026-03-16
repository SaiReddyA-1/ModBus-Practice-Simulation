namespace ModbusMasterGateway.Application.Interfaces;

/// <summary>
/// Abstraction over a Modbus TCP client connection.
///
/// Why an interface? The clean architecture principle of Dependency Inversion:
/// the Application layer defines WHAT it needs (read registers), and the
/// Infrastructure layer provides HOW (NModbus library). This makes the polling
/// logic testable without a real Modbus device.
///
/// Connection lifecycle:
///   1. ConnectAsync() - establish TCP connection (done once)
///   2. ReadHoldingRegistersAsync() - called repeatedly on the same connection
///   3. Disconnect() - tear down when shutting down
///
/// Why persistent connections matter:
///   Each Modbus TCP connection involves a TCP handshake (~1-3ms on LAN).
///   At 1-second polling intervals this overhead is small, but in production
///   with dozens of devices and sub-second polling, connection reuse avoids
///   thousands of handshakes per minute and reduces load on constrained PLCs.
/// </summary>
public interface IModbusClient
{
    /// <summary>
    /// Establishes a persistent TCP connection to the Modbus device.
    /// This connection is reused for all subsequent register reads.
    /// </summary>
    /// <param name="host">Hostname or IP of the Modbus TCP server.</param>
    /// <param name="port">TCP port (e.g., 502 or 1502 for simulators).</param>
    Task ConnectAsync(string host, int port);

    /// <summary>
    /// Reads a contiguous block of holding registers (Modbus function code 0x03).
    ///
    /// Batch reading is critical for performance: reading 6 registers in one
    /// request takes a single round-trip (~1-5ms), whereas 6 individual reads
    /// would take 6 round-trips. This is especially important over high-latency
    /// links (cellular, satellite) common in industrial IoT.
    /// </summary>
    /// <param name="slaveId">Modbus unit/slave ID (1-247).</param>
    /// <param name="startAddress">First register address to read (0-based).</param>
    /// <param name="count">Number of consecutive registers to read.</param>
    /// <returns>Array of raw 16-bit register values.</returns>
    Task<ushort[]> ReadHoldingRegistersAsync(byte slaveId, ushort startAddress, ushort count);

    /// <summary>
    /// Closes the TCP connection and releases resources.
    /// </summary>
    void Disconnect();
}
