using ModbusDeviceSimulator.DeviceCore;

namespace ModbusLab.Tests;

public class SensorValueGeneratorTests
{
    [Fact]
    public void ProducesOneValuePerRegister()
    {
        var values = new SensorValueGenerator(new Random(1)).GenerateNext();

        Assert.Equal(RegisterMap.RegisterCount, values.Length);
    }

    [Fact]
    public void SameSeedGivesSameSequence()
    {
        var a = new SensorValueGenerator(new Random(42));
        var b = new SensorValueGenerator(new Random(42));

        for (var i = 0; i < 50; i++)
        {
            Assert.Equal(a.GenerateNext(), b.GenerateNext());
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ValuesStayInsideRealisticBounds(int seed)
    {
        var generator = new SensorValueGenerator(new Random(seed));

        // Long run so the clamp at both ends is exercised.
        for (var i = 0; i < 20_000; i++)
        {
            var v = generator.GenerateNext();

            Assert.InRange(v[RegisterMap.Temperature], (ushort)200, (ushort)350);
            Assert.InRange(v[RegisterMap.Humidity], (ushort)40, (ushort)80);
            Assert.InRange(v[RegisterMap.Pressure], (ushort)1000, (ushort)1050);
            Assert.InRange(v[RegisterMap.Voltage], (ushort)210, (ushort)240);
            Assert.InRange(v[RegisterMap.Current], (ushort)10, (ushort)150);
        }
    }

    [Fact]
    public void PowerIsConsistentWithVoltageAndCurrent()
    {
        var generator = new SensorValueGenerator(new Random(5));

        for (var i = 0; i < 2_000; i++)
        {
            var v = generator.GenerateNext();
            double volts = v[RegisterMap.Voltage];
            double amps = v[RegisterMap.Current] / 10.0;

            // Registers are truncated to integers, so allow the rounding slack:
            // up to 1 V and 0.1 A of truncation on the inputs.
            var expected = volts * amps;
            var slack = amps + volts * 0.1 + 1;
            Assert.InRange(v[RegisterMap.Power], expected - slack, expected + slack);
        }
    }

    [Fact]
    public void ReadingsDriftSmoothlyBetweenTicks()
    {
        var generator = new SensorValueGenerator(new Random(9));
        var previous = generator.GenerateNext();

        for (var i = 0; i < 1_000; i++)
        {
            var next = generator.GenerateNext();

            // Max step is 0.15 C (1.5 in x10 units) so a jump of 3 means a bug.
            Assert.True(Math.Abs(next[RegisterMap.Temperature] - previous[RegisterMap.Temperature]) <= 3);
            Assert.True(Math.Abs(next[RegisterMap.Voltage] - previous[RegisterMap.Voltage]) <= 3);
            previous = next;
        }
    }
}
