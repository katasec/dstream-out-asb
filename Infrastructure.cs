using Katasec.DStream.Abstractions;
using Katasec.DStream.SDK.Core;
using Pulumi;
using Pulumi.Automation;
using Pulumi.AzureNative.ServiceBus;

namespace DStreamOutAsb;

/// <summary>
/// Infrastructure lifecycle — uses Pulumi Automation API to manage Service Bus queues.
/// Queue names are convention-based: {host}-{database}-{table} derived from config.
/// </summary>
public partial class ServiceBusProvider : InfrastructureProviderBase<ServiceBusConfig>, IOutputProvider, IValidatable
{
    private const string ProjectName = "dstream-out-asb";

    public Task<string?> ValidateAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(Config.ConnectionString))
            return Task.FromResult<string?>("connectionString is required");
        if (string.IsNullOrWhiteSpace(Config.Namespace))
            return Task.FromResult<string?>("namespace is required");
        if (string.IsNullOrWhiteSpace(Config.ResourceGroup))
            return Task.FromResult<string?>("resourceGroup is required");

        return Task.FromResult<string?>(null);
    }

    protected override async Task<string[]> OnInitializeInfrastructureAsync(CancellationToken ct)
    {
        var queueNames = QueueNaming.AllFromConfig(Config);
        await Console.Error.WriteLineAsync($"[AsbProvider] Creating {queueNames.Length} queues in {Config.ResourceGroup}/{Config.Namespace}: {string.Join(", ", queueNames)}");

        var stack = await GetOrCreateStack(queueNames);
        var result = await stack.UpAsync(new UpOptions { OnStandardOutput = msg => Console.Error.WriteLine($"[Pulumi] {msg}") });

        var resources = result.Summary.ResourceChanges?
            .Where(kv => kv.Value > 0)
            .Select(kv => $"{kv.Key}: {kv.Value}")
            .ToArray() ?? [];

        await Console.Error.WriteLineAsync($"[AsbProvider] Infrastructure initialized: {result.Summary.Result}");
        return [.. queueNames.Select(q => $"queue:{q}"), .. resources];
    }

    protected override async Task<string[]> OnDestroyInfrastructureAsync(CancellationToken ct)
    {
        var queueNames = QueueNaming.AllFromConfig(Config);
        await Console.Error.WriteLineAsync($"[AsbProvider] Destroying queues: {string.Join(", ", queueNames)}");

        var stack = await GetOrCreateStack(queueNames);
        await stack.DestroyAsync(new DestroyOptions { OnStandardOutput = msg => Console.Error.WriteLine($"[Pulumi] {msg}") });

        await Console.Error.WriteLineAsync($"[AsbProvider] Infrastructure destroyed.");
        return queueNames.Select(q => $"destroyed:{q}").ToArray();
    }

    protected override async Task<(string[] resources, Dictionary<string, object?>? metadata)> OnGetInfrastructureStatusAsync(CancellationToken ct)
    {
        var queueNames = QueueNaming.AllFromConfig(Config);
        await Console.Error.WriteLineAsync($"[AsbProvider] Checking status for {queueNames.Length} queues...");

        var stack = await GetOrCreateStack(queueNames);
        var result = await stack.PreviewAsync(new PreviewOptions { OnStandardOutput = _ => { } });

        var metadata = new Dictionary<string, object?>
        {
            ["resource_group"] = Config.ResourceGroup,
            ["namespace"] = Config.Namespace,
            ["source_host"] = Config.SourceHost,
            ["source_database"] = Config.SourceDatabase,
            ["queues"] = queueNames,
            ["summary"] = result.ChangeSummary
        };

        return (queueNames.Select(q => $"queue:{q}").ToArray(), metadata);
    }

    protected override async Task<(string[] resources, Dictionary<string, object?>? changes)> OnPlanInfrastructureChangesAsync(CancellationToken ct)
    {
        var queueNames = QueueNaming.AllFromConfig(Config);
        await Console.Error.WriteLineAsync($"[AsbProvider] Planning for queues: {string.Join(", ", queueNames)}");

        var stack = await GetOrCreateStack(queueNames);
        var result = await stack.PreviewAsync(new PreviewOptions { OnStandardOutput = msg => Console.Error.WriteLine($"[Pulumi] {msg}") });

        var resources = result.ChangeSummary?
            .Where(kv => kv.Value > 0)
            .Select(kv => $"{kv.Key}: {kv.Value}")
            .ToArray() ?? [];

        var changes = new Dictionary<string, object?>
        {
            ["queues_to_create"] = queueNames,
            ["summary"] = result.ChangeSummary
        };

        return (resources, changes);
    }

    private async Task<WorkspaceStack> GetOrCreateStack(string[] queueNames)
    {
        var resourceGroup = Config.ResourceGroup;
        var namespaceName = Config.Namespace;

        var program = PulumiFn.Create(() =>
        {
            foreach (var queueName in queueNames)
            {
                _ = new Queue(queueName, new QueueArgs
                {
                    ResourceGroupName = resourceGroup,
                    NamespaceName = namespaceName,
                    QueueName = queueName,
                    // Sensible defaults for CDC workloads
                    MaxSizeInMegabytes = 1024,
                    DefaultMessageTimeToLive = "P14D",    // 14 days
                    LockDuration = "PT1M",                // 1 minute
                    MaxDeliveryCount = 10,
                    EnablePartitioning = false,
                    DeadLetteringOnMessageExpiration = true,
                });
            }
        });

        var stackName = $"{namespaceName}";
        var stackArgs = new InlineProgramArgs(ProjectName, stackName, program);
        var stack = await LocalWorkspace.CreateOrSelectStackAsync(stackArgs);

        await stack.SetConfigAsync("azure-native:location", new ConfigValue("uaenorth"));

        return stack;
    }
}
