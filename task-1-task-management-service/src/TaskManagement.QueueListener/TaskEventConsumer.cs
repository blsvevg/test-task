using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using TaskManagement.Contracts;

namespace TaskManagement.QueueListener;

/// <summary>
/// Reads events from RabbitMQ for as long as the service runs, and connects again after an error.
/// </summary>
/// <remarks>
/// Events of one task must be handled in order. Therefore the queue has a single active consumer, and this consumer
/// takes one message at a time. Further instances of this service wait and take over if the active one stops.
/// </remarks>
/// <param name="processor">Processes messages.</param>
/// <param name="health">Receives the connection state.</param>
/// <param name="options">Connection settings.</param>
/// <param name="timeProvider">Clock.</param>
/// <param name="logger">Logger.</param>
internal sealed partial class TaskEventConsumer(
    TaskEventProcessor processor,
    ConsumerHealthCheck health,
    IOptions<RabbitMqOptions> options,
    TimeProvider timeProvider,
    ILogger<TaskEventConsumer> logger) : BackgroundService
{
    /// <summary>Protects against messages that crash the whole process again and again.</summary>
    private const int BrokerDeliveryLimit = 10;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeUntilDisconnectedAsync(stoppingToken);
                LogDisconnected(logger);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogConnectionFailed(logger, exception.GetType().Name, options.Value.ReconnectDelay);
            }
            finally
            {
                health.IsConsuming = false;
            }

            try
            {
                await Task.Delay(options.Value.ReconnectDelay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task ConsumeUntilDisconnectedAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        var factory = new ConnectionFactory
        {
            HostName = settings.HostName,
            Port = settings.Port,
            VirtualHost = settings.VirtualHost,
            UserName = settings.UserName,
            Password = settings.Password,
            // The loop above reconnects. It also covers the first connection and a deleted queue.
            AutomaticRecoveryEnabled = false,
            ConsumerDispatchConcurrency = 1,
            ClientProvidedName = "task-queue-listener",
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await DeclareTopologyAsync(channel, settings, stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, stoppingToken);

        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, _) =>
        {
            disconnected.TrySetResult();
            return Task.CompletedTask;
        };

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => HandleDeliveryAsync(channel, delivery, stoppingToken);
        consumer.UnregisteredAsync += (_, _) =>
        {
            disconnected.TrySetResult();
            return Task.CompletedTask;
        };

        await channel.BasicConsumeAsync(settings.QueueName, autoAck: false, consumer, stoppingToken);
        health.IsConsuming = true;
        LogConsuming(logger, settings.QueueName);

        await disconnected.Task.WaitAsync(stoppingToken);
    }

    private static async Task DeclareTopologyAsync(IChannel channel, RabbitMqOptions settings, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(
            TaskEventRouting.ExchangeName, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            settings.DeadLetterExchangeName, ExchangeType.Fanout, durable: true, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            settings.DeadLetterQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            new Dictionary<string, object?> { ["x-queue-type"] = "quorum" },
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            settings.DeadLetterQueueName, settings.DeadLetterExchangeName, routingKey: string.Empty, cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            settings.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            new Dictionary<string, object?>
            {
                ["x-queue-type"] = "quorum",
                ["x-single-active-consumer"] = true,
                ["x-delivery-limit"] = BrokerDeliveryLimit,
                ["x-dead-letter-exchange"] = settings.DeadLetterExchangeName,
                // Together these make moving a message to the dead-letter queue as safe as publishing it.
                ["x-dead-letter-strategy"] = "at-least-once",
                ["x-overflow"] = "reject-publish",
            },
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            settings.QueueName, TaskEventRouting.ExchangeName, TaskEventRouting.AllEventsPattern, cancellationToken: cancellationToken);
    }

    private async Task HandleDeliveryAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken stoppingToken)
    {
        try
        {
            var disposition = await processor.ProcessAsync(delivery.Body, stoppingToken);
            if (disposition == MessageDisposition.Acknowledge)
            {
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
            }
            else
            {
                await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutdown: the message was not acknowledged, so the broker delivers it again.
        }
        catch (Exception exception)
        {
            // The answer did not reach the broker. Close the channel, so that the message is delivered again.
            LogAnswerFailed(logger, exception);
            await channel.AbortAsync(CancellationToken.None);
        }
    }

    [LoggerMessage(EventId = 5020, Level = LogLevel.Information, Message = "Waiting for events in queue {QueueName}")]
    private static partial void LogConsuming(ILogger logger, string queueName);

    [LoggerMessage(EventId = 5021, Level = LogLevel.Warning, Message = "Disconnected from the message broker; will connect again")]
    private static partial void LogDisconnected(ILogger logger);

    [LoggerMessage(EventId = 5022, Level = LogLevel.Warning, Message = "Cannot connect to the message broker ({ErrorType}); next attempt in {Delay}")]
    private static partial void LogConnectionFailed(ILogger logger, string errorType, TimeSpan delay);

    [LoggerMessage(EventId = 5023, Level = LogLevel.Error, Message = "Could not confirm a message; it will be delivered again")]
    private static partial void LogAnswerFailed(ILogger logger, Exception exception);
}
