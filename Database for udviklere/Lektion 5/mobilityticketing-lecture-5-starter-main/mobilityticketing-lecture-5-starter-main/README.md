# MobilityTicketing: Lecture 5 starter

## Uge 40: MongoDB og rejsesøgning

PostgreSQL er kildedatabasen; `journey_search` er en separat søgemodel. Et dokument samler en rute og et stoppestedspar med et array af afgange. Rute-, pris- og stoppestedsoplysninger gentages mellem dokumenter, så søgningen kan læse samlet, men en ændring kan skulle opdateres flere steder.

I [search.js](database/mongodb/lecture05/search.js) finder `$elemMatch` en planlagt afgang inden for intervallet `[start, slut)` i **samme** arrayelement. Derefter folder `$unwind` afgangene ud og filtrerer igen. [search.md](database/mongodb/lecture05/search.md) beskriver fejltilfældet, hvor to forskellige afgange ellers kunne opfylde hver sin betingelse.

[updates.js](database/mongodb/lecture05/updates.js) bruger `updateMany` og `arrayFilters` til at annullere et trip i de matchende dokumenter. Det er ikke en automatisk synkronisering fra PostgreSQL. [growth.js](database/mongodb/lecture05/growth.js) måler BSON-størrelse ved 100 og 1.000 afgange; gemte måleværdier er ikke dokumenteret. Et voksende array kan ramme MongoDBs dokumentgrænse på 16 MiB. Opdeling efter servicedato eller et begrænset tidsvindue er et forslag, ikke en implementeret grænse.

[alternative.js](database/mongodb/lecture05/alternative.js) bygger en alternativ samling med ét dokument pr. afgang, og [alternative_search.js](database/mongodb/lecture05/alternative_search.js) søger i den. Den begrænser arrayvækst, men gentager fælles data og kræver opdatering af flere dokumenter. Gemte sammenlignende målinger og et valg baseret på dem: **Ikke dokumenteret**.

Add MongoDB support for journey search. You need Docker Desktop with Compose. Start both databases from this directory:

```bash
docker compose up -d
docker compose ps
```

PostgreSQL is available at `localhost:5432` (database, user, and password: `mobility`). MongoDB is available at `localhost:27017`. MongoDB setup and query templates are in `database/mongodb/lecture05/`.

Stop the databases:

```bash
docker compose down
```
