using System.Text.Json;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace LearnAble.BE.Services.Implementations;

public sealed record AccountImportMessage(int SchemaVersion, Guid BatchId);

public sealed class AccountImportRabbitWorker(IServiceScopeFactory scopes, IOptions<AccountImportMessagingOptions> settings,
    ILogger<AccountImportRabbitWorker> logger) : BackgroundService
{
    private const string Exchange = "learnable.account-import";
    private const string Queue = "learnable.account-import.process";
    private const string DeadQueue = "learnable.account-import.dead";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.Value.UsesRabbitMq) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await RunAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                logger.LogWarning("Account import broker unavailable ({ErrorType}); jobs remain in PostgreSQL.", error.GetType().Name);
                try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            }
        }
    }

    private async Task RunAsync(CancellationToken ct)
    {
        var options = settings.Value;
        var factory = new ConnectionFactory
        {
            HostName = options.Host, Port = options.Port, UserName = options.Username, Password = options.Password,
            VirtualHost = options.VirtualHost, AutomaticRecoveryEnabled = false,
            Ssl = new SslOption { Enabled = options.UseTls, ServerName = options.Host }
        };
        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var publisher = await connection.CreateChannelAsync(new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
        await using var consumerChannel = await connection.CreateChannelAsync(cancellationToken: ct);
        await publisher.ExchangeDeclareAsync(Exchange, ExchangeType.Direct, durable: true, cancellationToken: ct);
        await publisher.QueueDeclareAsync(DeadQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await publisher.QueueBindAsync(DeadQueue, Exchange, "dead", cancellationToken: ct);
        await publisher.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-dead-letter-exchange"] = Exchange, ["x-dead-letter-routing-key"] = "dead" }, cancellationToken: ct);
        await publisher.QueueBindAsync(Queue, Exchange, "process", cancellationToken: ct);
        await consumerChannel.BasicQosAsync(0, 1, false, ct);
        var consumer = new AsyncEventingBasicConsumer(consumerChannel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            AccountImportMessage? message;
            try { message = JsonSerializer.Deserialize<AccountImportMessage>(delivery.Body.Span); }
            catch (JsonException) { message = null; }
            if (message is null || message.SchemaVersion != 1 || message.BatchId == Guid.Empty)
            {
                await consumerChannel.BasicRejectAsync(delivery.DeliveryTag, false, ct);
                return;
            }
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IAccountImportProcessor>().ProcessBatchAsync(message.BatchId, ct);
                await consumerChannel.BasicAckAsync(delivery.DeliveryTag, false, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception error)
            {
                logger.LogWarning("Import delivery {BatchId} deferred ({ErrorType}).", message.BatchId, error.GetType().Name);
                // Avoid a requeue loop while PostgreSQL is unavailable. Closing the channel requeues the delivery.
                await consumerChannel.CloseAsync(ct);
            }
        };
        await consumerChannel.BasicConsumeAsync(Queue, false, consumer, ct);
        while (connection.IsOpen && consumerChannel.IsOpen && !ct.IsCancellationRequested)
        {
            await using var scope = scopes.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IAccountImportRepository>();
            foreach (var dispatch in await repository.DispatchesAsync(DateTimeOffset.UtcNow, ct))
            {
                var properties = new BasicProperties { Persistent = true, MessageId = dispatch.MessageId.ToString(), ContentType = "application/json" };
                await publisher.BasicPublishAsync(Exchange, dispatch.DeadLetter ? "dead" : "process", true, properties,
                    JsonSerializer.SerializeToUtf8Bytes(new AccountImportMessage(1, dispatch.BatchId)), ct);
                await repository.MarkPublishedAsync(dispatch.MessageId, dispatch.Attempts, DateTimeOffset.UtcNow, ct);
            }
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
        }
    }
}
