using System.Collections.Concurrent;
using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Katasec.DStream.Abstractions;
using Katasec.DStream.SDK.Core;

namespace DStreamOutAsb;

/// <summary>
/// Data processing — routes CDC envelopes to convention-named Service Bus queues.
/// Queue names derived from config (host + database) + envelope metadata (table name).
/// </summary>
public partial class ServiceBusProvider
{
    private ServiceBusClient? _client;
    private readonly ConcurrentDictionary<string, ServiceBusSender> _senders = new();

    public async Task WriteAsync(IEnumerable<Envelope> batch, IPluginContext ctx, CancellationToken ct)
    {
        _client ??= new ServiceBusClient(Config.ConnectionString);

        foreach (var envelope in batch)
        {
            if (ct.IsCancellationRequested) break;

            var queueName = QueueNaming.FromMetadata(envelope.Meta, Config);
            if (queueName is null)
            {
                await Console.Error.WriteLineAsync("[AsbProvider] Envelope has no table metadata, skipping");
                continue;
            }

            var sender = _senders.GetOrAdd(queueName, name => _client.CreateSender(name));

            var json = JsonSerializer.Serialize(new { envelope.Payload, envelope.Meta });
            var message = new ServiceBusMessage(json)
            {
                ContentType = "application/json"
            };

            await sender.SendMessageAsync(message, ct);
            await Console.Error.WriteLineAsync($"[AsbProvider] Sent to queue '{queueName}': {json[..Math.Min(json.Length, 120)]}");
        }
    }
}
