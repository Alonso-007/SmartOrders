using SmartOrders.Application.Orders;
using SmartOrders.Infrastructure.AI;

namespace SmartOrders.UnitTests;

public class OrderReadToolsTests
{
    [Theory]
    [InlineData("test customer", 1)]
    [InlineData("Customer", 1)]
    [InlineData("outro", 0)]
    [InlineData(" ", 0)]
    public async Task FindOrdersByName_ShouldMatchIgnoringCase(string name, int expected)
    {
        var repository = new FakeOrderRepository(OrderFixture.CreateProcessing());
        var tools = new OrderReadTools(new OrderQueryService(repository), repository);

        var orders = await tools.FindOrdersByName(name, CancellationToken.None);

        Assert.Equal(expected, orders.Count);
    }
}
