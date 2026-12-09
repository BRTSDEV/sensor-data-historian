namespace SensorHistorian.Ingest;

public class MqttOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; }
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string ClientId { get; set; } = "sensor-historian-ingest";

    // How long the broker keeps our session (and queues messages) while we are offline.
    public uint SessionExpirySeconds { get; set; } = 3600;
}
