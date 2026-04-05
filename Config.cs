namespace DStreamOutAsb;

public class ServiceBusConfig
{
    /// <summary>
    /// Azure Service Bus connection string (for data plane — sending messages)
    /// </summary>
    public string ConnectionString { get; set; } = "";

    /// <summary>
    /// Azure resource group name (for infra lifecycle — Pulumi manages queues here)
    /// </summary>
    public string ResourceGroup { get; set; } = "";

    /// <summary>
    /// Azure Service Bus namespace name (e.g. "sb-dstream-dev")
    /// </summary>
    public string Namespace { get; set; } = "";

    /// <summary>
    /// Source hostname/server name — used in queue naming to avoid collisions
    /// across environments. e.g. "prodsql01" or "localhost"
    /// </summary>
    public string SourceHost { get; set; } = "";

    /// <summary>
    /// Source database name — used in queue naming to avoid collisions
    /// across databases on the same server. e.g. "TestDB", "OrdersDB"
    /// </summary>
    public string SourceDatabase { get; set; } = "";

    /// <summary>
    /// Tables to create queues for. Convention-based naming:
    /// queue = "{source_host}-{source_database}-{table}" (kebab-case, schema stripped)
    /// e.g. ["dbo.Cars", "dbo.Persons"] with host=localhost, db=TestDB
    ///   -> queues: "localhost-testdb-cars", "localhost-testdb-persons"
    /// </summary>
    public string[] Tables { get; set; } = [];
}
