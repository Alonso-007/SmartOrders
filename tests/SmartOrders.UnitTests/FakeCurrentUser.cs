using SmartOrders.Application.Abstractions;

namespace SmartOrders.UnitTests;

internal sealed class FakeCurrentUser(params string[] permissions) : ICurrentUser
{
    public string UserId => "test-user";

    public bool IsAuthenticated => true;

    public bool HasPermission(string permission) => permissions.Contains(permission);
}
