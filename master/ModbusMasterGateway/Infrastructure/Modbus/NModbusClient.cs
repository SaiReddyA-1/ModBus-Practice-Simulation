using System.Net.Sockets;
using NModbus;
using ModbusMasterGateway.Application.Interfaces;

namespace ModbusMasterGateway.Infrastructure.Modbus;

/// <summary>
/// Modbus TCP client implementation using the NModbus library.
///
/// Connection Architecture:
/// ========================
/// This client wraps a raw TcpClient and an NModbus IModbusMaster into a
/// persistent connection pattern:
///
///   [Gateway] --TcpClient--> [Device Simulator]
///                |
///         IModbusMaster (speaks the Modbus protocol over the TCP stream)
///
/// The TcpClient provides the transport layer (TCP socket), and IModbusMaster
/// provides the application layer (Modbus function codes, register addressing).
///
/// Why persistent connections?
///   In Modbus TCP, each connection involves a TCP 3-way handshake. For a gateway
///   polling at 1-second intervals, reconnecting each time would:
///     - Add 1-3ms latency per poll (negligible alone, but adds up across devices)
///     - Consume file descriptors on both gateway and device
///     - Risk hitting connection limits on resource-constrained PLCs
///   A persistent connection avoids all of this by keeping the socket open.
/// </summary>
public class NModbusClient : IModbusClient, IDisposable
{
    private TcpClient? _tcpClient;
    private IModbusMaster? _master;

    /// <summary>
    /// Factory for creating IModbusMaster instances.
    /// NModbus uses the factory pattern to support different transports
    /// (TCP, RTU/serial, ASCII) through the same API.
    /// </summary>
    private readonly ModbusFactory _modbusFactory = new();

    /// <summary>
    /// Establishes a persistent TCP connection to the Modbus device and
    /// creates an IModbusMaster for issuing Modbus commands.
    /// </summary>
    public async Task ConnectAsync(string host, int port)
    {
        // Dispose any existing connection before creating a new one.
        // This handles the reconnection scenario where we're recovering
        // from a dropped connection.
        Disconnect();

        _tcpClient = new TcpClient();

        // ConnectAsync establishes the TCP socket connection.
        // This is the only async operation in the connection setup;
        // once the socket is connected, NModbus operates synchronously
        // on the stream (but we wrap reads in Task.Run for async behavior).
        await _tcpClient.ConnectAsync(host, port);

        // Create an IModbusMaster that speaks the Modbus TCP protocol
        // over the established TCP stream. This master object is reused
        // for all subsequent register reads on this connection.
        _master = _modbusFactory.CreateMaster(_tcpClient);

        // Set a read timeout to avoid hanging indefinitely if the device
        // stops responding. In production, tune this based on your network
        // characteristics and device response times.
        _master.Transport.ReadTimeout = 5000;  // 5 seconds
        _master.Transport.WriteTimeout = 5000; // 5 seconds
    }

    /// <summary>
    /// Reads a contiguous block of holding registers using Modbus function code 0x03.
    ///
    /// How batch register reads work:
    ///   The Modbus protocol supports reading up to 125 consecutive 16-bit
    ///   registers in a single request. The request contains:
    ///     - Function code: 0x03 (Read Holding Registers)
    ///     - Start address: first register to read (0-based)
    ///     - Quantity: number of consecutive registers
    ///
    ///   The device responds with all requested register values in a single
    ///   response frame, making this extremely efficient compared to individual
    ///   reads. For our 6 sensor values, one batch read replaces 6 requests.
    /// </summary>
    public async Task<ushort[]> ReadHoldingRegistersAsync(byte slaveId, ushort startAddress, ushort count)
    {
        if (_master == null)
        {
            throw new InvalidOperationException(
                "Modbus client is not connected. Call ConnectAsync() first.");
        }

        // NModbus's ReadHoldingRegistersAsync sends a Modbus request over the
        // TCP stream and waits for the response. The returned array contains
        // the raw 16-bit register values in order.
        return await _master.ReadHoldingRegistersAsync(slaveId, startAddress, count);
    }

    /// <summary>
    /// Closes the TCP connection and releases the Modbus master.
    /// Safe to call multiple times or when not connected.
    /// </summary>
    public void Disconnect()
    {
        // Dispose the Modbus master first (it may flush pending operations),
        // then close the underlying TCP socket.
        _master?.Dispose();
        _master = null;

        _tcpClient?.Close();
        _tcpClient?.Dispose();
        _tcpClient = null;
    }

    /// <summary>
    /// Ensures resources are cleaned up if Disconnect() was not called explicitly.
    /// </summary>
    public void Dispose()
    {
        Disconnect();
        GC.SuppressFinalize(this);
    }
}
