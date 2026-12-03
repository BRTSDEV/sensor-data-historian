# Decision Log

---

## #1 MQTT tussen simulator en ingest

De simulator moet sensordata naar de ingest service sturen. Ik heb gekozen voor MQTT met Mosquitto als broker.

De simulator en de ingest service hoeven niets van elkaar te weten. Ze kennen alleen het topic. Als de ingest service uitvalt, kan de broker de berichten bewaren tot hij weer draait. Met HTTP zou de data technisch gezien verloren gaan. Omdat MQTT een open protocol is, maakt de taal niet uit: de simulator is in Python, de ingest service in C#.

Het nadeel is een extra container die moet draaien. Als de broker uitvalt, komt er geen data meer binnen. Als de Beckhoff CX9020 later geen MQTT kan sturen, bouw ik een kleine brug van ADS naar MQTT, zodat de ingest service hetzelfde blijft.

## #2 Simulator in Python

De simulator stuurt fakedata naar de broker. Ik heb gekozen om hem in Python te schrijven.

MQTT toont aan dat het niet uitmaakt welke taal de afzender gebruikt. Ik ben gewend aan Python en ik heb al eerder een simulator gebouwd, dus ik bespaar tijd op uitzoekwerk en het gaat makkelijker.

Het nadeel is dat twee talen geen code kunnen delen. Daarom moet ik het berichtformaat apart vastleggen.

## #3 Configuratie

De database heeft een gebruikersnaam, wachtwoord en databasenaam nodig. Ik heb die in een `.env` bestand gezet in plaats van direct in `compose.yaml`. Zo komt het wachtwoord nooit op GitHub terecht. In git staat alleen `.env.example`, zodat anderen weten welke variabelen ze moeten invullen.

Ik heb bewust voor `2.31.0-pg17` gekozen in plaats van `latest`, om bleeding-edge fouten te voorkomen. Zo blijft de code werken, ook als een nieuwe `latest` kapot is.

Het nadeel is dat iemand na een `git clone` eerst zelf een `.env` moet maken voordat het project draait. Voor dit project is dat maar een stap: `cp .env.example .env`. Daarnaast moet ik nieuwe versies van de images handmatig bijwerken.

## #4 Authenticatie op de broker

Om de broker te beveiligen moet elke client inloggen. Mosquitto leest gebruikers uit een wachtwoordbestand, maar mijn wachtwoorden staan in `.env` (zie #3). Ik koos voor een opstartscript dat dat bestand bij elke start aanmaakt uit `.env`. Zo staan de wachtwoorden op één plek.

Het nadeel is een extra bestand dat onderhouden moet worden, en de rechten op het wachtwoordbestand moeten precies goed staan. Het script draait als root, maar Mosquitto leest het bestand als gebruiker `mosquitto`. Daarom geef ik het bestand met `chown` aan `mosquitto`, zonder iedereen leesrechten te geven. Dat is meteen veiliger.

Ik zou het anders aanpakken als er veel meer gebruikers bij komen, of als het bedrijf een centraal systeem voor wachtwoorden gebruikt.

## #5 Berichtformaat

De simulator stuurt elke meting als een apart bericht naar Mosquitto. Het topic zegt waar de meting vandaan komt, het bericht zelf zegt wat er gemeten is en wanneer:

```
topic:   sensors/<machine>/<sensor>
bericht: { "value": 63.4, "time": "2026-12-01T12:30:05Z" }
```

Voorlopig zijn er vier sensoren per machine: `temperature`, `voltage`, `current` en `vibration`. De simulator stuurt elke seconde een waarde.

Ik koos voor JSON omdat het leesbaar is en zowel Python als C# het zonder moeite kan lezen. De tijd staat in ISO 8601, de internationale standaard, zodat niemand hoeft op te zoeken wat een Unix-tijd betekent. De tijd is altijd in UTC, zodat er geen problemen zijn met zomer- en wintertijd. De simulator zet de tijd op het moment van meten. Zo klopt de tijd ook als de ingest service even uitvalt en berichten later verwerkt. De eenheid en het normale bereik van een sensor veranderen nooit, die komen daarom in de configuratie en niet in elk bericht.

Het nadeel is dat elke sensor een eigen bericht stuurt. Bij vier sensoren zijn dat vier berichten per seconde per machine. JSON is ook groter dan alleen een getal.

Ik zou het anders aanpakken als er veel machines bij komen en het aantal berichten te groot wordt, of als de Beckhoff CX9020 een ander formaat stuurt.

## #6 Opslag van metingen

De metingen komen in één tabel `readings` met vier kolommen: `time`, `machine`, `sensor` en `value`. Elke rij is één meting. De tabel is een hypertable van TimescaleDB, die is gemaakt voor data over tijd.

Ik sla de meettijd van de simulator op, niet de tijd van ontvangst (zie #5). De tijd staat in UTC (`timestamptz`). Alle kolommen zijn verplicht, want een meting zonder tijd, sensor of waarde zegt niets.

De tabel wordt automatisch aangemaakt bij de eerste start van de database.

Het nadeel is dat de eenheid nog niet in de database staat. Als er meer sensoren bij komen, maak ik een aparte tabel met de eenheid per sensor.
