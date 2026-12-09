using MDMS.Domain;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Tests;

public sealed class PaymentModelTests
{
    [Fact]
    public void PaymentTransactions_AllowOnlyOneSuccessfulPaymentPerBill()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=mdms_model_test;Username=unused;Password=unused")
            .Options;

        using var db = new ApplicationDbContext(options);

        var payment = db.Model.FindEntityType(typeof(PaymentTransaction));
        Assert.NotNull(payment);

        var successfulPaymentIndex = Assert.Single(payment.GetIndexes(), index =>
            index.Properties.Count == 1 &&
            index.Properties[0].Name == nameof(PaymentTransaction.BillId) &&
            index.GetFilter() == "\"Status\" = 'Succeeded'");

        Assert.True(successfulPaymentIndex.IsUnique);
    }
}
