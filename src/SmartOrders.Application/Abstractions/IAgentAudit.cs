using System;

namespace SmartOrders.Application.Abstractions;

public interface IAgentAudit
{
    Task WriteAsync(AgentAuditEntry entry, CancellationToken ct);
}

public sealed record AgentAuditEntry(
    string UserId,
    string ToolName,
    string OperationId,
    bool Sucess,
    DateTimeOffset OccurredAt
);
