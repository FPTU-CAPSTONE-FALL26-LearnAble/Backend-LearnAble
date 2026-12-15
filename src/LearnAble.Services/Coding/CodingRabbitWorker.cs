using System.Text.Json;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace LearnAble.BE.Services.Coding;

public sealed record CodingStepMessage(int SchemaVersion, Guid SubmissionId, long StepVersion);

public sealed class CodingRabbitWorker(IServiceScopeFactory scopes, IOptions<AccountImportMessagingOptions> connectionSettings,
    ILogger<CodingRabbitWorker> logger) : BackgroundService
{
    private const string Exchange = "learnable.coding";
    private const string Queue = "learnable.coding.process";
    private const string DeadQueue = "learnable.coding.dead";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await RunAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                logger.LogWarning("Coding broker connection deferred ({ErrorType}); jobs remain persisted.", error.GetType().Name);
                try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            }
        }
    }

    private async Task RunAsync(CancellationToken ct)
    {
        var options = connectionSettings.Value;
        var factory = new ConnectionFactory
        {
            HostName = options.Host, Port = options.Port, UserName = options.Username, Password = options.Password,
            VirtualHost = options.VirtualHost, AutomaticRecoveryEnabled = false,
            Ssl = new SslOption { Enabled = options.UseTls, ServerName = options.Host }
        };
        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var publisher = await connection.CreateChannelAsync(new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
        await publisher.ExchangeDeclareAsync(Exchange, ExchangeType.Direct, durable: true, cancellationToken: ct);
        await publisher.QueueDeclareAsync(DeadQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await publisher.QueueBindAsync(DeadQueue, Exchange, "dead", cancellationToken: ct);
        await publisher.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-dead-letter-exchange"] = Exchange, ["x-dead-letter-routing-key"] = "dead" }, cancellationToken: ct);
        await publisher.QueueBindAsync(Queue, Exchange, "process", cancellationToken: ct);
        await channel.BasicQosAsync(0, 1, false, ct);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            CodingStepMessage? message;
            try { message = JsonSerializer.Deserialize<CodingStepMessage>(delivery.Body.Span); }
            catch (JsonException) { message = null; }
            if (message is null || message.SchemaVersion != 1 || message.SubmissionId == Guid.Empty || message.StepVersion <= 0)
            {
                await channel.BasicRejectAsync(delivery.DeliveryTag, false, ct);
                return;
            }
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<CodingProcessor>().StepAsync(message.SubmissionId, message.StepVersion, ct);
                await channel.BasicAckAsync(delivery.DeliveryTag, false, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception error)
            {
                logger.LogWarning("Coding delivery {SubmissionId} deferred ({ErrorType}).", message.SubmissionId, error.GetType().Name);
                await channel.CloseAsync(ct);
            }
        };
        await channel.BasicConsumeAsync(Queue, false, consumer, ct);
        while (connection.IsOpen && channel.IsOpen && !ct.IsCancellationRequested)
        {
            await using var scope = scopes.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ICodingWorkerRepository>();
            foreach (var dispatch in await repository.DispatchesAsync(DateTimeOffset.UtcNow, ct))
            {
                var properties = new BasicProperties { Persistent = true, MessageId = dispatch.MessageId.ToString(), ContentType = "application/json" };
                var message = new CodingStepMessage(1, dispatch.SubmissionId, dispatch.StepVersion);
                await publisher.BasicPublishAsync(Exchange, dispatch.DeadLetter ? "dead" : "process", true, properties, JsonSerializer.SerializeToUtf8Bytes(message), ct);
                await repository.MarkPublishedAsync(dispatch.MessageId, DateTimeOffset.UtcNow, ct);
            }
            await Task.Delay(TimeSpan.FromSeconds(1), ct);
        }
    }
}
