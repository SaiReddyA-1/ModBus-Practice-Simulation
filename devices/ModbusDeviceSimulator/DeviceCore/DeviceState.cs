namespace ModbusDeviceSimulator.DeviceCore;

/// <summary>
/// Holds the current state of all device registers in a thread-safe manner.
///
/// THREAD SAFETY:
/// --------------
/// In a real Modbus device (and in this simulator), register values are written by
/// the sensor/measurement loop AND read by the Modbus communication handler -- these
/// run on different threads. Without synchronization, a Modbus read could see a
/// partially-updated set of registers (e.g., voltage updated but power still reflecting
/// the old voltage). We use a lock to ensure atomic reads and writes of the full
/// register set.
/// </summary>
public class DeviceState
{
    // The backing store: one ushort per register, matching the register map.
    private readonly ushort[] _registers = new ushort[RegisterMap.RegisterCount];

    // Lock object for thread-safe access. All reads and writes to _registers
    // must be performed while holding this lock.
    private readonly object _lock = new();

    /// <summary>
    /// Reads a single register value by address. Thread-safe.
    /// </summary>
    /// <param name="address">Zero-based register address (see RegisterMap).</param>
    /// <returns>The current 16-bit value stored in that register.</returns>
    public ushort ReadRegister(ushort address)
    {
        lock (_lock)
        {
            return _registers[address];
        }
    }

    /// <summary>
    /// Writes a single register value by address. Thread-safe.
    /// </summary>
    /// <param name="address">Zero-based register address (see RegisterMap).</param>
    /// <param name="value">The 16-bit value to store.</param>
    public void WriteRegister(ushort address, ushort value)
    {
        lock (_lock)
        {
            _registers[address] = value;
        }
    }

    /// <summary>
    /// Returns a snapshot (copy) of all register values. Thread-safe.
    /// The returned array is a copy, so the caller can read it without holding the lock.
    /// </summary>
    /// <returns>A new array containing all current register values.</returns>
    public ushort[] GetAllRegisters()
    {
        lock (_lock)
        {
            // Return a copy so the caller doesn't need to worry about thread safety
            // when iterating over the values.
            return (ushort[])_registers.Clone();
        }
    }

    /// <summary>
    /// Writes multiple register values at once, atomically. Thread-safe.
    /// This ensures that a Modbus read will never see a half-updated state
    /// (e.g., new voltage but old power).
    /// </summary>
    /// <param name="values">Array of values to write, starting at address 0.</param>
    public void WriteAllRegisters(ushort[] values)
    {
        if (values.Length != RegisterMap.RegisterCount)
        {
            throw new ArgumentException(
                $"Expected {RegisterMap.RegisterCount} values, got {values.Length}.",
                nameof(values));
        }

        lock (_lock)
        {
            Array.Copy(values, _registers, RegisterMap.RegisterCount);
        }
    }
}
