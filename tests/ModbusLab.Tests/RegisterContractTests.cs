using ModbusDeviceSimulator.DeviceCore;
using ModbusMasterGateway.Application.Services;

namespace ModbusLab.Tests;

/// <summary>
/// The simulator and the gateway are separate projects that agree on a register
/// layout only by convention. These tests pin that contract: whatever the device
/// writes, the gateway must decode back to the same physical value.
/// </summary>
public class RegisterContractTests
{
    private readonly RegisterTransformer _transformer = new();

    [Fact]
    public void Transformer_ReversesTheDeviceScaling()
    {
        // 23.5 C and 8.5 A are stored x10 on the device.
        var regs = new ushort[] { 235, 65, 1013, 230, 85, 1955 };

        var reading = _transformer.Transform("sensor-1", regs);

        Assert.Equal("sensor-1", reading.DeviceId);
        Assert.Equal(23.5, reading.Temperature, 3);
        Assert.Equal(65, reading.Humidity);
        Assert.Equal(1013, reading.Pressure);
        Assert.Equal(230, reading.Voltage);
        Assert.Equal(8.5, reading.Current, 3);
        Assert.Equal(1955, reading.Power);
    }

    [Fact]
    public void Transformer_RejectsShortRegisterBlocks()
    {
        Assert.Throws<ArgumentException>(() => _transformer.Transform("s", new ushort[5]));
    }

    [Fact]
    public void Transformer_StampsUtcTime()
    {
        var before = DateTime.UtcNow;
        var reading = _transformer.Transform("s", new ushort[6]);
        var after = DateTime.UtcNow;

        Assert.InRange(reading.Timestamp, before, after);
        Assert.Equal(DateTimeKind.Utc, reading.Timestamp.Kind);
    }

    [Fact]
    public void Transformer_IgnoresExtraRegisters()
    {
        var regs = new ushort[] { 100, 50, 1000, 220, 20, 440, 9999, 9999 };

        var reading = _transformer.Transform("s", regs);

        Assert.Equal(10.0, reading.Temperature, 3);
        Assert.Equal(440, reading.Power);
    }

    [Fact]
    public void DeviceOutput_RoundTripsThroughTransformer()
    {
        var generator = new SensorValueGenerator(new Random(7));

        for (var i = 0; i < 500; i++)
        {
            var regs = generator.GenerateNext();
            var reading = _transformer.Transform("sensor-1", regs);

            Assert.Equal(regs[RegisterMap.Temperature] / 10.0, reading.Temperature, 3);
            Assert.Equal(regs[RegisterMap.Current] / 10.0, reading.Current, 3);
            Assert.Equal(regs[RegisterMap.Power], reading.Power);
        }
    }
}
