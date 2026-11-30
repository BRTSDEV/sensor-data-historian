# Decision Log

---

### #1 MQTT tussen simulator en ingest

De simulator moet sensordata naar de ingest service sturen. Ik heb gekozen voor MQTT met Mosquitto als broker.

De simulator en de ingest service hoeven niets van elkaar te weten. Ze kennen alleen het topic. Als de ingest service uitvalt, kan de broker de berichten bewaren tot hij weer draait. Met HTTP zou de data technisch gezien verloren gaan. Omdat MQTT een open protocol is, maakt de taal niet uit: de simulator is in Python, de ingest service in C#.

Het nadeel is een extra container die moet draaien. Als de broker uitvalt, komt er geen data meer binnen. Als de Beckhoff CX9020 later geen MQTT kan sturen, bouw ik een kleine brug van ADS naar MQTT, zodat de ingest service hetzelfde blijft.