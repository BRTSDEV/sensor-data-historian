using Microsoft.Extensions.Options;
using MQTTnet;
using System.Text.Json;
using Npgsql;

namespace SensorHistorian.Ingest;

public class Worker(ILogger<Worker> logger, IOptions<MqttOptions> options, NpgsqlDataSource dataSource) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Connecting to MQTT broker {Host}:{Port} as {User}",
            options.Value.Host, options.Value.Port, options.Value.User);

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
                logger.LogWarning("Ignoring empty payload on {Topic}", topic);
                return;
            }
            logger.LogDebug("Received {Machine} {Sensor}: {Value} at {Time}",
                machine, sensor, message.Value, message.Time);
            await using var command = dataSource.CreateCommand(
                "INSERT INTO readings (time, machine, sensor, value) VALUES ($1, $2, $3, $4)");
            command.Parameters.Add(new() { Value = message.Time });
            command.Parameters.Add(new() { Value = machine });
            command.Parameters.Add(new() { Value = sensor });
            command.Parameters.Add(new() { Value = message.Value });
            try
            {
                await command.ExecuteNonQueryAsync();
            }
            catch (NpgsqlException ex)
            {
                logger.LogError("Failed to write {Machine} {Sensor} to the database: {Error}", machine, sensor, ex.Message);
            }
            return;
        };

        var mqttOptions = new MqttClientOptionsBuilder()
            .WithTcpServer(options.Value.Host, options.Value.Port)
            .WithCredentials(options.Value.User, options.Value.Password)
            .Build();
        await client.ConnectAsync(mqttOptions, stoppingToken);
        logger.LogInformation("Connected to MQTT broker");

        var subscribeOptions = new MqttClientSubscribeOptionsBuilder()
            .WithTopicFilter("sensors/#")
            .Build();
        await client.SubscribeAsync(subscribeOptions, stoppingToken);
        logger.LogInformation("Subscribed to {Topic}", "sensors/#");

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(1000, stoppingToken);
        }
    }
}
