# MobilityTicketing: Lecture 6 starter

## Uge 41: Redis-cache

[CacheLab](database/redis/lecture06/CacheLab/Program.cs) demonstrerer cache-aside: Redis læses først; ved miss, ugyldigt indhold eller Redis-fejl hentes resultatet fra `MongoJourneySearch` og gemmes med 20 sekunders TTL. Nøglen indeholder by, fra/til og begge UTC-tidspunkter. JSON-indholdet har skemaversion, tidsstempel og liste. Nøgledelene i C#-eksemplet escapes ikke, så vilkårlige ID'er med kolon kan give tvetydige nøgler.

```mermaid
flowchart LR
	S[Søgning] --> R[(Redis)]
	R -->|hit| S
	R -->|miss eller fejl| M[(MongoDB)]
	M -->|resultat med TTL| R
```

TTL begrænser, men fjerner ikke, perioden med forældede værdier. Eksemplet sletter kun den præcise morgen-nøgle manuelt; andre overlappende søgninger ugyldiggøres ikke automatisk. `CancelTrip` søger efter `tripId` på dokumentets topniveau og sætter `IsCancelled`, mens søgningen læser `departures.tripId` og `departures.status`. Annulleringsforsøget viser derfor ikke en korrekt opdatering af den indlejrede afgang. Når både Redis og MongoDB er utilgængelige, rapporterer programmet en søgefejl; et gyldigt cache-hit kan ellers bruges uden MongoDB.

Ti samtidige forespørgsler er beskrevet i programmet, men der er ingen single-flight-lås: flere samtidige misses kan kalde MongoDB. Ingen output eller svartider fra dette forsøg er gemt her. [decrement_if_positive.lua](database/redis/lecture06/decrement_if_positive.lua) er et separat Lua-eksempel, ikke kaldt af `CacheLab`. Scriptet kontrollerer og nedtæller atomisk i Redis; manglende/ugyldig værdi giver fejl, nul giver `-1`. Tælleren er ikke en varig booking eller en transaktion med PostgreSQL. Gemte resultater for Lua og fejlforsøg: **Ikke dokumenteret**.

Add Redis caching around your journey search. Continue in your existing repository, or use this starter with the lecture 5 fixture.

You need Docker Desktop with Compose and .NET 8 or later for the optional C# helper. Start MongoDB and Redis from this directory:

```sh
docker compose up -d mongo redis
docker compose exec -T redis redis-cli PING
docker compose exec -T mongo mongosh --quiet --file /scripts/lecture05/reset.js
```

Run the C# cache demonstration:

```sh
dotnet run --project database/redis/lecture06/CacheLab
```

The initial fixture expects `LAB05-T-OK`; this is an expected result, not a saved measurement. The program performs several searches and pauses for the service-outage demonstration. MongoDB is available at `localhost:27017`; Redis at `localhost:6379`. PostgreSQL setup is retained from the lecture 5 starter.

The helper uses the original `journey_search` collection. The cache and Lua example are in `database/redis/lecture06/`. The starter's suggested evidence and dossier files do not exist in this checkout; saved observations are not documented.

Follow the Implementation lab in Moodle for the exercises and expected results. Redis persistence is disabled because it is a disposable cache for this lab.

Stop the services:

```sh
docker compose down
```
