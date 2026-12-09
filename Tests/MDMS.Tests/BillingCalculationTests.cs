using MDMS.Application;

namespace MDMS.Tests;

public sealed class BillingCalculationTests
{
    [Fact]
    public void Calculate_UsesFixedRateAndRoundsAmountToCurrencyPrecision()
    {
        var result = FixedRateBillCalculator.Calculate(1250m, 1400m, 5m);

        Assert.Equal(150m, result.ConsumptionKwh);
        Assert.Equal(750m, result.Amount);
    }

    [Fact]
    public void Calculate_RoundsConsumptionAndAmountToTwoDecimalPlaces()
    {
        var result = FixedRateBillCalculator.Calculate(10m, 11.337m, 1.5m);

        Assert.Equal(1.34m, result.ConsumptionKwh);
        Assert.Equal(2.01m, result.Amount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_RejectsNonPositiveTariff(decimal tariff)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => FixedRateBillCalculator.Calculate(10m, 11m, tariff));
    }

    [Fact]
    public void Calculate_RejectsClosingReadingBelowOpeningReading()
    {
        Assert.Throws<ArgumentException>(
            () => FixedRateBillCalculator.Calculate(11m, 10m, 5m));
    }

    [Fact]
    public void Calculate_ReportsMissingOpeningReading()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => FixedRateBillCalculator.Calculate(null, 11m, 5m));

        Assert.Contains("opening", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Calculate_ReportsMissingClosingReading()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => FixedRateBillCalculator.Calculate(10m, null, 5m));

        Assert.Contains("closing", error.Message, StringComparison.OrdinalIgnoreCase);
    }
}
