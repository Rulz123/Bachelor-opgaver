# Målinger og dokumentation – uge 44

## Gemte resultater, uge 44

Medianer og intervaller er beregnet fra de fem `Execution Time`-værdier i de linkede planer. Bufferkolonnen viser topnodens shared hits; ingen shared reads er angivet. Kontrol-output for afgangssøgningen er ikke gemt. Filer med `composite` i navnet viser stadig ruteindekset og dokumenterer ikke en måling af det foreslåede sammensatte indeks. Se [forklaring og partitionering](documentation.md#uge-44-resultater-og-begrænsninger).

Median og interval er beregnet fra de fem gemte planer pr. række. `Check`-kolonnen er ikke markeret bestået uden gemt kontroloutput.

| Rute | Forespørgsel / aktivt indeks | Median ms | Interval ms | Scan / filter / sort | Shared hits på topnode | Check bestået? |
| --- | --- | --- | --- | --- | --- | --- |
| R-7 | [Baseline / kun primærnøgle](baseline-r7.txt) | 7,365 | 6,816–7,545 | Sequential scan, filter, sort | 1007 | Ikke dokumenteret |
| R-7 | [Omskrivning / kun primærnøgle](rewrite-r7.txt) | 8,775 | 8,641–8,830 | Sequential scan, filter, sort | 1007 | Ikke dokumenteret |
| R-7 | [Omskrivning / kun ruteindeks](route-only-r7.txt) | 1,878 | 1,838–2,143 | Bitmap scan, filter, sort | 1011 | Ikke dokumenteret |
| R-7 | Omskrivning / valgt indeks | Ikke dokumenteret | | | | |
| R-0 | [Baseline / kun primærnøgle](baseline-r0.txt) | 14,196 | 13,718–14,820 | Sequential scan, filter, sort | 1007 | Ikke dokumenteret |
| R-0 | [Omskrivning / kun primærnøgle](rewrite-r0.txt) | 8,998 | 8,779–9,059 | Sequential scan, filter, sort | 1007 | Ikke dokumenteret |
| R-0 | [Omskrivning / kun ruteindeks](route-only-r0.txt) | 11,779 | 9,988–13,851 | Sequential scan, filter, sort | 1007 | Ikke dokumenteret |
| R-0 | Omskrivning / valgt indeks | Ikke dokumenteret | | | | |

## Indeksvalg

- Størrelse: ruteindeks 832 kB; sammensat indeks: Ikke dokumenteret.
- Endeligt indeks at beholde: Ikke dokumenteret.
- Målt observation: ruteindeks hjælper R-7, men R-0-planen bruger fortsat sekventiel scanning og har højere median end omskrivningen uden ruteindeks.
- Afvist indeksalternativ: Ikke dokumenteret. De gemte `composite`-planer viser stadig ruteindekset.
- Nye og ændrede afgange kræver vedligeholdelse af relevante indeks; sammensat indeks’ konkrete skriveomkostning er ikke målt.
- AI-prompt og vurdering af forslag: Ikke dokumenteret.

## Partitionering

| Læsning | Plan for almindelig tabel | Faktisk læste partitioner | Samme resultat? |
| --- | --- | --- | --- |
| Oktobertælling | Index-only scan; 4,511 ms, 198 shared hits, 40.889 rækker | `validations_oct`; 5,222 ms, 261 shared hits | Ja: begge 40.889 |
| Historik for billet 100 | Sekventiel scanning; 3,737 ms, 765 shared hits, 12 rækker | `validations_sep`, `validations_oct`, `validations_nov`; 3,673 ms, 766 shared hits | Ja: begge 12 rækker, 0 forskellige rækker |

Partition pruning læser kun oktoberpartitionen ved månedsrapporten, men den målte plan er langsommere og bruger flere buffers end planen for den almindelige tabel. Historikopslaget bruger alle tre måneder; de målte planer ligger tæt. Månedspartitionering kan være nyttig til retention, men disse resultater viser ikke en klar performancegevinst.
