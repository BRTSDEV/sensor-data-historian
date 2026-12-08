namespace SensorHistorian.Ingest;

public record Reading(DateTimeOffset Time, string Machine, string Sensor, double Value);
