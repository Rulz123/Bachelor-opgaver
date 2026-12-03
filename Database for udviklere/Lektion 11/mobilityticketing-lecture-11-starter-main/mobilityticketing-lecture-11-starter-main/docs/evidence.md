# Lektion 11 – cloud storage evidence

Forsøg kørt 3. december 2026 mod lokal PostgreSQL 17 og det lokale S3-kompatible object store. Fixtures blev ikke ændret. Bucket-versionering var aktiveret.

| Forsøg | Faktisk resultat og exitkode | Katalog og objektlager |
| --- | --- | --- |
| `publish R-001 fixtures/validations-v1.jsonl` | Returnerede `R-001`, exit 0. | Katalog: 3 rækker. Objektversion `9f1833b2-cc82-4331-93d4-569dd61c9a30`. |
| `stage R-002 fixtures/validations-v2.jsonl`; derefter `verify R-002` | Stage returnerede version `d8ccabe8-0576-47e6-b0d9-e39c45beef4b`. Verify returnerede `UnknownReport`, exit 3. | R-002 havde receipt og objektversion, men ingen katalogrække. |
| Sæt receipt-checksum til 64 nuller og kør `recover R-002 R-001` | `Report verification failed: Mismatch.`, exit 1. Receipt blev bagefter gendannet fra backup. | Kataloget havde fortsat kun R-001; intet nyt objekt blev uploadet af recovery. |
| `recover R-002 NO-SUCH-PARENT` | PostgreSQL foreign-key-fejl `23503`, exit 1. | Indsættelsen blev rullet tilbage; kun R-001 stod i kataloget. |
| `recover R-002 R-001` to gange | Begge kald returnerede `R-002`, exit 0. | Én R-002-række med predecessor R-001; samme objektversion, ingen ekstra upload. |
| `recover R-002` uden predecessor efter recovery med R-001 | `ReportConflict`, exit 1. | R-001 og den oprindelige R-002-katalogrække var uændrede. |
| `verify R-001` og `verify R-002` efter korrektionen | Begge returnerede `Matches`, exit 0. | R-001 læste sin ældre præcise version; R-002 læste nyeste version. |
| Stop object store; `verify R-001`; start igen og verify | Nede: `ReadFailed`, exit 5. Efter genstart: `Matches`, exit 0. | Fejlet læsning blev ikke rapporteret som mismatch eller ukendt rapport. |
| Stop PostgreSQL; `verify R-001`; start igen og verify | Nede: `CatalogueReadFailed`, exit 4. Efter genstart: `Matches`, exit 0. | Uden katalogopslag blev der ikke forsøgt at gætte objektversion. |

## Versioner og indhold

Objektnøgle: `validation-exports/2026-11-20/validations.jsonl` i bucket `mobility-archive-lab`.

| Rapport | Rækker | Version-id | SHA-256 |
| --- | ---: | --- | --- |
| R-001 | 3 | `9f1833b2-cc82-4331-93d4-569dd61c9a30` | `3a41a3be76217883a3790a0c8889e53278575188dd5b61cf85226e6210ba4a2f` |
| R-002 | 4 | `d8ccabe8-0576-47e6-b0d9-e39c45beef4b` | `545370b304ada29a502c2e9430fe20d36d62f5bf527729220e24bd7fb81c4641` |

Begge versioner findes ved samme key. R-001 er ikke blevet overskrevet logisk: katalogets version-id gør det muligt at læse de oprindelige tre rækker, selv om R-002 er nyeste objektversion.

## Ejerskab og sikker retry

- Valideringsrækkerne kommer fra input-fixtures i dette lab; eksportbytes ligger i S3-versioner. PostgreSQL indeholder rapport-id, predecessor, checksum, row count og præcis bucket/key/version. Receipt-filen indeholder ventende uploadmetadata lokalt.
- En API skal autorisere rapport-id før katalogopslag og objektlæsning. Labbet har ingen API-autorisation. Produktionsidentiteten bør begrænses til nødvendig bucket/prefix-adgang: PUT og GET af versioner; version listing kun hvis drifts-/cleanup-jobbet behøver det. Delete-rettigheder bør ligge separat.
- Ved uploadfejl kan udfaldet være ukendt: reservationen kan være tom, selv om en objektversion blev oprettet. Samme id kan ikke reserveres igen; undersøg versionlisten og receipt før ny upload.
- Ved katalogfejl efter receipt findes objektversion og receipt. `recover` verificerer præcis version og checksum og kan gentages med samme predecessor. En anden predecessor giver konflikt, ikke overskrivning.
- Ved crash efter reservation/upload men før receipt er skrevet, kan et objekt ligge uden kendt version-id. Det kan ikke genoptages automatisk ud fra en tom receipt; afstem objektversioner før ny upload.
- Cleanup må slette versioner først, når de er ældre end retention, ikke står i kataloget og ikke har en aktiv pending receipt. Behold versioner, der refereres af publicerede katalogrækker.

Dette er en lokal labkørsel; den bruger fastlagte testcredentials og erstatter ikke en produktions-IAM-policy.
