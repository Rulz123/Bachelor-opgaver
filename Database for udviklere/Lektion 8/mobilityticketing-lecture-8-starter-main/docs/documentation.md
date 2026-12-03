
# Lektion 8 – Queryoptimering: afgangssøgning

## Uge 44: Resultater og begrænsninger

[candidate.sql](../queries/candidate.sql) bruger en inklusiv start og eksklusiv start på næste dag. Kolonnen er `timestamptz`, mens grænserne casts til `timestamp` uden tidszone; sammenligningen afhænger derfor af sessionens tidszone. Fixture-scriptet sætter tidszonen til UTC, men der er ikke gemt output fra resultatkontrollen. Korrekte UTC-grænser afhænger af, at kørslen bruger UTC.

De gemte `EXPLAIN ANALYZE`-planer viser median 7,365 ms for R-7-baseline og 14,196 ms for R-0-baseline. Omskrivningen gav 8,775 ms for R-7 og 8,998 ms for R-0. Ruteindekset gav 1,878 ms for R-7, men 11,779 ms for R-0. Det hjalp altså den selektive R-7-søgning, ikke den større R-0-søgning. Planerne viser fortsat filtrering og sortering. Målinger og rå planer er samlet i [evidence.md](evidence.md).

Ruteindekset fylder 832 kB. [indexes.sql](../queries/indexes.sql) indeholder også et foreslået partielt indeks på `(route_id, scheduled_departure_utc, id)`, men planfiler med `composite` i navnet bruger stadig `index_trips_route`. Den gemte indeksliste viser samme ruteindeks. Måling, størrelse og beslutning om det sammensatte indeks er derfor **ikke dokumenteret**. Indeks medfører lagerplads og ekstra arbejde ved indsættelse, ændring og annullering.

[partition-plans.txt](partition-plans.txt) viser 40.889 valideringer i oktober i både almindelig tabel og månedspartitioneret tabel. Oktoberforespørgslen læser kun oktoberpartitionen, men den målte partitionerede plan tog 5,222 ms og 261 shared hits mod 4,511 ms og 198 hits for den almindelige tabel. Partition pruning gav altså ikke en målt hastighedsgevinst i denne kørsel. Billet 100 har 12 historikrækker i begge tabeller, og sammenligningen finder 0 forskelle; opslaget læser alle tre partitioner, fordi filteret ikke bruger partitionens datokolonne. De målte planer tog 3,673 ms med partitioner og 3,737 ms uden, med henholdsvis 766 og 765 hits. Det er ikke belæg for en væsentlig gevinst ved billetopslag. Månedspartitionering kan stadig lette retention og sletning af gamle måneder.

Valg af indeks og AI-prompt er **ikke dokumenteret**. Resultatkontrollen nævnes i de eksisterende noter, men råt `check`-output er ikke gemt. Se [evidence.md](evidence.md) for præcise målerækker og åbne punkter.

## 1. Baseline for afgangssøgning

Baselineforespørgslen finder afgange på rute og dato. Den målte fixture har 38 planlagte afgange på R-7 og 991 på R-0 den 23. oktober 2026.

## 2. UTC-interval og resultatkontrol

Det halvåbne interval medtager midnat ved dagens start og udelukker midnat næste dag. De gemte planer viser, at omskrivningen alene ikke fjernede sekventiel scanning eller sortering. R-7-planen fjernede 119.970 rækker med filter i baseline; R-0-planen viser 991 matchende ture. Der er ikke gemt råt output fra `check`, som sammenligner søgeresultater og heldagsantal.

## 3. Indeksforsøg

Det målte ruteindeks reducerede R-7-medianen fra 7,365 ms til 1,878 ms og skiftede planen til bitmap scan. Filtrering og sortering blev ikke fjernet. For R-0 brugte PostgreSQL fortsat sekventiel scanning; medianen var 11,779 ms mod 8,998 ms for omskrivningen uden ruteindeks. Se [evidence.md](evidence.md) for intervaller og bufferdata. Det foreslåede sammensatte, partielle indeks har ingen verificerbar måling i de gemte filer.

## 4. Vedligeholdelsesomkostninger

Et ekstra indeks bruger lagerplads og skal vedligeholdes, når relevante afgange indsættes, flyttes eller annulleres. Den gemte størrelse på 832 kB gælder alene ruteindekset. Størrelse og skriveomkostning for det sammensatte indeks er ikke målt.

## 5. Partitionering

Planerne i [partition-plans.txt](partition-plans.txt) viser, at månedsfilteret kun læser oktoberpartitionen, mens billet-id-opslaget læser september, oktober og november. Resultaterne er ens: 40.889 oktoberhændelser, 12 rækker for billet 100 og 0 forskelle i historikrækker. Den almindelige tabel var hurtigere for oktobertællingen (4,511 ms mod 5,222 ms); billetopslagene lå tæt (3,737 ms uden partitioner, 3,673 ms med). Månedspartitionering kan lette retention, men de gemte målinger viser ikke en klar læsegevinst.

## 6. Indeksvalg

Endeligt indeksvalg: **Ikke dokumenteret**. Ruteindekset hjalp R-7, men ikke R-0. Der er ikke evidens for at vælge det sammensatte indeks, fordi de relevante planer og størrelsesoplysninger mangler. AI-prompt og vurdering af et forslag er heller ikke gemt.

## 7. Konklusion

De gemte resultater viser, at intervalskrivning og indeksvalg påvirker planerne. Ruteindekset gav en lavere målt R-7-median, men R-0 brugte fortsat sekventiel scanning. Oktoberpartitionen blev valgt alene, men planen var langsommere end den almindelige tabel. Rå kontroloutput, måling af det sammensatte indeks og et endeligt indeksvalg er ikke dokumenteret.
