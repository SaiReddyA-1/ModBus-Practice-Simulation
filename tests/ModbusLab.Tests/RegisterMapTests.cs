using ModbusDeviceSimulator.DeviceCore;

namespace ModbusLab.Tests;

public class RegisterMapTests
{
    [Fact]
    public void AddressesAreContiguousFromZero()
    {
        ushort[] addresses =
        {
            RegisterMap.Temperature, RegisterMap.Humidity, RegisterMap.Pressure,
            RegisterMap.Voltage, RegisterMap.Current, RegisterMap.Power
        };

        Assert.Equal(Enumerable.Range(0, RegisterMap.RegisterCount).Select(i => (ushort)i), addresses);
    }

    [Theory]
    [InlineData(RegisterMap.Temperature, 235, "23.5 C")]
    [InlineData(RegisterMap.Humidity, 65, "65 %")]
    [InlineData(RegisterMap.Pressure, 1013, "1013 hPa")]
    [InlineData(RegisterMap.Voltage, 230, "230 V")]
    [InlineData(RegisterMap.Current, 85, "8.5 A")]
    [InlineData(RegisterMap.Power, 1955, "1955 W")]
    public void FormatValueAppliesScalingAndUnits(ushort address, ushort raw, string expected)
    {
        Assert.Equal(expected, RegisterMap.FormatValue(address, raw));
    }

    [Fact]
    public void UnknownAddressesAreLabelledNotThrown()
    {
        Assert.Equal("Unknown (42)", RegisterMap.GetRegisterName(42));
        Assert.Equal("7", RegisterMap.FormatValue(42, 7));
    }
}
