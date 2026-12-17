using BakedWithLove.Api.Features.Authentication;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private sealed class InspectionClock : TimeProvider
    {
        private long ticks;
        internal TimeSpan AdvanceAfterRead { get; set; }
        internal TimeSpan Due { get; private set; }
        internal TimeSpan Period { get; private set; }
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp()
        {
            var now = ticks;
            ticks += AdvanceAfterRead.Ticks;
            AdvanceAfterRead = TimeSpan.Zero;
            return now;
        }

        internal void Advance(TimeSpan elapsed) => ticks += elapsed.Ticks;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Due = dueTime;
            Period = period;
            return base.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    [Fact]
    public async Task MonitorSchedulesFiveSecondsAndDeniesAtTenWithoutAnotherTick()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        var clock = new InspectionClock();
        using var monitor = new KeyRingAvailability(storage, clock, new DiagnosticLog());
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await monitor.StartAsync(timeout.Token);
        try
        {
            while (monitor.State == PrivateProtectionState.Unknown)
                await Task.Delay(10, timeout.Token);
            Assert.Equal(TimeSpan.FromSeconds(5), clock.Due);
            Assert.Equal(clock.Due, clock.Period);
            clock.Advance(TimeSpan.FromSeconds(5));
            Assert.Equal(PrivateProtectionState.Available, monitor.State);
            clock.Advance(TimeSpan.FromSeconds(5) - TimeSpan.FromTicks(1));
            Assert.Equal(PrivateProtectionState.Available, monitor.State);
            clock.Advance(TimeSpan.FromTicks(1));
            Assert.Equal(PrivateProtectionState.Unavailable, monitor.State);
        }
        finally
        {
            await monitor.StopAsync(CancellationToken.None);
        }
    }

    [Theory]
    [InlineData(9999, true)]
    [InlineData(10000, false)]
    [InlineData(15000, false)]
    public void SlowInspectionCannotExtendItsLease(int milliseconds, bool valid)
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        var clock = new InspectionClock { AdvanceAfterRead = TimeSpan.FromMilliseconds(milliseconds) };
        using var monitor = new KeyRingAvailability(storage, clock, new DiagnosticLog());
        monitor.Refresh();
        Assert.Equal(valid ? PrivateProtectionState.Available : PrivateProtectionState.Unavailable, monitor.State);
        clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(PrivateProtectionState.Unavailable, monitor.State);
        monitor.Refresh();
        Assert.Equal(PrivateProtectionState.Available, monitor.State);
        clock.Advance(TimeSpan.FromSeconds(5));
        using (storage.Keys.GetFiles("*.xml").Single().Open(FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            monitor.Refresh();
        Assert.Equal(PrivateProtectionState.Unavailable, monitor.State);
        clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(PrivateProtectionState.Unavailable, monitor.State);
        monitor.Refresh();
        Assert.Equal(PrivateProtectionState.Available, monitor.State);
    }
}
