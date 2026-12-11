# Reflectie

Twee weken geleden had ik nog nooit een regel C# geschreven. Nu staat er een historian die met één commando opstart, metingen opslaat, een dashboard laat zien en een database-uitval overleeft. Hieronder kijk ik terug op hoe dat ging.

## Wat goed ging

- **Kleine stappen en kleine commits.** Ik heb elke dag gepusht en elke commit doet één ding. Als iets kapot ging, wist ik meteen waar ik moest kijken.
- **Uitval testen.** Ik heb niet alleen getest of het werkt, maar ook wat er gebeurt als het misgaat: database uit, broker uit, ingest uit. Daar heb ik het meest van geleerd.
- **Netjes vanaf het begin.** Wachtwoorden in `.env`, versies vastgezet, inloggen op de broker. Dat kostte in het begin tijd, maar ik hoefde het later niet meer te repareren.
- **Eerst plannen, dan bouwen.** Bij elke stap zei ik eerst hoe ik het zou aanpakken. Daardoor snapte ik beter waarom iets zo moest.

## Wat moeilijk was

- **C# was helemaal nieuw.** `async`/`await`, dependency injection, het options pattern: in het begin begreep ik er weinig van. Op dag 5 (vrijdag 4 december) zat ik vast en wist ik niet meer wat ik aan het doen was. Ik heb toen een dag vrij genomen om mijn hoofd leeg te maken. Daarna ging het beter, met kleinere stappen.
- **Ik wilde te snel.** Ik wilde sneller dan het schema van mijn mentor, maar halverwege liep ik juist een paar dagen achter. Ik heb geleerd dat rustig doorwerken sneller is dan haasten en dan vastlopen.
- **Een fout verstoppen in plaats van oplossen.** Ik haalde een keer `ConnectAsync` weg om een foutmelding kwijt te raken. Daarna logde de service "Connected" terwijl hij niet verbonden was. Les: een foutmelding is informatie, niet iets om weg te werken.
- **De video.** Ik was zenuwachtig tijdens het opnemen en heb het een paar keer opnieuw gedaan. Presenteren is iets waar ik nog in moet groeien.

## Wat ik nu anders zou doen

- Eerder beginnen met de C#-basis, voordat ik aan de ingest-service begin.
- Vanaf het begin tests schrijven, niet pas aan het einde. Die zijn er nu niet gekomen.
- Elke dag een paar zinnen opschrijven over wat ik geleerd heb, zodat deze reflectie makkelijker was.

## Wat ik nog zou verbeteren aan het project

- Tests voor de ingest-service (xUnit).
- Metingen in batches wegschrijven in plaats van één `INSERT` per meting.
- Dubbele metingen voorkomen na een storing.
- De Beckhoff-hardware aansluiten. Daar ben ik niet aan toegekomen.

## Wat ik heb geleerd

Technisch: Docker Compose, MQTT, TimescaleDB, Grafana en mijn eerste C#-service. Maar het belangrijkste is hoe ik werk: één stap tegelijk, eerst snappen en dan bouwen, en testen wat er misgaat. Ik heb laten zien dat ik iets nieuws kan leren en afmaken.
