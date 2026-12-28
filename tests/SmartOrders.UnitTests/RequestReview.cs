using SmartOrders.Application.Abstractions;
using SmartOrders.Application.Orders;
using SmartOrders.Domain.Orders;
using SmartOrders.Infrastructure.AI;

namespace SmartOrders.UnitTests;

public class RequestReview
{
    [Fact]
    public void RequestReview_ShouldChangeStatus()
    {
        var order = OrderFixture.CreateProcessing();

        order.RequestReview("Delivery deadline exceeded");

        Assert.Equal(OrderStatus.UnderReview, order.Status);
    }

    [Fact]
    public async Task RequestReview_ShouldDenied_WhenUserHasNoPermission()
    {
        var currentUser = new FakeCurrentUser(permissions: []);
        var tools = CreateTools(currentUser);

        var result = await tools.RequestOrderReview(Guid.NewGuid(), "Atrasado", CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("proibido", result.Code);
    }

    [Fact]
    public async Task RequestReview_ShouldDenied_WhenUserCanOnlyReadOrders()
    {
        var order = OrderFixture.CreateProcessing();
        var currentUser = new FakeCurrentUser(Permissions.ReadOrders);
        var tools = CreateTools(currentUser, order);

        var result = await tools.RequestOrderReview(order.Id, "Atrasado", CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("proibido", result.Code);
        Assert.Equal(OrderStatus.Processing, order.Status);
    }

    [Fact]
    public async Task RequestReview_ShouldSucceed_WhenUserHasReviewPermission()
    {
        var order = OrderFixture.CreateProcessing();
        var currentUser = new FakeCurrentUser(Permissions.ReviewOrders);
        var tools = CreateTools(currentUser, order);

        var result = await tools.RequestOrderReview(order.Id, "Atrasado", CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("revisao_solicitada", result.Code);
        Assert.Equal(OrderStatus.UnderReview, order.Status);
        Assert.Equal("Atrasado", order.ReviewReason);
    }

    private static SecureOrderActionTools CreateTools(ICurrentUser currentUser, params Order[] orders) =>
        new(new OrderCommandService(new FakeOrderRepository(orders)), currentUser);
}
