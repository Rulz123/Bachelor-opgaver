# Design decision

## Uge 43: Den faktiske løsning

`StudentApplication.ReadOverviewAsync` beregner den aktuelle oversigt direkte fra ruter og ture: antal ikke-annullerede ture og første afgang i intervallet `[fra, til)`. Det understøtter forskellige tidsvinduer uden at vedligeholde en særskilt oversigtstabel. `LazyRouteOverviewQuery` er sammenligningsgrundlaget; en løbende opdateret tabel er et alternativ, ikke den implementerede live-model.

`PublishSnapshotAsync` gemmer id, interval og serialiserede rækker i `lab07.published_snapshots`; `ReadSnapshotAsync` læser den gemte JSON. `DatabaseSession.WriteAsync` bruger en transaktion og en advisory-lås pr. snapshot-id. Samme id og interval giver `AlreadyPublished`; et andet interval afvises. Selve live-læsningen bruger en separat databasekontekst, så en fælles transaktionssnapshot for læsning og lagring er ikke påvist.

Ved booking låser `BookTripAsync` turrækken og kontrollerer den aktuelle tur, ikke et gammelt snapshot. Samme request-id kontrolleres mod den gemte booking. Eksemplet kontrollerer status og afgangstid, men ikke sædekapacitet; det er ikke sidste-plads-løsningen fra lektion 9.

```mermaid
flowchart LR
	T[(Ruter og ture)] --> L[Aktuel oversigt]
	L --> P[Publicering]
	P --> S[(Gemte snapshotværdier)]
	B[Booking] -->|kontrollerer aktuel tur| T
```

[Tests](../tests/MobilityTicketing.Lecture07.Tests/) beskriver blandt andet annullering, gamle snapshots og samtidighed. [Evidence-tabellen](evidence/lecture07/README.md) er tom og logmappen indeholder ingen gemte kørsler; beståede tests og målinger på denne branch er **ikke dokumenteret**. Noterne nedenfor er tidligere designovervejelser, ikke en beskrivelse af en implementeret live-tabel.

## Designvalg og transaktioner

En alternativ model er en forudberegnet oversigtstabel eller materialiseret visning. Den kan gøre gentagne læsninger billigere, men skal opdateres ved ændringer og kan være forældet. Løsningen beregner i stedet oversigten direkte fra `routes` og `trips`. Det understøtter forskellige tidsvinduer uden en særskilt refresh-proces. En annullering ændrer turens `status`; den aktuelle oversigt udelader derefter turen. Et allerede publiceret snapshot er en separat JSON-kopi og ændres ikke af annulleringen.

`PublishSnapshotAsync` starter gennem `DatabaseSession.WriteAsync` en transaktion, tager en advisory-lås pr. snapshot-id, gemmer værdierne og committer. Samme id og tidsvindue er idempotent; et andet tidsvindue afvises. Oversigten læses dog gennem en separat `DbContext`, så selve læsningen og lagringen deler ikke et dokumenteret database-snapshot. `BookTripAsync` har sin egen `READ COMMITTED`-transaktion, låser turens række, kontrollerer status, afgangstid og request-id og indsætter bookingen før commit. Den kontrollerer ikke sædekapacitet; denne lektion dokumenterer derfor ikke sikring af den sidste plads.

Koden forsøger igen ved SQLSTATE `40001` og `40P01`, højst fem forsøg med kort stigende ventetid. Testkilderne dækker blandt andet gamle snapshots, annullering og samtidige identiske booking-id'er. Der ligger ingen kørselslogs i evidence-mappen, så testresultater for denne branch er **ikke dokumenteret**.