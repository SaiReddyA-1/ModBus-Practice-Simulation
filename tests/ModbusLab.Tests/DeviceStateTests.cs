using ModbusDeviceSimulator.DeviceCore;

namespace ModbusLab.Tests;

public class DeviceStateTests
{
    [Fact]
    public void StartsZeroed()
    {
        var state = new DeviceState();

        Assert.All(state.GetAllRegisters(), r => Assert.Equal(0, r));
    }

    [Fact]
    public void WriteThenReadSingleRegister()
    {
        var state = new DeviceState();

        state.WriteRegister(RegisterMap.Voltage, 231);

        Assert.Equal(231, state.ReadRegister(RegisterMap.Voltage));
    }

    [Fact]
    public void SnapshotIsACopy()
    {
        var state = new DeviceState();
        var snapshot = state.GetAllRegisters();

        snapshot[0] = 999;

        Assert.Equal(0, state.ReadRegister(0));
    }

    [Fact]
    public void WriteAllRejectsWrongLength()
    {
        var state = new DeviceState();

        Assert.Throws<ArgumentException>(() => state.WriteAllRegisters(new ushort[RegisterMap.RegisterCount - 1]));
        Assert.Throws<ArgumentException>(() => state.WriteAllRegisters(new ushort[RegisterMap.RegisterCount + 1]));
    }

    [Fact]
    public async Task ConcurrentBlockWritesAreNeverObservedHalfApplied()
    {
        // Each block holds the same number in every register. If WriteAllRegisters
        // were not atomic, a reader could see a mix of two different blocks.
        var state = new DeviceState();
        using var cts = new CancellationTokenSource();
        var torn = 0;

        var writer = Task.Run(() =>
        {
            for (ushort n = 1; n <= 20_000; n++)
            {
                var block = new ushort[RegisterMap.RegisterCount];
                Array.Fill(block, n);
                state.WriteAllRegisters(block);
            }
            cts.Cancel();
        });

        var reader = Task.Run(() =>
        {
            while (!cts.IsCancellationRequested)
            {
                var snap = state.GetAllRegisters();
                if (snap.Distinct().Count() > 1) Interlocked.Increment(ref torn);
            }
        });

        await Task.WhenAll(writer, reader);

        Assert.Equal(0, torn);
    }
}
