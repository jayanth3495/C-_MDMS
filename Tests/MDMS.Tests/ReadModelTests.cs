using MDMS.Application;
using MDMS.Domain;

namespace MDMS.Tests;

public sealed class ReadModelTests
{
    [Fact]
    public void PageResponse_PreservesPagingValues()
    {
        var response = new PageResponse<BillResponse>(
            [],
            2,
            25,
            50);

        Assert.Equal(2, response.Page);
        Assert.Equal(25, response.PageSize);
        Assert.Equal(50, response.TotalCount);
        Assert.Empty(response.Items);
    }

    [Fact]
    public void BillStatus_ContainsRequiredPhaseOneStates()
    {
        Assert.True(Enum.IsDefined(BillStatus.Paid));
        Assert.True(Enum.IsDefined(BillStatus.Pending));
        Assert.True(Enum.IsDefined(BillStatus.Overdue));
        Assert.True(Enum.IsDefined(BillStatus.Unpaid));
    }
}
