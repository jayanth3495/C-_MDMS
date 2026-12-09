using MDMS.Web.ViewModels;

namespace MDMS.Tests;

public sealed class UserBillPaymentEligibilityTests
{
    [Theory]
    [InlineData("Unpaid", true)]
    [InlineData("Pending", true)]
    [InlineData("Overdue", true)]
    [InlineData("Paid", false)]
    public void CanPay_MatchesEligibleBillStatuses(string status, bool expected)
    {
        var model = new UserBillDetailsViewModel { Status = status };

        Assert.Equal(expected, model.CanPay);
    }
}
