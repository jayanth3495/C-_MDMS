using MDMS.Domain;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Tests;

public sealed class BillingModelTests
{
    [Fact]
    public void Bills_HaveUniqueMeterAndPeriodIndex()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=mdms_model_test;Username=unused;Password=unused")
            .Options;
        using var db = new ApplicationDbContext(options);

        var bill = db.Model.FindEntityType(typeof(Bill));
        Assert.NotNull(bill);
        var index = Assert.Single(bill.GetIndexes(), candidate =>
            candidate.Properties.Select(property => property.Name).SequenceEqual(
                [nameof(Bill.MeterId), nameof(Bill.PeriodStart), nameof(Bill.PeriodEnd)]));

        Assert.True(index.IsUnique);
    }
}
