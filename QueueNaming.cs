namespace DStreamOutAsb;

/// <summary>
/// Convention-based queue naming — derives queue names from source context + table name.
/// Pattern: {host}-{database}-{table} in kebab-case.
/// e.g. "prodsql01", "OrdersDB", "dbo.OrderItems" -> "prodsql01-ordersdb-order-items"
/// </summary>
public static class QueueNaming
{
    /// <summary>
    /// Build a queue name from host, database, and table name.
    /// </summary>
    public static string FromTable(string host, string database, string tableName)
    {
        var table = StripSchema(tableName);
        var parts = new[] { Sanitize(host), Sanitize(database), Sanitize(table) }
            .Where(p => !string.IsNullOrEmpty(p));
        return string.Join("-", parts);
    }

    /// <summary>
    /// Build all queue names from config.
    /// </summary>
    public static string[] AllFromConfig(ServiceBusConfig config)
    {
        return config.Tables
            .Select(t => FromTable(config.SourceHost, config.SourceDatabase, t))
            .ToArray();
    }

    /// <summary>
    /// Resolve queue name from a CDC envelope's metadata at runtime.
    /// </summary>
    public static string? FromMetadata(IReadOnlyDictionary<string, object?> metadata, ServiceBusConfig config)
    {
        var tableName = ExtractTableName(metadata);
        if (tableName is null) return null;
        return FromTable(config.SourceHost, config.SourceDatabase, tableName);
    }

    private static string? ExtractTableName(IReadOnlyDictionary<string, object?> metadata)
    {
        // MSSQL ingester uses "TableName"
        if (metadata.TryGetValue("TableName", out var tableName) && tableName is not null)
            return tableName.ToString();

        // Generic fallback
        if (metadata.TryGetValue("table", out var table) && table is not null)
            return table.ToString();

        return null;
    }

    /// <summary>
    /// Strip schema prefix: "dbo.Persons" -> "Persons"
    /// </summary>
    private static string StripSchema(string tableName)
    {
        var dotIndex = tableName.LastIndexOf('.');
        return dotIndex >= 0 ? tableName[(dotIndex + 1)..] : tableName;
    }

    /// <summary>
    /// Sanitize a name segment: PascalCase to kebab-case, lowercase, strip invalid chars.
    /// Service Bus queue names allow: letters, digits, hyphens, underscores, periods, forward slashes.
    /// </summary>
    private static string Sanitize(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;

        // PascalCase -> kebab-case
        var chars = new List<char>();
        for (int i = 0; i < value.Length; i++)
        {
            if (char.IsUpper(value[i]) && i > 0 && !char.IsUpper(value[i - 1]))
                chars.Add('-');
            chars.Add(value[i]);
        }

        return new string(chars.ToArray()).ToLowerInvariant();
    }
}
