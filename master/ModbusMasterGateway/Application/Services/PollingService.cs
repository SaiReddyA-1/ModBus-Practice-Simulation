using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModbusMasterGateway.Application.Interfaces;
using ModbusMasterGateway.Domain;

namespace ModbusMasterGateway.Application.Services;

/// <summary>
/// The core polling loop that ties together Modbus reads, data transformation, and MQTT publishing.
///
/// This is implemented as a BackgroundService, which is the .NET hosting model for
/// long-running background tasks. The host manages the service lifecycle:
///   - StartAsync() is called when the application starts
///   - ExecuteAsync() runs the main loop until cancellation is requested
///   - StopAsync() is called during graceful shutdown (Ctrl+C / SIGTERM)
///
/// Architecture Overview:
/// ======================
///   [Device Simulator] <--Modbus TCP--> [PollingService] --MQTT--> [Broker]
///
///   1. Connect to each Modbus device (persistent TCP connection)
///   2. Connect to the MQTT broker
///   3. Enter polling loop:
///      a. Batch read 6 holding registers from the device
///      b. Transform raw registers into a TelemetryReading
///      c. Publish the reading as JSON to an MQTT topic
///      d. Wait for the configured polling interval
///   4. On shutdown: disconnect from all devices and the broker
///
/// Why persistent connections?
///   Industrial gateways poll devices continuously. Creating a new TCP connection
///   for each read would add ~1-3ms of overhead per poll, increase load on the
///   PLC/device, and risk hitting connection limits. A persistent connection
///   keeps the socket open and reuses it for every read, reducing latency and
///   resource consumption.
/// </summary>
public class PollingService : BackgroundService
{
    private readonly IModbusClient _modbusClient;
    private readonly ITelemetryPublisher _publisher;
    private readonly IRegisterTransformer _transformer;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PollingService> _logger;

    /// <summary>
    /// Number of consecutive holding registers to read in a single batch request.
    /// Registers 0-5 contain: Temperature, Humidity, Pressure, Voltage, Current, Power.
    /// </summary>
    private const ushort RegisterCount = 6;

    /// <summary>
    /// Starting address for the batch register read.
    /// All 6 sensor values are laid out contiguously starting at address 0.
    /// </summary>
    private const ushort StartAddress = 0;

    public PollingService(
        IModbusClient modbusClient,
        ITelemetryPublisher publisher,
        IRegisterTransformer transformer,
        IConfiguration configuration,
        ILogger<PollingService> logger)
    {
        _modbusClient = modbusClient;
        _publisher = publisher;
        _transformer = transformer;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Load configuration from appsettings.json.
        // The polling interval controls how often we read from the device.
        var pollingIntervalMs = _configuration.GetValue<int>("Gateway:PollingIntervalMs", 1000);
        var devices = _configuration.GetSection("Gateway:Devices").Get<List<DeviceConfig>>()
            ?? new List<DeviceConfig>();

        if (devices.Count == 0)
        {
            _logger.LogWarning("[Gateway] No devices configured in appsettings.json. Exiting polling service.");
            return;
        }

        _logger.LogInformation("[Gateway] Starting Modbus Master Gateway");
        _logger.LogInformation("[Gateway] Polling interval: {IntervalMs}ms | Devices: {Count}",
            pollingIntervalMs, devices.Count);

        // Step 1: Connect to the MQTT broker.
        // This is done once at startup; the connection is reused for all publishes.
        try
        {
            await _publisher.ConnectAsync();
            _logger.LogInformation("[MQTT] Connected to broker");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[MQTT] Failed to connect to broker. Telemetry will not be published.");
            return;
        }

        // Step 2: Poll all configured devices in parallel.
        // Each device gets its own persistent Modbus TCP connection and polling loop.
        // Task.WhenAll runs them concurrently, which is critical for low-latency
        // multi-device polling -- we don't want device 2 to wait for device 1's read.
        var pollingTasks = devices.Select(device =>
        {
            // Each device needs its own Modbus client for its own TCP connection.
            var client = new Infrastructure.Modbus.NModbusClient();
            return PollDeviceAsync(device, client, pollingIntervalMs, stoppingToken);
        });

        await Task.WhenAll(pollingTasks);

        // Step 3: Clean up on shutdown.
        await _publisher.DisconnectAsync();
        _logger.LogInformation("[MQTT] Disconnected from broker");
        _logger.LogInformation("[Gateway] Shutdown complete");
    }

    /// <summary>
    /// Establishes a persistent Modbus TCP connection to a device and enters
    /// the polling loop. Handles reconnection if the connection drops.
    /// </summary>
    private async Task PollDeviceAsync(DeviceConfig device, IModbusClient client, int pollingIntervalMs, CancellationToken stoppingToken)
    {
        _logger.LogInformation("[Gateway] Starting polling for device '{DeviceId}' at {Host}:{Port} (slave {SlaveId})",
            device.DeviceId, device.Host, device.Port, device.SlaveId);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Establish a persistent Modbus TCP connection.
                // This connection stays open for the entire polling session,
                // avoiding the overhead of reconnecting on every read cycle.
                await client.ConnectAsync(device.Host, device.Port);
                _logger.LogInformation("[Modbus] Connected to {Host}:{Port} for device '{DeviceId}'",
                    device.Host, device.Port, device.DeviceId);

                // Enter the main polling loop on this persistent connection.
                await RunPollingLoopAsync(device, client, pollingIntervalMs, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Graceful shutdown requested - exit without reconnecting.
                _logger.LogInformation("[Gateway] Shutdown requested, stopping polling for '{DeviceId}'",
                    device.DeviceId);
                break;
            }
            catch (Exception ex)
            {
                // Connection lost or read failed. Log the error, disconnect,
                // wait briefly, and attempt to reconnect.
                _logger.LogError(ex, "[Modbus] Connection lost for device '{DeviceId}'. Reconnecting in 5 seconds...",
                    device.DeviceId);

                client.Disconnect();

                try
                {
                    await Task.Delay(5000, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        // Clean up the Modbus connection when we stop polling this device.
        client.Disconnect();
        _logger.LogInformation("[Modbus] Disconnected from device '{DeviceId}'", device.DeviceId);
    }

    /// <summary>
    /// The inner polling loop: reads registers, transforms data, publishes to MQTT.
    /// Runs until the connection fails or cancellation is requested.
    /// </summary>
    private async Task RunPollingLoopAsync(DeviceConfig device, IModbusClient client, int pollingIntervalMs, CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            // ---------------------------------------------------------------
            // Step A: Batch read 6 holding registers starting at address 0.
            //
            // Batch reading (also called "block read") fetches multiple
            // consecutive registers in a single Modbus request/response cycle.
            // This is far more efficient than reading one register at a time:
            //   - 1 batch read  = 1 TCP round-trip  (~1-5ms)
            //   - 6 single reads = 6 TCP round-trips (~6-30ms)
            //
            // The Modbus function code used is 0x03 (Read Holding Registers).
            // ---------------------------------------------------------------
            _logger.LogDebug("[Modbus] Reading {Count} registers from address {Start} on device '{DeviceId}'",
                RegisterCount, StartAddress, device.DeviceId);

            var registers = await client.ReadHoldingRegistersAsync(
                device.SlaveId, StartAddress, RegisterCount);

            _logger.LogDebug("[Modbus] Raw registers from '{DeviceId}': [{Values}]",
                device.DeviceId, string.Join(", ", registers));

            // ---------------------------------------------------------------
            // Step B: Transform raw register values into a domain model.
            //
            // The transformation pipeline handles:
            //   - Mapping register indices to named properties
            //   - Applying scaling factors (e.g., divide by 10 for temperature)
            //   - Stamping the reading with a UTC timestamp
            // ---------------------------------------------------------------
            var reading = _transformer.Transform(device.DeviceId, registers);

            _logger.LogInformation(
                "[Gateway] Device '{DeviceId}' | Temp={Temp:F1}C Hum={Hum}% Press={Press}hPa " +
                "V={Volt}V I={Curr:F1}A P={Power}W",
                reading.DeviceId, reading.Temperature, reading.Humidity, reading.Pressure,
                reading.Voltage, reading.Current, reading.Power);

            // ---------------------------------------------------------------
            // Step C: Publish the reading to MQTT.
            //
            // The publisher serializes the reading to JSON and sends it to
            // a topic like: factory/sensors/sensor-1/telemetry
            //
            // MQTT topic structure convention:
            //   {domain}/{category}/{deviceId}/{message-type}
            //
            // This hierarchical structure allows subscribers to:
            //   - Listen to all factory data:       factory/#
            //   - Listen to all sensors:            factory/sensors/#
            //   - Listen to a specific device:      factory/sensors/sensor-1/#
            //   - Listen to telemetry only:         factory/sensors/+/telemetry
            // ---------------------------------------------------------------
            await _publisher.PublishAsync(reading);

            _logger.LogDebug("[MQTT] Published telemetry for device '{DeviceId}'", device.DeviceId);

            // ---------------------------------------------------------------
            // Step D: Wait for the configured polling interval.
            //
            // Using Task.Delay with a CancellationToken ensures we can
            // respond to shutdown requests promptly, even mid-sleep.
            // ---------------------------------------------------------------
            await Task.Delay(pollingIntervalMs, stoppingToken);
        }
    }
}
