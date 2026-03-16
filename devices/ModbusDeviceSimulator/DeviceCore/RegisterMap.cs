namespace ModbusDeviceSimulator.DeviceCore;

/// <summary>
/// Defines the Modbus holding register map for our simulated industrial device.
///
/// MODBUS REGISTER CONCEPTS:
/// -------------------------
/// In Modbus, data is organized into "registers" -- 16-bit (ushort) memory locations.
/// There are four types of registers:
///   - Coils (read/write bits)           -> addresses 00001-09999
///   - Discrete Inputs (read-only bits)  -> addresses 10001-19999
///   - Input Registers (read-only words) -> addresses 30001-39999
///   - Holding Registers (read/write words) -> addresses 40001-49999
///
/// This simulator uses HOLDING REGISTERS (40001+), which is the most common type
/// for sensor values in industrial devices. The "40001" notation is the Modbus
/// documentation convention; the actual wire protocol uses zero-based addressing
/// (so 40001 = address 0, 40002 = address 1, etc.).
///
/// Each register holds a single ushort (0-65535). For values that need decimal
/// precision (like temperature 23.5C), we store them scaled by 10 (e.g., 235).
/// The SCADA/HMI system reading the device knows to divide by 10.
/// </summary>
public static class RegisterMap
{
    // --- Register Addresses (zero-based, as used on the wire) ---

    /// <summary>Temperature in degrees Celsius, scaled x10 (e.g., 235 = 23.5C). Modbus address 40001.</summary>
    public const ushort Temperature = 0;

    /// <summary>Relative humidity in percent (e.g., 65 = 65%). Modbus address 40002.</summary>
    public const ushort Humidity = 1;

    /// <summary>Atmospheric pressure in hPa (e.g., 1013 = 1013 hPa). Modbus address 40003.</summary>
    public const ushort Pressure = 2;

    /// <summary>AC voltage in volts (e.g., 230 = 230V). Modbus address 40004.</summary>
    public const ushort Voltage = 3;

    /// <summary>Current draw in amps, scaled x10 (e.g., 85 = 8.5A). Modbus address 40005.</summary>
    public const ushort Current = 4;

    /// <summary>Power consumption in watts, computed from voltage * current. Modbus address 40006.</summary>
    public const ushort Power = 5;

    /// <summary>Total number of registers in this device's register map.</summary>
    public const int RegisterCount = 6;

    /// <summary>
    /// Returns a human-readable name for a given register address.
    /// Useful for logging and diagnostics.
    /// </summary>
    public static string GetRegisterName(ushort address) => address switch
    {
        Temperature => "Temperature (x10 C)",
        Humidity    => "Humidity (%)",
        Pressure    => "Pressure (hPa)",
        Voltage     => "Voltage (V)",
        Current     => "Current (x10 A)",
        Power       => "Power (W)",
        _           => $"Unknown ({address})"
    };

    /// <summary>
    /// Formats a raw register value into a human-readable string with units.
    /// Handles the x10 scaling for Temperature and Current.
    /// </summary>
    public static string FormatValue(ushort address, ushort rawValue) => address switch
    {
        Temperature => $"{rawValue / 10.0:F1} C",
        Humidity    => $"{rawValue} %",
        Pressure    => $"{rawValue} hPa",
        Voltage     => $"{rawValue} V",
        Current     => $"{rawValue / 10.0:F1} A",
        Power       => $"{rawValue} W",
        _           => rawValue.ToString()
    };
}
