using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Tests;

public sealed class HighConsumptionAlertTests
{
    [Theory]
    [InlineData(100, 360, 200, 260, true)]
    [InlineData(100, 300, 200, 200, false)]
    [InlineData(100, 245, 200, 145, false)]
    public void Calculate_AlertsOnlyWhenConsumptionStrictlyExceedsThreshold(
        int opening,
        int closing,
        int threshold,
        int expectedConsumption,
        bool expectedAlert)
    {
        var result = HighConsumptionCalculator.Calculate(opening, closing, threshold);

        Assert.Equal((decimal)expectedConsumption, result.ConsumptionKwh);
        Assert.Equal(expectedAlert, result.ExceedsThreshold);
    }

    [Theory]
    [InlineData(null, 250)]
    [InlineData(100, null)]
    [InlineData(null, null)]
    public void Calculate_MissingReadingsDoNotProduceConsumptionOrAlert(int? opening, int? closing)
    {
        var result = HighConsumptionCalculator.Calculate(opening, closing, 200m);

        Assert.Null(result.ConsumptionKwh);
        Assert.False(result.ExceedsThreshold);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_RejectsNonPositiveThreshold(int threshold)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HighConsumptionCalculator.Calculate(10m, 20m, threshold));
    }

    [Fact]
    public void Calculate_RejectsClosingReadingBelowOpeningReading()
    {
        Assert.Throws<ArgumentException>(() => HighConsumptionCalculator.Calculate(20m, 10m, 5m));
    }

    [Fact]
    public void Alerts_HaveFilteredUniqueMeterAndPeriodIndexForHighConsumptionOnly()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=mdms_model_test;Username=unused;Password=unused")
            .Options;
        using var db = new ApplicationDbContext(options);

        var alert = db.Model.FindEntityType(typeof(Alert));
        Assert.NotNull(alert);
        var index = Assert.Single(alert.GetIndexes(), candidate =>
            candidate.Properties.Select(property => property.Name).SequenceEqual(
                [nameof(Alert.MeterId), nameof(Alert.PeriodStart), nameof(Alert.PeriodEnd)]) &&
            candidate.GetDatabaseName() == "IX_Alerts_HighConsumption_Meter_Period");

        Assert.True(index.IsUnique);
        Assert.Equal(
            "\"Type\" = 'HighConsumption' AND \"MeterId\" IS NOT NULL AND \"PeriodStart\" IS NOT NULL AND \"PeriodEnd\" IS NOT NULL",
            index.GetFilter());
    }
}
