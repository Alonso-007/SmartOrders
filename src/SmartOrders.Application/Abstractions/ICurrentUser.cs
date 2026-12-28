namespace SmartOrders.Application.Abstractions;

public interface ICurrentUser
{
    string UserId {get;}
    bool IsAuthenticated {get;}
    bool HasPermission(string permission);
}
