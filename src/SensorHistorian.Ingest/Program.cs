using SensorHistorian.Ingest;
using Npgsql;
using Serilog;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<Worker>();
builder.Services.AddSerilog(config => config.WriteTo.Console());
builder.Services.Configure<MqttOptions>(builder.Configuration.GetSection("Mqtt"));
var connectionString = builder.Configuration.GetConnectionString("Historian")
    ?? throw new InvalidOperationException("Connection string 'Historian' is missing.");
builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));

var host = builder.Build();
host.Run();
