using MDMS.Application;
using MDMS.Domain;

namespace MDMS.Tests;

public sealed class Phase3Tests
{
    [Fact]
    public void FixedTariffCalculationUsesClosingMinusOpening()
    {
        var consumption = Phase3Calculations.CalculateConsumption(1250m, 1400m);
        var amount = Phase3Calculations.CalculateFixedTariffAmount(consumption, 5m);
        Assert.Equal(150m, consumption);
        Assert.Equal(750m, amount);
    }

    [Fact]
    public void ReverseReadingIsRejected()
    {
        Assert.Throws<ArgumentException>(() => Phase3Calculations.CalculateConsumption(1400m, 1250m));
    }

    [Theory]
    [InlineData(201, 200, true)]
    [InlineData(200, 200, false)]
    [InlineData(199, 200, false)]
    public void ThresholdIsStrictlyGreater(decimal consumption, decimal threshold, bool expected)
    {
        Assert.Equal(expected, Phase3Calculations.IsHighConsumption(consumption, threshold));
    }

    [Fact]
    public void BulkCommandTypesAreLimitedToPhase3Types()
    {
        Assert.True(Enum.IsDefined(MeterCommandType.PingMeter));
        Assert.True(Enum.IsDefined(MeterCommandType.RequestLatestReading));
        Assert.False(Enum.IsDefined((MeterCommandType)999));
    }

    [Fact]
    public void CommandLifecycleIncludesRequiredStates()
    {
        Assert.True(Enum.IsDefined(MeterCommandStatus.Pending));
        Assert.True(Enum.IsDefined(MeterCommandStatus.Queued));
        Assert.True(Enum.IsDefined(MeterCommandStatus.Processing));
        Assert.True(Enum.IsDefined(MeterCommandStatus.Succeeded));
        Assert.True(Enum.IsDefined(MeterCommandStatus.Failed));
    }
}
