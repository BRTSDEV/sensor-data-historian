# Decision Log

---

## #1 MQTT tussen simulator en ingest

De simulator moet sensordata naar de ingest-service sturen. Ik heb gekozen voor MQTT met Mosquitto als broker.

De simulator en de ingest-service hoeven niets van elkaar te weten. Ze kennen alleen het topic. Als de ingest-service uitvalt, bewaart de broker de berichten tot hij weer draait. Daarvoor gebruik ik QoS 1 en een blijvende sessie (zie #11). Met HTTP zou de data verloren gaan als de ingest-service niet bereikbaar is, tenzij de simulator zelf alles opslaat en opnieuw probeert. Omdat MQTT een open protocol is, maakt de taal niet uit: de simulator is in Python, de ingest-service in C#.

Alternatieven waren HTTP, of de simulator direct naar de database laten schrijven. Dat laatste is het simpelst, maar dan zit de logica voor controleren en opslaan in elke machine in plaats van op één plek.

Het nadeel is een extra container die moet draaien. Als de broker uitvalt, komt er geen nieuwe data binnen; de simulator houdt de berichten dan zelf vast tot de broker terug is. Als de Beckhoff CX9020 later geen MQTT kan sturen, bouw ik een kleine brug van ADS naar MQTT, zodat de ingest-service hetzelfde blijft.

## #2 Simulator in Python

De simulator stuurt gesimuleerde sensordata naar de broker. Ik heb gekozen om hem in Python te schrijven.

MQTT toont aan dat het niet uitmaakt welke taal de afzender gebruikt. Ik ben gewend aan Python en ik heb al eerder een simulator gebouwd, dus ik bespaar tijd op uitzoekwerk en het gaat makkelijker.

Het alternatief was de simulator ook in C# schrijven. Dan kunnen beide de klasse voor het bericht delen.

Het nadeel is dat twee talen geen code kunnen delen. Daarom moet ik het berichtformaat apart vastleggen.

## #3 Configuratie

De database heeft een gebruikersnaam, wachtwoord en databasenaam nodig. Ik heb die in een `.env`-bestand gezet in plaats van direct in `compose.yaml`. Zo komt het wachtwoord nooit op GitHub terecht. In git staat alleen `.env.example`, zodat anderen weten welke variabelen ze moeten invullen.

Ik heb bewust voor `2.31.0-pg17` gekozen in plaats van `latest`, om onverwachte fouten in nieuwe versies te voorkomen. Zo blijft de code werken, ook als een nieuwe `latest` kapot is.

Een alternatief zijn Docker secrets. Die zijn veiliger, maar voor een project dat lokaal draait voegen ze vooral extra stappen toe.

Het nadeel is dat iemand na een `git clone` eerst zelf een `.env` moet maken voordat het project draait. Voor dit project is dat maar één stap: `cp .env.example .env`. Daarnaast moet ik nieuwe versies van de images handmatig bijwerken.

## #4 Authenticatie op de broker

Om de broker te beveiligen moet elke client inloggen. Mosquitto leest gebruikers uit een wachtwoordbestand, maar mijn wachtwoorden staan in `.env` (zie #3). Ik koos voor een opstartscript dat dat bestand bij elke start aanmaakt uit `.env`. Zo staan de wachtwoorden op één plek.

Alternatieven waren anonieme toegang (zo begon ik, alleen tijdelijk) of een vast wachtwoordbestand in git. Dat laatste zet de wachtwoorden, ook al zijn ze gehasht, op GitHub.

Het nadeel is een extra bestand dat onderhouden moet worden, en de rechten op het wachtwoordbestand moeten precies goed staan. Het script draait als root, maar Mosquitto leest het bestand als gebruiker `mosquitto`. Daarom geef ik het bestand met `chown` aan `mosquitto`, zonder iedereen leesrechten te geven. Dat is meteen veiliger.

Ik zou het anders aanpakken als er veel meer gebruikers bij komen, of als het bedrijf een centraal systeem voor wachtwoorden gebruikt.

## #5 Berichtformaat

De simulator stuurt elke meting als een apart bericht naar Mosquitto. Het topic zegt waar de meting vandaan komt, het bericht zelf zegt wat er gemeten is en wanneer:

```
topic:   sensors/<machine>/<sensor>
bericht: { "value": 63.4, "time": "2026-12-01T12:30:05Z" }
```

Voorlopig zijn er vier sensoren per machine: `temperature`, `voltage`, `current` en `vibration`. De simulator stuurt elke seconde een waarde.

Ik koos voor JSON omdat het leesbaar is en zowel Python als C# het zonder moeite kan lezen. De tijd staat in ISO 8601, de internationale standaard, zodat niemand hoeft op te zoeken wat een Unix-tijd betekent. De tijd is altijd in UTC, zodat er geen problemen zijn met zomer- en wintertijd. De simulator zet de tijd op het moment van meten. Zo klopt de tijd ook als de ingest-service even uitvalt en de berichten later verwerkt. De eenheid en het normale bereik van een sensor veranderen niet, daarom staan ze niet in elk bericht.

Het nadeel is dat elke sensor een eigen bericht stuurt. Bij vier sensoren zijn dat vier berichten per seconde per machine. JSON is ook groter dan alleen een getal.

Ik zou het anders aanpakken als er veel machines bij komen en het aantal berichten te groot wordt, of als de Beckhoff CX9020 een ander formaat stuurt.

## #6 Opslag van metingen

De metingen komen in één tabel `readings` met vier kolommen: `time`, `machine`, `sensor` en `value`. Elke rij is één meting. De tabel is een hypertable van TimescaleDB, die is gemaakt voor data over tijd.

Ik sla de meettijd van de simulator op, niet de tijd van ontvangst (zie #5). De tijd staat in UTC (`timestamptz`). Alle kolommen zijn verplicht, want een meting zonder tijd, sensor of waarde zegt niets.

De tabel wordt automatisch aangemaakt bij de eerste start van de database.

Het alternatief was een brede tabel met één kolom per sensor. Dan moet de tabel veranderen voor elke nieuwe sensor, en dat wilde ik juist voorkomen (zie #7). Gewone PostgreSQL zonder TimescaleDB kan ook, maar TimescaleDB verdeelt de data automatisch in stukken per tijd, zodat zoeken in een tijdvak snel blijft.

Het nadeel is dat de eenheid nog niet in de database staat. Als er meer sensoren bij komen, maak ik een aparte tabel met de eenheid per sensor. Er is ook nog geen index op `machine` en `sensor` samen met `time`. Bij veel machines wordt een query voor één sensor dan trager, en voeg ik die index toe.

## #7 Sensoren in een configuratiebestand

De simulator moet nieuwe sensoren kunnen krijgen zonder dat de code verandert. Ik heb alle sensoren met hun instellingen in `src/simulator/config.yaml` gezet: naam, middelpunt, hoe ver de trend schommelt, hoe lang een golf duurt, hoeveel ruis er is en hoe groot een afwijking is.

Ik koos voor YAML omdat het goed leesbaar is en er commentaar in kan, zodat iemand anders snapt wat elk getal betekent. JSON kan geen commentaar bevatten.

Elke waarde volgt een langzame sinusgolf als trend, met elke seconde een kleine willekeurige stap en een "elastiek" dat de waarde terugtrekt naar de trend. Gemiddeld eens per 5 minuten per sensor springt de waarde ineens, bijvoorbeeld een motor die oververhit raakt. Daarna trekt het elastiek de waarde langzaam terug, zoals een echte machine die afkoelt.

Het nadeel is dat het bestand in de image zit: na een wijziging moet de simulator opnieuw gebouwd worden. Ik zou het bestand als bind mount koppelen als het vaak verandert.

## #8 Logging met Serilog

De ingest-service moet loggen met een logframework, met een instelbaar niveau, en de logs moeten achteraf leesbaar zijn. Ik koos voor Serilog.

Serilog werkt met berichtsjablonen, zoals `"Received {Machine} {Sensor}"`. De waarden worden apart bewaard, zodat je later op `Sensor` kunt filteren als de logs naar een systeem zoals Seq gaan. Het niveau komt uit `appsettings.json` of uit `INGEST_LOG_LEVEL` in `.env`, zonder de code te veranderen. Serilog is in .NET veel gebruikt, dus er is veel documentatie.

Alternatieven waren NLog en log4net. NLog kan ongeveer hetzelfde, log4net is ouder en wordt met XML ingesteld. De ingebouwde logging van .NET kan ook naar de console schrijven, maar de opdracht vraagt om een framework.

De simulator logt met de `logging`-module van Python in hetzelfde formaat. Zo lees je beide services in één `docker compose logs`.

Het nadeel is dat de logs alleen in Docker staan: na `docker compose down` zijn ze weg. Voor productie zou ik ook naar een bestand of een logserver schrijven.

## #9 Alles in Docker Compose

Het hele systeem moet met één `docker compose up` starten, ook de simulator en de ingest-service. Beide hebben een eigen `Dockerfile`.

De ingest-service wordt in twee fasen gebouwd: eerst met de volledige .NET SDK, daarna kopieer ik alleen het resultaat naar een kleinere runtime-image. De SDK hoeft niet mee naar de container die draait. In de runtime-image installeer ik `libgssapi-krb5-2`, anders logt Npgsql bij elke start een fout over Kerberos, ook al gebruik ik Kerberos niet.

De simulator krijgt `STOPSIGNAL SIGINT`. Docker stopt containers standaard met `SIGTERM`, en daar reageerde Python niet op, dus duurde stoppen 10 seconden. Met `SIGINT` krijgt de simulator een `KeyboardInterrupt`, sluit netjes af en stopt binnen een seconde.

Binnen Docker gebruiken de services de servicenaam als adres (`mosquitto`, `db`), niet `localhost`.

Het nadeel is dat elke wijziging in de code een nieuwe build nodig heeft.

## #10 Grafana automatisch inladen

De verbinding met de database, het dashboard en de alarmregels staan als bestanden in `grafana/`. Grafana laadt ze bij het opstarten (provisioning). Eerst had ik de verbinding met de hand in de webinterface gemaakt, maar dan werkt het na een `git clone` niet meer.

Het wachtwoord van de database staat niet in die bestanden. Grafana haalt het uit de omgevingsvariabelen, die uit `.env` komen (zie #3).

De dashboardtitels en grafieken zijn in het Nederlands, de code in het Engels.

Het dashboard kan in de webinterface niet worden aangepast (`allowUiUpdates: false`). Zo is het bestand in git altijd de waarheid. Het nadeel is dat een wijziging via de JSON moet: aanpassen in de webinterface, exporteren en het bestand vervangen.

## #11 Geen metingen kwijt bij uitval

Als de database, de ingest-service of de broker even wegvalt, mag er geen data verloren gaan. Ik heb dat in drie lagen opgelost:

1. **Database weg:** de ingest-service zet elke meting eerst in een buffer in het geheugen (een `Channel`). Een aparte taak schrijft de buffer weg. Lukt dat niet, dan probeert hij het elke 5 seconden opnieuw. De buffer houdt maximaal 100.000 metingen vast, ongeveer 7 uur bij één machine. Is de buffer vol, dan valt de oudste meting weg.
2. **Ingest-service weg:** de ingest-service verbindt met een vaste client-id en een sessie die blijft bestaan (`CleanStart` uit, sessie 1 uur geldig). Met QoS 1 bewaart Mosquitto de berichten tot de service terug is, maximaal 20.000 (ongeveer 80 minuten).
3. **Broker weg:** de simulator stuurt met QoS 1 en houdt berichten zelf vast tot de broker terug is. De ingest-service probeert elke 5 seconden opnieuw te verbinden.

Getest: ingest 30 seconden weg en broker 20 seconden weg gaven allebei 0 verloren metingen.

Het alternatief was een buffer op schijf, bijvoorbeeld een bestand of een lokale SQLite-database. Die overleeft ook een crash, maar is veel meer werk.

De nadelen:

- Crasht de ingest-service terwijl de database weg is, dan is de buffer in het geheugen kwijt. Het bericht is dan al bevestigd aan de broker.
- QoS 1 betekent "minstens één keer". Na een storing kan een meting dubbel binnenkomen. Een unieke sleutel op `time`, `machine` en `sensor` zou dat oplossen.
- De containers starten niet vanzelf opnieuw na een crash. Daarvoor zou ik `restart: unless-stopped` toevoegen.

## #12 Alarmen

Grafana controleert elke 10 seconden vier regels: temperatuur boven 80 °C, spanning onder 380 V, stroom boven 20 A en trilling boven 4,5 mm/s. Elke regel kijkt naar de hoogste (of laagste) waarde van de laatste minuut.

De grenzen liggen net buiten het normale bereik van de simulator (zie `config.yaml`), zodat alleen een echte afwijking een alarm geeft. Een alarm gaat meteen af (`for: 0s`), omdat een afwijking in de simulator maar kort duurt.

Ik koos voor alarmen in Grafana, omdat Grafana de data al leest en de regels als bestand in git kunnen staan. Het alternatief was de alarmen in de ingest-service te controleren. Dan kan de service meteen reageren, maar moet ik zelf bijhouden of een alarm al actief is.

Het nadeel is dat het alarm alleen in Grafana te zien is: er gaat geen mail of bericht uit. Bij een echte machine zou ik een contact point toevoegen, en de alarmen pas laten afgaan als de waarde een tijdje te hoog blijft, zodat één uitschieter geen vals alarm geeft.
