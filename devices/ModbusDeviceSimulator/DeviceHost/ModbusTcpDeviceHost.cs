using System.Net;
using System.Net.Sockets;
using NModbus;
using ModbusDeviceSimulator.DeviceCore;

namespace ModbusDeviceSimulator.DeviceHost;

/// <summary>
/// Hosts a Modbus TCP slave (server) that exposes the device's holding registers
/// to any Modbus TCP master (client) on the network.
///
/// MODBUS TCP OVERVIEW:
/// --------------------
/// Modbus TCP is the TCP/IP variant of the Modbus protocol, widely used in industrial
/// automation. It uses a simple request/response model:
///
///   1. A "master" (client) connects via TCP and sends a request, e.g.
///      "Read Holding Registers starting at address 0, quantity 6"
///   2. The "slave" (server, this class) responds with the requested register values.
///
/// The standard Modbus TCP port is 502, but we use 1502 to avoid requiring root/admin
/// privileges (ports below 1024 are privileged on most systems).
///
/// SLAVE ID:
/// ---------
/// Each Modbus device on a network has a unique "slave ID" (1-247). In Modbus TCP,
/// the slave ID is embedded in the protocol header (called "Unit Identifier"). Even
/// though TCP already identifies the device by IP address, the slave ID is still used
/// for compatibility and for TCP-to-RTU gateways.
///
/// NModbus ARCHITECTURE:
/// ---------------------
/// NModbus uses a "SlaveNetwork" pattern:
///   - A TcpListener accepts incoming TCP connections.
///   - A SlaveNetwork manages the listener and routes requests to the correct slave.
///   - Each Slave has a DataStore containing Coils, Inputs, and Holding Registers.
///   - When a master reads holding register 0, NModbus returns the value from the
///     slave's DataStore.HoldingRegisters at that address.
/// </summary>
public class ModbusTcpDeviceHost
{
    private readonly DeviceState _deviceState;
    private readonly byte _slaveId;
    private readonly int _port;

    private TcpListener? _listener;
    private IModbusSlaveNetwork? _network;
    private IModbusSlave? _slave;

    public ModbusTcpDeviceHost(DeviceState deviceState, byte slaveId, int port)
    {
        _deviceState = deviceState;
        _slaveId = slaveId;
        _port = port;
    }

    /// <summary>
    /// Starts the Modbus TCP server and listens for incoming master connections.
    /// This method blocks until the cancellation token is triggered.
    /// </summary>
    /// <param name="cancellationToken">Token to signal graceful shutdown.</param>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // Step 1: Create a TCP listener on the configured port.
        // IPAddress.Any means we accept connections on all network interfaces.
        _listener = new TcpListener(IPAddress.Any, _port);
        _listener.Start();
        Console.WriteLine($"[Device] Modbus TCP listener started on port {_port}");

        // Step 2: Create the NModbus factory -- this is the entry point for all NModbus operations.
        var factory = new ModbusFactory();

        // Step 3: Create a slave network -- this manages the TCP listener and routes
        // incoming Modbus requests to the appropriate slave by ID.
        _network = factory.CreateSlaveNetwork(_listener);
        Console.WriteLine("[Device] Modbus slave network created");

        // Step 4: Create a slave with our configured ID.
        // The slave has a DataStore with HoldingRegisters, InputRegisters, Coils, etc.
        _slave = factory.CreateSlave(_slaveId);
        Console.WriteLine($"[Device] Modbus slave created with ID {_slaveId}");

        // Step 5: Add the slave to the network so it can respond to requests.
        _network.AddSlave(_slave);
        Console.WriteLine($"[Device] Slave {_slaveId} added to network -- ready for connections");

        // Step 6: Seed the initial register values so the first Modbus read gets real data.
        SyncRegistersToSlave();

        // Step 7: Start a background task that continuously syncs our DeviceState
        // registers into the NModbus DataStore. This is necessary because NModbus
        // maintains its own internal copy of register values.
        _ = Task.Run(() => RegisterSyncLoop(cancellationToken), cancellationToken);

        // Step 8: Start listening for Modbus TCP connections.
        // This blocks until the cancellation token is triggered.
        Console.WriteLine("[Device] Listening for Modbus TCP master connections...");
        Console.WriteLine($"[Device] Connect with: modbus TCP master -> 127.0.0.1:{_port}, slave ID {_slaveId}");
        Console.WriteLine();

        try
        {
            await _network.ListenAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Expected during graceful shutdown -- not an error.
            Console.WriteLine("[Device] Modbus TCP listener shutting down...");
        }
        finally
        {
            _listener.Stop();
            Console.WriteLine("[Device] Modbus TCP listener stopped");
        }
    }

    /// <summary>
    /// Continuously copies register values from our DeviceState into the NModbus
    /// slave DataStore. This runs in the background so that when a Modbus master
    /// reads registers, it gets the latest sensor values.
    ///
    /// WHY IS THIS NEEDED?
    /// NModbus maintains its own internal array of register values. Our simulation
    /// updates DeviceState, but NModbus doesn't know about that. We bridge the gap
    /// by periodically copying values from DeviceState -> NModbus DataStore.
    /// </summary>
    private async Task RegisterSyncLoop(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                SyncRegistersToSlave();
                await Task.Delay(100, cancellationToken); // Sync 10x per second for responsiveness
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>
    /// Copies all register values from DeviceState into the NModbus slave DataStore.
    ///
    /// IMPORTANT NOTE ON NModbus ADDRESSING:
    /// NModbus DataStore uses 1-based addressing internally (matching the Modbus
    /// documentation convention where holding registers start at 40001). So when
    /// we write to address 0 in our register map, we write to index 1 in the
    /// NModbus DataStore.
    /// </summary>
    private void SyncRegistersToSlave()
    {
        if (_slave == null) return;

        var registers = _deviceState.GetAllRegisters();

        // WritePoints(startAddress, values[]) writes values into the DataStore.
        // When a Modbus master reads holding register at address 0 (function code 0x03),
        // NModbus maps it to DataStore.HoldingRegisters.ReadPoints(0, count).
        // So we write at address 0 to align with the master's read address.
        _slave.DataStore.HoldingRegisters.WritePoints(0, registers);
    }
}
