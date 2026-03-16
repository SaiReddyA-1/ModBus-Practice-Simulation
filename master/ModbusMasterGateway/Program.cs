using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModbusMasterGateway.Application.Interfaces;
using ModbusMasterGateway.Application.Services;
using ModbusMasterGateway.Infrastructure.Modbus;
using ModbusMasterGateway.Infrastructure.MQTT;

// =============================================================================
// Modbus Master Gateway - Entry Point
// =============================================================================
//
// This console application acts as an industrial gateway that:
//   1. Reads sensor data from Modbus TCP devices (the device simulator)
//   2. Transforms raw register values into structured telemetry
//   3. Publishes the telemetry as JSON to an MQTT broker
//
// Architecture:
//   Uses the .NET Generic Host pattern, which provides:
//     - Dependency injection (DI) container
//     - Configuration (appsettings.json)
//     - Logging
//     - Graceful shutdown handling (Ctrl+C / SIGTERM)
//     - BackgroundService lifecycle management
//
// Clean Architecture Layers:
//   Domain/         - TelemetryReading, DeviceConfig (pure models, no dependencies)
//   Application/    - Interfaces and services (business logic, depends only on Domain)
//   Infrastructure/ - NModbus and MQTTnet implementations (external library adapters)
//   Program.cs      - Composition root (wires everything together)
//
// =============================================================================

var builder = Host.CreateApplicationBuilder(args);

// The Host builder automatically loads appsettings.json from the content root.
// No need to add it manually — CreateApplicationBuilder handles this.

// ---------------------------------------------------------------------------
// Register services with the DI container.
//
// The Dependency Inversion Principle in action:
//   - The Application layer defines interfaces (IModbusClient, ITelemetryPublisher)
//   - The Infrastructure layer provides implementations (NModbusClient, MqttTelemetryPublisher)
//   - Program.cs (the composition root) wires them together
//
// This means the polling service never knows about NModbus or MQTTnet directly;
// it only depends on the interfaces. You can swap implementations without
// touching the business logic.
// ---------------------------------------------------------------------------

// Singleton: one Modbus client instance shared across the application.
// In a multi-device scenario, you might register this as Transient and create
// one client per device. For our single-device demo, Singleton is simpler.
builder.Services.AddSingleton<IModbusClient, NModbusClient>();

// Singleton: one MQTT publisher with a persistent broker connection.
builder.Services.AddSingleton<ITelemetryPublisher, MqttTelemetryPublisher>();

// Singleton: the register transformer is stateless, so one instance suffices.
builder.Services.AddSingleton<IRegisterTransformer, RegisterTransformer>();

// Register the polling service as a hosted (background) service.
// The host will call ExecuteAsync() on startup and manage its lifecycle.
builder.Services.AddHostedService<PollingService>();

// Build and run the host.
// This blocks until the application is shut down (Ctrl+C, SIGTERM, or programmatic stop).
var host = builder.Build();
await host.RunAsync();
