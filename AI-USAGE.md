# AI-gebruik

Tool en model overal: Claude Code, Claude Opus 5.5.

## Ontwikkelomgeving en repository

- **Doel:** uitleg over .NET, git en commits.
- **Werkwijze:** chat. VS Code-instellingen aangepast door AI. AI hielp bij het formuleren van sommige commitberichten.
- **Eigen aanpassingen:** solution, project en commits zelf gemaakt.

## Docker Compose (TimescaleDB, Grafana)

- **Doel:** uitleg over Docker Compose.
- **Werkwijze:** chat, AI controleerde mijn bestanden.
- **Eigen aanpassingen:** `compose.yaml` en `.env.example` zelf geschreven.

## Mosquitto

- **Doel:** uitleg over MQTT en een fout zoeken.
- **Werkwijze:** chat. Wachtwoorden in mijn lokale `.env` vernieuwd door AI.
- **Eigen aanpassingen:** `mosquitto.conf` en `entrypoint.sh` zelf geschreven.

## Simulator

- **Doel:** uitleg over Python en realistische sensorwaarden.
- **Werkwijze:** chat en agent. AI schreef de ombouw naar vier sensoren, `config.yaml` en het inlezen van de config.
- **Eigen aanpassingen:** eerste versie, lus en berekening voor temperatuur zelf geschreven. Code van de AI nagelezen en getest.

## Simulator: netjes stoppen, logging en brokeradres

- **Doel:** uitleg over `try`/`finally`, de `logging`-module en omgevingsvariabelen.
- **Werkwijze:** chat.
- **Eigen aanpassingen:** alle code zelf geschreven en getest.

## Simulator in Docker

- **Doel:** uitleg over Dockerfiles en waarom de container 10 seconden nodig had om te stoppen.
- **Werkwijze:** chat. AI controleerde mijn bestanden.
- **Eigen aanpassingen:** `Dockerfile`, `.dockerignore`, compose-service en de `STOPSIGNAL`-fix zelf geschreven en getest.

## Opslag (TimescaleDB-tabel)

- **Doel:** uitleg over kolomtypes, `NOT NULL`, hypertables en init-scripts in Docker.
- **Werkwijze:** chat. AI gaf een voorbeeld van de tabel en schreef de eerste versie van beslissing #6. Een fout van de AI (map-mount die de TimescaleDB-scripts verborg) samen gevonden en opgelost.
- **Eigen aanpassingen:** kolommen zelf bedacht (meettijd, eenheid apart, kommagetal). SQL-bestand en compose-regel zelf geschreven en getest.

## Documentatie

- **Doel:** feedback op mijn beslissingen en de opdracht nakijken.
- **Werkwijze:** chat. AI maakte de eerste versie van dit bestand en verplaatste `DECISIONS.md`.
- **Eigen aanpassingen:** beslissingen zelf geschreven, dit bestand nagelezen.
