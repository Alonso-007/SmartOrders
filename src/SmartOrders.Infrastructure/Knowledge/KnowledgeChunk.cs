namespace SmartOrders.Infrastructure.Knowledge;

public sealed record KnowledgeChunk(
    string Id,
    string Source,
    string Title,
    string Section,
    string UpdatedAt,
    string Content,
    float[] Vector
)
{
    // Title and section go into the text so the embedding knows which subject the rule belongs to.
    public string Text => $"{Title} - {Section}\n{Content}";
}
