using Microsoft.Extensions.Options;
using MQTTnet;
using System.Text.Json;

namespace SensorHistorian.Ingest;

public class Worker(ILogger<Worker> logger, IOptions<MqttOptions> options) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Connecting to MQTT broker {Host}:{Port} as {User}",
            options.Value.Host, options.Value.Port, options.Value.User);

        var factory = new MqttClientFactory();
        var client = factory.CreateMqttClient();

        client.ApplicationMessageReceivedAsync += e =>
        {
            var topic = e.ApplicationMessage.Topic;
            var parts = topic.Split('/');
            if (parts.Length != 3)
            {
                logger.LogWarning("Ignoring message with unexpected topic {Topic}", topic);
                return Task.CompletedTask;
            }
            var machine = parts[1];
            var sensor = parts[2];
            var payload = e.ApplicationMessage.ConvertPayloadToString();
            if (string.IsNullOrEmpty(payload))
            {
                logger.LogWarning("Ignoring empty payload on {Topic}", topic);
                return Task.CompletedTask;
            }
            SensorMessage? message;
            try
            {
                message = JsonSerializer.Deserialize<SensorMessage>(payload, JsonOptions);
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Ignoring invalid payload on {Topic}", topic);
                return Task.CompletedTask;
            }
            if (message is null)
            {
                logger.LogWarning("Ignoring empty payload on {Topic}", topic);
                return Task.CompletedTask;
            }
            logger.LogInformation("Received {Machine} {Sensor}: {Value} at {Time}",
                machine, sensor, message.Value, message.Time);
            return Task.CompletedTask;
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
