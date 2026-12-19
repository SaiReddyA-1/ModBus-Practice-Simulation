namespace ModbusDeviceSimulator.DeviceCore;

/// <summary>
/// Generates realistic, smoothly-changing sensor values for the simulated device.
///
/// SMOOTH RANDOM WALK:
/// -------------------
/// Real sensors don't jump randomly between values -- temperature changes gradually,
/// voltage fluctuates within a narrow band, etc. This generator uses a "random walk"
/// approach: each tick, values move by a small random delta from their previous value,
/// clamped to realistic min/max bounds. This produces the kind of slowly-drifting
/// readings you'd see on a real industrial sensor.
///
/// SCALING CONVENTION:
/// -------------------
/// Modbus registers are 16-bit unsigned integers (0-65535). For values that need
/// decimal precision, we use a fixed scaling factor:
///   - Temperature: stored as value * 10  (23.5C -> register value 235)
///   - Current: stored as value * 10      (8.5A  -> register value 85)
///   - Other values: stored as-is (integers are sufficient)
/// The SCADA system reading these registers applies the inverse scaling.
/// </summary>
public class SensorValueGenerator
{
    private readonly Random _random;

    /// <summary>Creates a generator with a time-based seed (normal runtime use).</summary>
    public SensorValueGenerator() : this(new Random()) { }

    /// <summary>Creates a generator with a supplied Random so tests can be deterministic.</summary>
    public SensorValueGenerator(Random random) => _random = random;

    // Current floating-point values (before scaling to ushort).
    // We track these as doubles so the random walk is smooth.
    private double _temperature = 25.0;   // Starting at 25.0 C
    private double _humidity = 55.0;      // Starting at 55%
    private double _pressure = 1013.0;    // Starting at 1013 hPa (standard atmosphere)
    private double _voltage = 230.0;      // Starting at 230V (European standard)
    private double _current = 5.0;        // Starting at 5.0A

    // Bounds for each sensor -- values are clamped to these realistic ranges.
    private const double TempMin = 20.0, TempMax = 35.0;
    private const double HumMin = 40.0, HumMax = 80.0;
    private const double PresMin = 1000.0, PresMax = 1050.0;
    private const double VoltMin = 210.0, VoltMax = 240.0;
    private const double CurrMin = 1.0, CurrMax = 15.0;

    /// <summary>
    /// Advances the simulation by one tick, generating the next set of register values.
    /// Each sensor value takes a small random step from its previous value.
    /// </summary>
    /// <returns>
    /// An array of 6 ushort values ready to be written into the device registers,
    /// in register-map order (Temperature, Humidity, Pressure, Voltage, Current, Power).
    /// </returns>
    public ushort[] GenerateNext()
    {
        // --- Random Walk ---
        // Each value moves by a small random delta. The delta size controls how
        // "noisy" the sensor appears. Larger deltas = more variation per tick.

        // Different step sizes simulate different sensor characteristics:
        // - Temperature changes slowly (thermal mass) -> small step
        // - Humidity drifts moderately -> medium step
        // - Pressure changes very slowly (weather) -> tiny step
        // - Voltage fluctuates quickly (electrical noise) -> larger step
        // - Current varies with load changes -> medium-large step
        _temperature = RandomWalk(_temperature, stepSize: 0.15, TempMin, TempMax);
        _humidity    = RandomWalk(_humidity,    stepSize: 0.4, HumMin, HumMax);
        _pressure    = RandomWalk(_pressure,    stepSize: 0.3, PresMin, PresMax);
        _voltage     = RandomWalk(_voltage,     stepSize: 1.5, VoltMin, VoltMax);
        _current     = RandomWalk(_current,     stepSize: 0.5, CurrMin, CurrMax);

        // Power is derived: P = V * I (basic electrical formula).
        // This makes power values physically consistent with voltage and current.
        double power = _voltage * _current;

        // --- Scale and convert to ushort register values ---
        var values = new ushort[RegisterMap.RegisterCount];
        values[RegisterMap.Temperature] = (ushort)(_temperature * 10);  // x10 scaling for one decimal
        values[RegisterMap.Humidity]    = (ushort)_humidity;
        values[RegisterMap.Pressure]    = (ushort)_pressure;
        values[RegisterMap.Voltage]     = (ushort)_voltage;
        values[RegisterMap.Current]     = (ushort)(_current * 10);      // x10 scaling for one decimal
        values[RegisterMap.Power]       = (ushort)power;

        return values;
    }

    /// <summary>
    /// Performs one step of a bounded random walk.
    /// The value moves by a random amount in [-stepSize, +stepSize],
    /// then is clamped to [min, max].
    /// </summary>
    private double RandomWalk(double current, double stepSize, double min, double max)
    {
        // Generate a random delta in the range [-stepSize, +stepSize].
        // NextDouble() returns [0.0, 1.0), so we shift and scale it.
        double delta = (_random.NextDouble() * 2.0 - 1.0) * stepSize;

        // Apply the delta and clamp to bounds.
        double next = current + delta;
        return Math.Clamp(next, min, max);
    }
}
