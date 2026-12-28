using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol;
using SmartOrders.Infrastructure.AI;
using SmartOrders.ShippingMcp;

namespace SmartOrders.UnitTests;

public class ShippingMcpTests
{
    private readonly ShippingTools _tools = new(new FixedClock());

    [Theory]
    [InlineData("standard", "standard", 6)]
    [InlineData("express", "express", 3)]
    [InlineData("Expressa", "express", 3)]
    public void CalculateDeliveryEstimate_ShouldAddDaysOfThePriority(string priority, string expectedPriority, int expectedDay)
    {
        var estimate = _tools.CalculateDeliveryEstimate("01001-000", priority);

        Assert.Equal(new DateOnly(2026, 1, expectedDay), estimate.EstimatedDate);
        Assert.Equal(expectedPriority, estimate.Priority);
    }

    [Theory]
    [InlineData("123", "express")]
    [InlineData("01001-000", "urgente")]
    public void CalculateDeliveryEstimate_ShouldRejectInvalidInput(string postalCode, string priority)
    {
        Assert.Throws<McpException>(() => _tools.CalculateDeliveryEstimate(postalCode, priority));
    }

    [Fact]
    public void SelectAllowed_ShouldHideToolsThatWereNotApproved()
    {
        AITool[] published =
        [
            AIFunctionFactory.Create(() => "", name: "calculate_delivery_estimate"),
            AIFunctionFactory.Create(() => "", name: "cancel_shipment")
        ];

        var tool = Assert.Single(ShippingMcpClient.SelectAllowed(published));

        Assert.Equal("calculate_delivery_estimate", tool.Name);
    }

    [Fact]
    public async Task GetToolsAsync_ShouldReturnNoTools_WhenServerIsOffline()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["SHIPPING_MCP_URL"] = "http://127.0.0.1:1" })
            .Build();
        await using var client = new ShippingMcpClient(configuration, NullLogger<ShippingMcpClient>.Instance);

        Assert.Empty(await client.GetToolsAsync(CancellationToken.None));
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    }
}
