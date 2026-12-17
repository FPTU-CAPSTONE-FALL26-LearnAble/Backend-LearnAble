using System.Text.Json;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace LearnAble.BE.Services.Implementations;

public sealed record ResultReleaseMessage(int SchemaVersion, Guid DeliveryId, int Attempt);

public sealed class ResultReleaseWorker(IServiceScopeFactory scopes, IOptions<ResultReleaseMessagingOptions> settings,
    IOptions<AccountImportMessagingOptions> broker, ILogger<ResultReleaseWorker> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.WhenAll(
        RunChannelAsync("Email", stoppingToken), RunChannelAsync("Notification", stoppingToken));

    private async Task RunChannelAsync(string kind, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (settings.Value.Provider == "RabbitMq") await RunRabbitAsync(kind, ct);
                else
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var repository = scope.ServiceProvider.GetRequiredService<IResultReleaseWorkerRepository>();
                    foreach (var delivery in await repository.DueAsync(kind, DateTimeOffset.UtcNow, false, ct))
                        await ProcessAsync(delivery.DeliveryId, delivery.Attempts, ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                logger.LogWarning("Result {Channel} delivery deferred ({ErrorType}).", kind, error.GetType().Name);
            }
            try { await Task.Delay(TimeSpan.FromSeconds(5), ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
        }
    }

    private async Task ProcessAsync(Guid id, int attempt, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ResultReleaseProcessor>().ProcessAsync(id, attempt, ct);
    }

    private async Task RunRabbitAsync(string kind, CancellationToken ct)
    {
        const string exchange = "learnable.results";
        var queue = "learnable.results." + kind.ToLowerInvariant();
        var dead = queue + ".dead";
        var options = broker.Value;
        var factory = new ConnectionFactory
        {
            HostName = options.Host, Port = options.Port, UserName = options.Username, Password = options.Password,
            VirtualHost = options.VirtualHost, AutomaticRecoveryEnabled = false,
            Ssl = new SslOption { Enabled = options.UseTls, ServerName = options.Host }
        };
        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var publisher = await connection.CreateChannelAsync(new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
        await using var consumerChannel = await connection.CreateChannelAsync(cancellationToken: ct);
        await publisher.ExchangeDeclareAsync(exchange, ExchangeType.Direct, durable: true, cancellationToken: ct);
        await publisher.QueueDeclareAsync(dead, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await publisher.QueueBindAsync(dead, exchange, dead, cancellationToken: ct);
        await publisher.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-dead-letter-exchange"] = exchange, ["x-dead-letter-routing-key"] = dead }, cancellationToken: ct);
        await publisher.QueueBindAsync(queue, exchange, queue, cancellationToken: ct);
        await consumerChannel.BasicQosAsync(0, 1, false, ct);
        var consumer = new AsyncEventingBasicConsumer(consumerChannel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            ResultReleaseMessage? message;
            try { message = JsonSerializer.Deserialize<ResultReleaseMessage>(delivery.Body.Span); }
            catch (JsonException) { message = null; }
            if (message is null || message.SchemaVersion != 1 || message.DeliveryId == Guid.Empty || message.Attempt < 0)
            {
                await consumerChannel.BasicRejectAsync(delivery.DeliveryTag, false, ct);
                return;
            }
            try
            {
                await ProcessAsync(message.DeliveryId, message.Attempt, ct);
                await consumerChannel.BasicAckAsync(delivery.DeliveryTag, false, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception error)
            {
                logger.LogWarning("Result delivery {DeliveryId} deferred ({ErrorType}).", message.DeliveryId, error.GetType().Name);
                await consumerChannel.CloseAsync(ct);
            }
        };
        await consumerChannel.BasicConsumeAsync(queue, false, consumer, ct);
        while (connection.IsOpen && consumerChannel.IsOpen && !ct.IsCancellationRequested)
        {
            await using var scope = scopes.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IResultReleaseWorkerRepository>();
            foreach (var delivery in await repository.DueAsync(kind, DateTimeOffset.UtcNow, true, ct))
            {
                var properties = new BasicProperties { Persistent = true, MessageId = $"{delivery.DeliveryId:N}-{delivery.Attempts}", ContentType = "application/json" };
                var body = JsonSerializer.SerializeToUtf8Bytes(new ResultReleaseMessage(1, delivery.DeliveryId, delivery.Attempts));
                await publisher.BasicPublishAsync(exchange, delivery.Status == "Failed" ? dead : queue, true, properties, body, ct);
                await repository.MarkPublishedAsync(delivery.DeliveryId, delivery.Attempts, DateTimeOffset.UtcNow, ct);
            }
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
        }
    }
}
