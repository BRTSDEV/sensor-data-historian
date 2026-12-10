using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Exceptions;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using Npgsql;

namespace SensorHistorian.Ingest;

public class Worker(
    ILogger<Worker> logger,
    IOptions<MqttOptions> options,
    NpgsqlDataSource dataSource) : BackgroundService
{
    private const string TopicFilter = "sensors/#";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DatabaseRetryDelay = TimeSpan.FromSeconds(5);
    private readonly Channel<Reading> buffer = Channel.CreateBounded<Reading>(
        new BoundedChannelOptions(100_000) { FullMode = BoundedChannelFullMode.DropOldest });

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Connecting to MQTT broker {Host}:{Port} as {User} (client id {ClientId})",
            options.Value.Host, options.Value.Port, options.Value.User, options.Value.ClientId);

        var factory = new MqttClientFactory();
        var client = factory.CreateMqttClient();

        client.ApplicationMessageReceivedAsync += async e =>
        {
            var topic = e.ApplicationMessage.Topic;

            var parts = topic.Split('/');
            if (parts.Length != 3)
            {
                logger.LogWarning("Ignoring message with unexpected topic {Topic}", topic);
                return;
            }
            var machine = parts[1];
            var sensor = parts[2];

            var payload = e.ApplicationMessage.ConvertPayloadToString();
            if (string.IsNullOrEmpty(payload))
            {
                logger.LogWarning("Ignoring empty payload on {Topic}", topic);
                return;
            }

            SensorMessage? message;
            try
            {
                message = JsonSerializer.Deserialize<SensorMessage>(payload, JsonOptions);
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Ignoring invalid payload on {Topic}", topic);
                return;
            }

            if (message is null)
            {
                logger.LogWarning("Ignoring null payload on {Topic}", topic);
                return;
            }

            logger.LogDebug("Received {Machine} {Sensor}: {Value} at {Time}",
                machine, sensor, message.Value, message.Time);
            await buffer.Writer.WriteAsync(new Reading(message.Time, machine, sensor, message.Value));
        };

        client.DisconnectedAsync += e =>
        {
            if (e.ClientWasConnected && !stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Lost connection to MQTT broker, reconnecting");
            }
            return Task.CompletedTask;
        };

        // A fixed client id with a persistent session (clean start off) lets the broker
        // remember our subscription and queue QoS 1 messages while we are offline.
        var mqttOptions = new MqttClientOptionsBuilder()
            .WithTcpServer(options.Value.Host, options.Value.Port)
            .WithCredentials(options.Value.User, options.Value.Password)
            .WithClientId(options.Value.ClientId)
            .WithProtocolVersion(MqttProtocolVersion.V500)
            .WithCleanStart(false)
            .WithSessionExpiryInterval(options.Value.SessionExpirySeconds)
            .Build();

        try
        {
            await Task.WhenAll(
                KeepConnectedAsync(client, mqttOptions, stoppingToken),
                WriteBufferedReadingsAsync(stoppingToken));
        }
        finally
        {
            if (client.IsConnected)
            {
                // A normal disconnect keeps the session, so the broker queues messages until we return.
                await client.DisconnectAsync();
                logger.LogInformation("Disconnected from MQTT broker");
            }
        }
    }

    private async Task KeepConnectedAsync(IMqttClient client, MqttClientOptions mqttOptions,
        CancellationToken stoppingToken)
    {
        var brokerDown = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            if (!client.IsConnected)
            {
                try
                {
                    var result = await client.ConnectAsync(mqttOptions, stoppingToken);
                    logger.LogInformation("Connected to MQTT broker (session present: {SessionPresent})",
                        result.IsSessionPresent);

                    var subscribeOptions = new MqttClientSubscribeOptionsBuilder()
                        .WithTopicFilter(TopicFilter, MqttQualityOfServiceLevel.AtLeastOnce)
                        .Build();

                    await client.SubscribeAsync(subscribeOptions, stoppingToken);
                    logger.LogInformation("Subscribed to {Topic}", TopicFilter);
                    brokerDown = false;
                }
                catch (MqttCommunicationException ex)
                {
                    if (!brokerDown)
                    {
                        logger.LogError("MQTT broker unavailable, retrying every {Seconds} s: {Error}",
                            ReconnectDelay.TotalSeconds, ex.Message);
                        brokerDown = true;
                    }
                }
            }
            await Task.Delay(ReconnectDelay, stoppingToken);
        }
    }

    private async Task WriteBufferedReadingsAsync(CancellationToken stoppingToken)
    {
        await foreach (var reading in buffer.Reader.ReadAllAsync(stoppingToken))
        {
            await WriteWithRetryAsync(reading, stoppingToken);
        }
    }

    private async Task WriteWithRetryAsync(Reading reading, CancellationToken stoppingToken)
    {
        var databaseDown = false;
        while (true)
        {
            try
            {
                await WriteReadingAsync(reading, stoppingToken);
                if (databaseDown)
                {
                    logger.LogInformation("Database available again, writing {Count} buffered readings",
                        buffer.Reader.Count);
                }
                return;
            }
            catch (NpgsqlException ex)
            {
                if (!databaseDown)
                {
                    logger.LogError("Database unavailable, buffering readings: {Error}", ex.Message);
                    databaseDown = true;
                }
                await Task.Delay(DatabaseRetryDelay, stoppingToken);
            }
        }
    }

    private async Task WriteReadingAsync(Reading reading, CancellationToken stoppingToken)
    {
        await using var command = dataSource.CreateCommand(
            "INSERT INTO readings (time, machine, sensor, value) VALUES ($1, $2, $3, $4)");
        command.Parameters.Add(new() { Value = reading.Time });
        command.Parameters.Add(new() { Value = reading.Machine });
        command.Parameters.Add(new() { Value = reading.Sensor });
        command.Parameters.Add(new() { Value = reading.Value });
        await command.ExecuteNonQueryAsync(stoppingToken);
    }
}
