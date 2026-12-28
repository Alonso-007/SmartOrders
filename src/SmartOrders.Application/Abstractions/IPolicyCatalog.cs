namespace SmartOrders.Application.Abstractions;

public interface IPolicyCatalog
{
    IReadOnlyList<PolicyDocumentDto> List();
}

public sealed record PolicyDocumentDto(
    string Source,
    string Title,
    string UpdatedAt,
    IReadOnlyList<PolicySectionDto> Sections
);

public sealed record PolicySectionDto(
    string Name,
    string Text
);
