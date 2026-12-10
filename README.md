# Sensor-data historian

Een historian verzamelt meetwaarden van machines en bewaart ze over tijd, zodat je kunt terugkijken wat een machine deed. Dit project doet dat met een gesimuleerde machine: een simulator stuurt elke seconde vier sensorwaarden, een ingest-service in C# slaat ze op in TimescaleDB en Grafana toont ze in een dashboard met alarmen.

Alles draait met één commando in Docker Compose.

## Architectuur

```
┌────────────┐  MQTT   ┌───────────┐  MQTT   ┌──────────────┐   SQL   ┌─────────────┐   SQL   ┌─────────┐
│ simulator  │ ──────► │ mosquitto │ ──────► │    ingest    │ ──────► │     db      │ ◄────── │ grafana │
│  (Python)  │  QoS 1  │  (broker) │  QoS 1  │ (C#, .NET 10)│ INSERT  │ (Timescale) │ SELECT  │         │
└────────────┘         └───────────┘         └──────────────┘         └─────────────┘         └─────────┘
                                                                                               dashboard
                                                                                               + alarmen
```

| Service     | Wat het doet                                                                 | Image / code                         |
|-------------|------------------------------------------------------------------------------|--------------------------------------|
| `simulator` | Maakt realistische waarden voor `machine1`: trend, ruis en af en toe een afwijking | `src/simulator/` (Python 3.14)       |
| `mosquitto` | MQTT-broker, elke client moet inloggen                                       | `eclipse-mosquitto:2.0.22`           |
| `ingest`    | Leest de berichten, controleert ze en schrijft ze naar de database           | `src/SensorHistorian.Ingest/` (C#)   |
| `db`        | Slaat alle metingen op in de hypertable `readings`                           | `timescale/timescaledb:2.31.0-pg17`  |
| `grafana`   | Dashboard "Machine 1" en vier alarmregels, alles automatisch ingeladen       | `grafana/grafana:13.2.5`             |

Waarom ik deze onderdelen heb gekozen staat in [DECISIONS.md](DECISIONS.md).

## Vereisten

- Docker met Docker Compose (getest met Docker 29.8 en Compose 5.6)
- Vrije poorten: `1883` (MQTT), `3000` (Grafana), `5432` (PostgreSQL)

Voor lokaal ontwikkelen zonder Docker ook de .NET 10 SDK en Python 3.14.

## Starten

```sh
git clone https://github.com/BRTSDEV/sensor-data-historian.git
cd sensor-data-historian
cp .env.example .env        # vul daarna eigen wachtwoorden in
docker compose up -d --build
```

Na ongeveer een halve minuut draait alles. Controleer met:

```sh
docker compose ps
```

Open daarna Grafana op <http://localhost:3000> en log in met `GF_SECURITY_ADMIN_USER` en `GF_SECURITY_ADMIN_PASSWORD` uit `.env`. Het dashboard staat onder **Dashboards → Historian → Machine 1**. De alarmen staan onder **Alerting → Alert rules**.

Stoppen:

```sh
docker compose down          # data blijft bewaard in de volumes
docker compose down -v       # alles weg, ook de database
```

## Wat je ziet

Het dashboard **Machine 1** heeft vier grafieken die elke 10 seconden verversen:

| Sensor        | Eenheid | Normaal bereik | Alarm bij   |
|---------------|---------|----------------|-------------|
| Temperatuur   | °C      | ca. 50 – 70    | boven 80    |
| Spanning      | V       | ca. 396 – 404  | onder 380   |
| Stroom        | A       | ca. 7,5 – 17,5 | boven 20    |
| Trilling      | mm/s    | ca. 1,5 – 2,5  | boven 4,5   |

De simulator maakt per sensor gemiddeld eens per 5 minuten een afwijking (bijvoorbeeld oververhitting of een spanningsdip). Die zie je als piek in de grafiek, en het bijbehorende alarm gaat af.

## Data bekijken in de database

```sh
docker compose exec db sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"'
```

```sql
SELECT * FROM readings ORDER BY time DESC LIMIT 8;
```

## Configuratie

| Wat                    | Waar                                  | Na een wijziging                      |
|------------------------|---------------------------------------|---------------------------------------|
| Wachtwoorden en namen  | `.env` (voorbeeld: `.env.example`)    | `docker compose up -d`                |
| Sensoren van de simulator | `src/simulator/config.yaml`        | `docker compose up -d --build simulator` |
| Logniveau simulator    | `LOG_LEVEL` in `.env` (`DEBUG`, `INFO`, ...) | `docker compose up -d simulator` |
| Logniveau ingest       | `INGEST_LOG_LEVEL` in `.env` (`Debug`, `Information`, ...) | `docker compose up -d ingest` |
| Dashboard              | `grafana/dashboards/machine-1.json`   | `docker compose restart grafana`      |
| Alarmregels            | `grafana/provisioning/alerting/historian.yaml` | `docker compose restart grafana` |

**Een sensor toevoegen** kan zonder code te wijzigen: voeg een blok toe aan `src/simulator/config.yaml` en bouw de simulator opnieuw. De ingest-service slaat elke sensor op die onder `sensors/<machine>/<sensor>` binnenkomt.

## Logs

```sh
docker compose logs -f ingest simulator
```

Beide services loggen in hetzelfde formaat:

```
[2026-12-09 17:30:05,123] [INFORMATION] SensorHistorian.Ingest.Worker: Connected to MQTT broker (session present: True)
```

De ingest-service gebruikt Serilog, de simulator de `logging`-module van Python. Op niveau `Debug` logt de ingest-service ook elk ontvangen bericht.

## Uitval testen

**Database weg:** de ingest-service bewaart metingen in het geheugen en schrijft ze weg zodra de database terug is.

```sh
docker compose stop db
docker compose logs -f ingest     # "Database unavailable, buffering readings"
docker compose start db           # "Database available again, writing N buffered readings"
```

**Ingest-service weg:** Mosquitto bewaart de berichten (QoS 1 en een vaste sessie) tot de service terug is.

```sh
docker compose stop ingest
docker compose start ingest       # "Connected to MQTT broker (session present: True)"
```

**Broker weg:** de simulator houdt de berichten zelf vast en de ingest-service probeert elke 5 seconden opnieuw te verbinden.

```sh
docker compose stop mosquitto
docker compose start mosquitto
```

In alle drie de gevallen gaan er geen metingen verloren. Controleer dat met een query op `readings`: er zit geen gat in de tijdreeks.

## Projectstructuur

```
.
├── compose.yaml                     alle vijf de services
├── .env.example                     welke instellingen in .env moeten
├── db/init/
│   └── 010_create_readings.sql      tabel + hypertable, bij de eerste start
├── mosquitto/
│   ├── mosquitto.conf               broker-instellingen
│   └── entrypoint.sh                maakt het wachtwoordbestand uit .env
├── grafana/
│   ├── provisioning/datasources/    verbinding met de database
│   ├── provisioning/dashboards/     waar Grafana dashboards zoekt
│   ├── provisioning/alerting/       de vier alarmregels
│   └── dashboards/machine-1.json    het dashboard
├── src/simulator/                   Python-simulator + config.yaml
└── src/SensorHistorian.Ingest/      C# ingest-service
    ├── Program.cs                   opstarten: configuratie, logging, database
    ├── Worker.cs                    MQTT ontvangen, buffer, wegschrijven
    ├── MqttOptions.cs               MQTT-instellingen
    ├── SensorMessage.cs             het JSON-bericht
    └── Reading.cs                   één meting voor de database
```

## Bekende beperkingen

- De buffer van de ingest-service zit in het geheugen. Crasht de service terwijl de database weg is, dan zijn die metingen kwijt.
- QoS 1 betekent "minstens één keer": na een storing kan een meting dubbel in de database komen.
- Elke meting is een eigen `INSERT`. Voor één machine is dat genoeg, voor honderden machines zou ik in batches schrijven.
- De containers starten niet vanzelf opnieuw na een crash (geen `restart`-policy).
- Alarmen zijn alleen in Grafana zichtbaar, er gaat geen mail of bericht uit.

Meer uitleg en alternatieven staan in [DECISIONS.md](DECISIONS.md).

## Documentatie

- [DECISIONS.md](DECISIONS.md): de keuzes die ik heb gemaakt en waarom
- [AI-USAGE.md](AI-USAGE.md): waar en hoe ik AI heb gebruikt
- [REFLECTIE.md](REFLECTIE.md): terugblik op het project
