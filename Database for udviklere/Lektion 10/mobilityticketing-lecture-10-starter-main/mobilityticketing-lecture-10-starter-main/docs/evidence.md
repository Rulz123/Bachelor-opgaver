# Lektion 10 – evidence

Forsøg kørt 3. december 2026 med de lokale tre MongoDB 8.0-medlemmer. `retryWrites` og `retryReads` var slået fra. Læsninger brugte `local`; verifiering efter recovery brugte primary plus `majority`. Hver række brugte sit eget request-id.

## Forsøg

| Situation og forudsigelse | Kommando og indstillinger | Faktisk JSON-resultat |
| --- | --- | --- |
| Tre medlemmer: majority og w=1 bliver ack’et. Primary- og secondary-læsning finder majority-noticen. | `BASE-MAJ`, write `w=majority`; `BASE-ONE`, write `w=1`; læs `BASE-MAJ` med primary og secondary. | Begge writes `Acknowledged`. Begge læsninger `Present`; dokumentet var `{tripId: T102, status: Cancelled, sourceVersion: 2}`. `mongo1` var primary; `mongo2` og `mongo3` secondaries. |
| Stop primary `mongo1`: secondary kan læse; efter election kan majority-write fortsætte. | Secondary-læs `BASE-MAJ`; write `FAILOVER-01`, derefter `FAILOVER-02`, begge `w=majority`. | Secondary-læs `Present`. Begge writes `Acknowledged`. `mongo2` blev primary, `mongo3` secondary, og `mongo1` var utilgængelig. |
| Med én node offline kan `w=3` ikke få tre acknowledgements. Timeout beviser ikke, at dokumentet mangler. | Write `ACK-ALL`, `w=3`, timeout 2.000 ms; læs derefter fra primary. | `UnknownWriteOutcome`, kode `64` / `WriteConcernFailed`, `n=1`, `waiting for replication timed out`. Primary-læs viste `Present` med de forventede felter. Efter recovery gav majority-verifikation `PresentMatches`. |
| Stop secondaries `mongo1` og `mongo3`. Før stepdown forventes primary at miste flertal; secondary-læs kan stadig virke, writes kan ikke nå en writable primary. | Status på `mongo2`; primary- og secondary-læs `BASE-MAJ`; writes `NO-MAJ-ONE` (`w=1`) og `NO-MAJ-MAJ` (`w=majority`). | `mongo2` gik fra `PRIMARY` til `SECONDARY`. Primary-læs og begge writes blev `UnknownReadFailure` / `UnknownWriteOutcome` med `getaddrinfo EAI_AGAIN mongo1`; de nåede ikke frem til en server. Secondary-læs var `Present`. |
| Efter at alle medlemmer er tilbage, majority-verificeres alle forsøg. `NEVER-SENT` er kontrol-id og blev aldrig skrevet. | Write `RECOVERED-01`, `w=majority`; `verify BASE-MAJ BASE-ONE FAILOVER-01 FAILOVER-02 ACK-ALL NO-MAJ-ONE NO-MAJ-MAJ RECOVERED-01 NEVER-SENT`. | `PresentMatches`: `BASE-MAJ`, `BASE-ONE`, `FAILOVER-01`, `FAILOVER-02`, `ACK-ALL`, `RECOVERED-01`. `AbsentAtVerification`: `NO-MAJ-ONE`, `NO-MAJ-MAJ`, `NEVER-SENT`. |

`ACK-ALL` viser forskellen mellem et write-concern-timeout og et afvist write: serverens svar indeholdt `n=1`, den lokale primary-læsning fandt dokumentet, og senere majority-verifikation matchede. Fejlene for `NO-MAJ-*` var derimod DNS-/forbindelsesfejl; først den senere majority-læsning viste, at id'erne var fraværende på det tidspunkt. En enkelt fraværende læsning kan ikke bevise, at et ukendt write aldrig kan dukke op senere.

## Beslutning om fejl

| Operation | Ved utilgængelige medlemmer | Hvad brugeren ser | Efter recovery |
| --- | --- | --- | --- |
| Rejsesøgning | En sekundær kan fortsat svare med lokal data, som kan være forældet. | Vis eventuelt søgeresultater med tydelig seneste-opdatering; vis ikke et secondary-svar som garanteret aktuelt. | Læs igen fra den valgte konsistensgrænse. Forsøget viste et secondary-hit, ikke en faktisk stale værdi. |
| Billetkøb | Kræv skrivning til autoritativ PostgreSQL og bekræftet booking. | Afvis midlertidigt eller markér udfaldet ukendt; opkræv ikke igen uden idempotent request-id og opslag. | Slå samme request-id op, før der forsøges igen. MongoDB-noticen alene beviser ikke en PostgreSQL-booking. |
| Rapportering | Brug kun et identificeret, allerede publiceret snapshot, hvis det er acceptabelt; ellers vent. | Oplys at data kan være forældet eller at rapporten er utilgængelig. | Genoptag fra gemt rapport-id/version, ikke fra et nyt uafklaret write. |

Dette er anbefalet applikationspolitik, ikke funktionalitet implementeret af replika-sæt-labbet.

## AI-gennemgang

- Spørgsmål: Beviser `ACK-ALL`-timeout fravær? Hvilke observationer skelner timeout efter server-write fra et write, der aldrig nåede en server?
- Gennemgang: `n=1` og `writeConcernError` viser, at write blev anvendt lokalt, men ikke fik alle tre acknowledgements. Primary-læsningen og senere majority-verifikation bekræfter noticen. `EAI_AGAIN` for `NO-MAJ-*` viser derimod, at klienten ikke kunne finde seed-hosts; senere majority-verifikation var nødvendig for at afgøre, om id'erne fandtes efter recovery.
- Beslutning: Klassificér transport-/acknowledgement-fejl som ukendt udfald. Verificér samme id; behandl aldrig fejlen alene som fravær. `compareChange` returnerer kun `AbsentAtVerification` efter en vellykket læsning, aldrig efter en read-fejl.
- Begrænsning: Secondary-læsningen var til stede i denne kørsel; der blev ikke observeret en stale værdi.
