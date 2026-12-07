using Microsoft.Extensions.Options;

namespace SensorHistorian.Ingest;

public class Worker(ILogger<Worker> logger, IOptions<MqttOptions> options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Connecting to MQTT broker {Host}:{Port} as {User}",
            options.Value.Host, options.Value.Port, options.Value.User);
        while (!stoppingToken.IsCancellationRequested)
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Worker running at: {time}", DateTimeOffset.Now);
            }
            await Task.Delay(1000, stoppingToken);
        }
    }
}
