using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using TaskManagement.Contracts;

namespace TaskManagement.Infrastructure.Messaging;

/// <summary>
/// Publishes events to a durable topic exchange and waits for the confirmation of the broker.
/// </summary>
/// <remarks>
/// Connection and channel are opened on first use, kept open, and replaced after an error. The automatic recovery of
/// the client is switched off, because the outbox already repeats failed attempts.
/// </remarks>
/// <param name="options">Connection settings.</param>
internal sealed class RabbitMqEventPublisher(IOptions<RabbitMqOptions> options) : IEventPublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    /// <inheritdoc />
    public async Task PublishAsync(TaskChangedEvent taskEvent, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(taskEvent);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.Value.PublishTimeout);

        // A channel must not be used by two publishers at the same time.
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var channel = await GetChannelAsync(timeout.Token);
            await channel.BasicPublishAsync(
                TaskEventRouting.ExchangeName,
                TaskEventRouting.GetRoutingKey(taskEvent.ChangeType),
                mandatory: true,
                CreateProperties(taskEvent),
                body,
                timeout.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (PublishReturnException exception)
        {
            // No queue is bound yet, for example because the consumer has never been started.
            throw new EventPublishException("The broker has no queue for this event.", exception);
        }
        catch (PublishException exception)
        {
            throw new EventPublishException("The broker rejected the event.", exception);
        }
        catch (Exception exception)
        {
            await CloseAsync();
            throw new BrokerUnavailableException(exception);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await CloseAsync();
        _gate.Dispose();
    }

    private static BasicProperties CreateProperties(TaskChangedEvent taskEvent) => new()
    {
        MessageId = taskEvent.EventId.ToString(),
        Type = nameof(TaskChangedEvent),
        ContentType = "application/json",
        ContentEncoding = "utf-8",
        DeliveryMode = DeliveryModes.Persistent,
        Timestamp = new AmqpTimestamp(taskEvent.OccurredAt.ToUnixTimeSeconds()),
    };

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        await CloseAsync();

        var settings = options.Value;
        var factory = new ConnectionFactory
        {
            HostName = settings.HostName,
            Port = settings.Port,
            VirtualHost = settings.VirtualHost,
            UserName = settings.UserName,
            Password = settings.Password,
            AutomaticRecoveryEnabled = false,
            ClientProvidedName = "task-api-outbox",
        };

        _connection = await factory.CreateConnectionAsync(cancellationToken);

        // With tracking, publishing completes only after the broker has confirmed or returned the message.
        _channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);

        await _channel.ExchangeDeclareAsync(
            TaskEventRouting.ExchangeName,
            ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        return _channel;
    }

    private async Task CloseAsync()
    {
        var channel = _channel;
        var connection = _connection;
        _channel = null;
        _connection = null;

        try
        {
            if (channel is not null)
            {
                await channel.DisposeAsync();
            }

            if (connection is not null)
            {
                await connection.DisposeAsync();
            }
        }
        catch (Exception exception) when (exception is AlreadyClosedException or OperationInterruptedException or IOException
            or ObjectDisposedException or TimeoutException or OperationCanceledException)
        {
            // The connection is already gone, which is what we want.
        }
    }
}
