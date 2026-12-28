namespace SmartOrders.Infrastructure.Knowledge;

// Chunking: each "## section" of a Markdown policy becomes one chunk. The vectors are filled in later.
public static class PolicyDocumentReader
{
    private const string UpdatedAtPrefix = "Atualizado em:";

    public static IReadOnlyList<KnowledgeChunk> ReadDirectory(string directory) =>
        Directory.GetFiles(directory, "*.md")
            .Order()
            .SelectMany(path => Parse(Path.GetFileName(path), File.ReadAllText(path)))
            .ToList();

    public static IReadOnlyList<KnowledgeChunk> Parse(string source, string markdown)
    {
        var parts = markdown.ReplaceLineEndings("\n").Split("\n## ");
        var header = parts[0].Split('\n');

        var title = header[0].TrimStart('#', ' ');
        var updatedAt = header
            .FirstOrDefault(x => x.StartsWith(UpdatedAtPrefix))?[UpdatedAtPrefix.Length..].Trim() ?? "sem data";

        return parts.Skip(1)
            .Select((part, index) =>
            {
                var lines = part.Split('\n', 2);
                var section = lines[0].Trim();
                var body = lines.Length > 1 ? lines[1].Trim() : string.Empty;

                return new KnowledgeChunk($"{source}#{index + 1}", source, title, section, updatedAt, body, []);
            })
            .ToList();
    }
}
