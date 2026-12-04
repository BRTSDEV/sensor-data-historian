using SensorHistorian.Ingest;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<Worker>();
builder.Services.Configure<MqttOptions>(builder.Configuration.GetSection("Mqtt"));

var host = builder.Build();
host.Run();
