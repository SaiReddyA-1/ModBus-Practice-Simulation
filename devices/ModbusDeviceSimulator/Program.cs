using ModbusDeviceSimulator.DeviceCore;
using ModbusDeviceSimulator.DeviceHost;

// ============================================================================
// MODBUS DEVICE SIMULATOR - Entry Point
// ============================================================================
//
// Simulates a Modbus TCP device with 6 holding registers.
//
// Usage:
//   dotnet run                          -> port 1502, slave ID 1
//   dotnet run -- --port 1503           -> port 1503, slave ID 1
//   dotnet run -- --port 1504 --id 2    -> port 1504, slave ID 2
//
// Or run the compiled binary directly:
//   ./ModbusDeviceSimulator --port 1503
// ============================================================================

// --- Parse command-line arguments ---
int port = 1502;
byte slaveId = 1;
int updateIntervalMs = 500;

for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--port" when i + 1 < args.Length:
            port = int.Parse(args[++i]);
            break;
        case "--id" when i + 1 < args.Length:
            slaveId = byte.Parse(args[++i]);
            break;
        case "--interval" when i + 1 < args.Length:
            updateIntervalMs = int.Parse(args[++i]);
            break;
    }
}

Console.WriteLine($"[Device:{port}] Starting Modbus Device Simulator");
Console.WriteLine($"[Device:{port}]   Slave ID: {slaveId} | Port: {port} | Interval: {updateIntervalMs}ms");

// --- Graceful shutdown ---
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

// --- Create core components ---
var deviceState = new DeviceState();
var sensorGenerator = new SensorValueGenerator();
var modbusHost = new ModbusTcpDeviceHost(deviceState, slaveId, port);

// --- Sensor simulation loop (background) ---
var sensorTask = Task.Run(async () =>
{
    int cycle = 0;
    while (!cts.Token.IsCancellationRequested)
    {
        try
        {
            ushort[] values = sensorGenerator.GenerateNext();
            deviceState.WriteAllRegisters(values);
            cycle++;

            // Log every 10th cycle to reduce noise when running 10 devices
            if (cycle % 10 == 1)
            {
                double temp = values[RegisterMap.Temperature] / 10.0;
                double curr = values[RegisterMap.Current] / 10.0;
                Console.WriteLine(
                    $"[Device:{port}] Cycle {cycle}: " +
                    $"Temp={temp:F1}C Hum={values[RegisterMap.Humidity]}% " +
                    $"Press={values[RegisterMap.Pressure]}hPa " +
                    $"V={values[RegisterMap.Voltage]}V I={curr:F1}A P={values[RegisterMap.Power]}W");
            }

            await Task.Delay(updateIntervalMs, cts.Token);
        }
        catch (OperationCanceledException) { break; }
    }
}, cts.Token);

// --- Start Modbus TCP server (blocks until shutdown) ---
try
{
    await modbusHost.StartAsync(cts.Token);
}
catch (OperationCanceledException) { }

await sensorTask;
Console.WriteLine($"[Device:{port}] Shut down.");
