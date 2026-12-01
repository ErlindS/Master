# Sprechtext: SYCL — Ein C++-Quellcode für jede Hardware?

> **Zielzeit:** exakt **20:00 Minuten** (~2.580 gesprochene Wörter bei ruhigem Vortragstempo von ~130 Wörtern/Min inkl. Klick- & Zeigepausen)
> **Legende:** `[Klick]` = nächste Animation/Folie in `sycl_praesentation.html` · `[Taste T]` = Ansicht umschalten

---

## Abschnitt 1 · Einstieg, Problemstellung & Forschungsfragen (`00:00–04:00` · 4:00 Min)

### Titel & Gedankenexperiment (`00:00–01:25`)

Hallo zusammen und herzlich willkommen zu meinem Vortrag über **SYCL** — und die Frage, ob ein einziger C++-Quellcode in der Praxis wirklich auf jeder Hardware schnell laufen kann. Steigen wir direkt mit einem kleinen Gedankenexperiment ein.

`[Klick · Entwickler]`
Stellt euch vor: Ihr seid ein talentierter Softwareentwickler und habt eine richtig rechenintensive Simulation, die ihr massiv beschleunigen wollt. Auf der CPU dauert euch das viel zu lange, also sollen Grafikkarten her.

`[Klick · Jensen Huang]`
Und weil ihr bestimmten Menschen in Lederjacken vertraut habt …

`[Klick · NVIDIA GPU]`
… habt ihr euch entschieden, gleich mehrere NVIDIA-Grafikkarten zu kaufen und euren gesamten Code sauber in CUDA zu schreiben. Das läuft erstmal richtig gut.

`[Klick · Kurs / Preise]`
Doch wie es so kam, sind die NVIDIA-Grafikkarten plötzlich extrem teuer geworden — oder ihr habt schlichtweg einfach das Vertrauen in den Hersteller verloren.

`[Klick · AMD GPU]`
Weswegen ihr euch bei der nächsten Beschaffung stattdessen eine AMD-Grafikkarte gekauft habt.

`[Klick · Terminal-Fehler]`
Ihr baut sie ein, wollt euer Programm starten oder neu übersetzen — und lauft direkt gegen eine Wand: Euer NVIDIA-Code läuft auf der AMD-Grafikkarte überhaupt nicht! Für AMD bräuchte man statt CUDA nämlich HIP, für Intel wiederum Level Zero und für normale CPUs wieder etwas anderes wie OpenMP.

### 1.2 Problemstellung & SYCL (`01:25–02:55`)

`[Klick · 1.2 Ausgangslage, großes Diagramm]`
Schauen wir uns das als Architektur-Bild an. Oben euer CUDA-Quellcode, darunter der herstellerspezifische Compiler `nvcc` — und unten genau eine Verbindung, die trägt. Dieser Abbruch ist aber nur das Symptom — dahinter steckt ein Dilemma, aus dem auch die naheliegenden Auswege nicht sauber herausführen:

`[Klick · 01 Ausgangsproblem: Herstellerbindung]`
Bleibt man bei CUDA, steckt man in der **Herstellerbindung**, dem Vendor Lock-in. Entscheidend ist nicht der Übersetzungsfehler, sondern dass die Hardwarewahl feststeht: Ein Herstellerwechsel wird zur Neuentwicklung.

`[Klick · 02 Ausweg 1: Mehrfache Codebasen]`
Der naheliegende Ausweg — den Kernel zweimal schreiben, einmal CUDA und einmal HIP — führt direkt in **mehrfache Codebasen**: Ihr macht jede Optimierung zweimal, sucht jeden Fehler zweimal — und beide Fassungen driften mit der Zeit auseinander.

`[Klick · 03 Ausweg 2: Offene Alternativen]`
Weicht man stattdessen auf bestehende **offene Alternativen** aus, steht man zwischen **Abstraktion und Kontrolle**: OpenCL läuft überall, ist aber so hardwarenah, dass schon ein einfacher Kernel viel Beiwerk braucht. OpenMP ist das andere Extrem — ein paar Pragmas genügen, dafür wenig Kontrolle über Speicherhierarchie und Ausführung.

`[Klick · SYCL ersetzt CUDA]`
Das ist jetzt mies — aber Hilfe ist vor Ort und heißt **SYCL**.

SYCL ist zunächst ein offener Standard der Khronos Group auf Basis von ganz normalem Standard-C++17, der es erlaubt, **heterogenen Code** zu schreiben. „Heterogen“ heißt in diesem Fall einfach „unterschiedlich“ und ist das Gegenteil von homogen — man kann also denselben C++-Quellcode schreiben, aber für ganz unterschiedliche Zielgeräte ausführen.

Zwischen Quellcode und Hardware sitzt jetzt eine SYCL-Implementierung. Es existieren vor allem zwei bekanntere: einmal **AdaptiveCpp** von der Uni Heidelberg und einmal **DPC++** von Intel. Beide Implementierungen unterscheiden sich leicht in Details, erfüllen aber denselben Standard und bilden denselben Code automatisch auf NVIDIA, AMD, Intel und CPUs ab. Der klassische Anwendungsfall sind damit vor allem Großrechenzentren mit wechselnder Hardware.

### 1.3 Forschungsfragen (`02:55–04:00`)

Darauf basierend habe ich mir für meine Arbeit drei Forschungsfragen gestellt:

`[Klick · F1]`
Erstens **F1**: Welche Konzepte stellt SYCL eigentlich für eine schrittweise Portierung bereit — und wie führen genau diese Konzepte aus diesem Dilemma heraus?

`[Klick · F2]`
Zweitens **F2**: Existieren unterschiedliche Portierungsstufen, bei denen man am Ende doch wieder die Hardware berücksichtigen muss? Also welche Stufen laufen unverändert über CPU und GPUs — und welche Parameter bleiben gerätespezifisch?

`[Klick · F3]`
Und drittens **F3**: Wie nah kommt portables SYCL auf NVIDIA-GPUs tatsächlich an natives CUDA heran — und entstehen Leistungsunterschiede durch die Sprache SYCL selbst oder durch das Compiler-Backend darunter?

---

## Abschnitt 2 · Methodik & Versuchsaufbau (`04:00–06:00` · 2:00 Min)

### 2.1 Methodik & Versuchsaufbau (`04:00–05:45`)

`[Klick · 3 Fallbeispiele groß]`
Um diese Fragen sauber zu beantworten, habe ich mir drei bewusst gegensätzliche Fallbeispiele überlegt und komplett implementiert: links eine **Matrixmultiplikation** als rechengebundenes Problem mit sehr vielen Rechenoperationen je geladenem Byte, in der Mitte einen **2D-Stencil** über 100 Zeitschritte als typisches speichergebundenes Problem und rechts eine **Reduktion**, bei der 67 Millionen Zahlen zu einer Summe addiert werden — hier ist die Synchronisation zwischen den Threads der Flaschenhals.

`[Klick · 5 Portierungsstufen]`
Jedes dieser Beispiele habe ich in **fünf aufeinander aufbauende Stufen** unterteilt. Mit jeder einzelnen Stufe habe ich tiefer in den Werkzeugkasten namens SYCL gegriffen — vom einfachsten Einstieg bis zur dynamischen Geräteanpassung zur Laufzeit.

`[Klick · SYCL- & CUDA-Matrix]`
Jede Stufe wurde in **SYCL** umgesetzt — hier schwarz dargestellt, wobei bei der Reduktion Stufe 3 und 4 zusammenfallen — und als direkte Referenz darunter in **Grün** eins zu eins in nativem **CUDA**.

`[Klick · 4 Zielgeräte]`
Jede Stufe wurde dann mit ein und demselben SYCL-Binary aus DPC++ 7.2 auf vier unterschiedlichen Rechengeräten ausgeführt. Also ich sprach vorhin vor allem von GPUs, aber CPUs und theoretisch sogar FPGAs sind genauso möglich. Gemessen habe ich lokal auf meinem **AMD Ryzen 5 5600X** und meiner **NVIDIA RTX 5060 Ti** mit 16 Gigabyte — sowie auf dem **DACHS-Cluster** auf einer **NVIDIA L40S** und einer **NVIDIA H100**.

`[Klick · Zuordnung F1–F3]`
Damit ist jede Forschungsfrage direkt verankert: die fünf Stufen beantworten **F1**, die vier Zielgeräte **F2** und der direkte Vergleich gegen das grüne **CUDA** beantwortet **F3**.

### Überleitung (`05:45–06:00`)

`[Klick · Fokus-Zoom auf Matrixmultiplikation × Stufe 1–5]`
In den nächsten acht Minuten schauen wir uns diese fünf SYCL-Konzepte nacheinander im Detail an — als roten Faden ziehe ich dabei immer die **Matrixmultiplikation** heran. Starten wir mit Stufe 1.

---

## Abschnitt 3 · Werkzeugkasten: Stufen 1 bis 5 (`06:00–14:00` · 8:00 Min)

### 3.1 Stufe 1 — Queue, Kernel & `parallel_for` (`06:00–07:40`)

`[Klick · Zoom in Stufe 1 · Host]`
Die erste Stufe ist der minimal-invasivste Einstieg in SYCL. Erstmal unterscheiden wir zwischen **Host** und **Gerät**. Der Host ist immer die Instanz, auf der euer Programm startet — also ganz normal unsere CPU.

`[Klick · Hauptprogramm]`
Dort läuft ganz regulär euer C++-Hauptprogramm `main`, das Daten vorbereitet und den Ablauf koordiniert.

`[Klick · Queue & Kernel]`
In diesem Programm legt ihr eine **`sycl::queue`** an. Was eine Queue ist, kennt ihr ja aus Algorithmen und Datenstrukturen — eine Warteschlange für Aufträge. Über diese Queue reichen wir unseren **Kernel** ein, und das Schöne in SYCL ist: Ein Kernel ist einfach eine normale C++-Lambda-Funktion.

`[Klick · Gerät & Work-Items]`
Die Queue delegiert diesen Kernel dann an das Zielgerät — also an eine GPU oder wieder an die CPU. Sobald der Kernel dort ankommt, spannt SYCL einen Indexraum auf, und tausende sogenannte **Work-Items** arbeiten ihn parallel ab. Jedes kleine Kästchen rechts berechnet genau ein Feld der Ergebnismatrix `C`.

`[Klick · Konzept wandert links + Stufe 0 Code]`
Weil Konzepte allein oft trocken bleiben, schauen wir direkt in den Code. Rechts oben seht ihr **Stufe 0**, also klassisches sequentielles C++ auf einem einzigen CPU-Kern: drei verschachtelte `for`-Schleifen über `i`, `j` und `k`.

`[Klick · Stufe 1 Code]`
Direkt darunter steht **Stufe 1 in SYCL**. Durch das **Single-Source**-Prinzip stehen Host- und Gerätecode in derselben normalen C++-Datei — keine eigene Dateiendung wie `.cu`. Wir legen eine `sycl::queue q` an, reservieren `A`, `B` und `C` per `malloc_shared` und ersetzen einfach die beiden äußeren `for`-Schleifen durch ein einziges `q.parallel_for` über eine zweidimensionale `sycl::range<2>{n, n}`. Die eigentliche Rechnung — die innere `k`-Schleife — bleibt buchstäblich Zeile für Zeile unverändert! Am Ende wartet `.wait()` auf die Fertigstellung. Mit rund zehn geänderten Zeilen läuft derselbe Code plötzlich parallel auf GPU und CPU.

### 3.2 Stufe 2 (& 2b) — Speichermodell (`07:40–09:20`)

`[Klick · Stufe 2 Konzept zentriert]`
In **Stufe 2** schauen wir auf den Speicher. Host und Gerät besitzen bei diskreten Grafikkarten getrennte Speicher: den Arbeitsspeicher auf dem Host und den Grafikspeicher, das VRAM, auf der GPU. SYCL bietet dafür zwei grundlegende Wege: **Unified Shared Memory — kurz USM** — und **Buffer**.

**USM** funktioniert eher wie ein normaler C++-Pointer und kennt zwei wichtige Modi:
Erstens **Shared Allocation** ganz oben — das war eben unsere Stufe 1 mit `malloc_shared`. Der Treiber verschiebt Daten automatisch hin und her, sobald Host oder GPU darauf zugreifen. Das ist extrem bequem, versteckt aber die tatsächlichen Transferkosten über den PCIe-Bus.
Zweitens **Device Allocation** in der Mitte — unsere **Stufe 2** mit `malloc_device`. Hier liegen die Daten fest im schnellen Grafikspeicher der GPU; der Host greift nicht direkt darauf zu, sondern wir kopieren Eingaben und Ergebnisse ganz explizit mit `q.memcpy` hoch und zurück.

Und unten als **Stufe 2b** gibt es **Buffer**. Einen Buffer kann man sich wie einen Container vorstellen, der Daten kapselt und Endpunkte zur Verfügung stellt. Über **Accessoren** meldet ein Kernel an, ob er Daten liest oder beschreibt — und die SYCL-Laufzeit baut daraus automatisch einen Datenfluss-Graphen und erledigt die Kopien selbst.

`[Klick · Konzept links + Code USM Device]`
Im Code für **Stufe 2** sieht das sehr klar aus: `sycl::malloc_device` reserviert im VRAM, `q.memcpy` kopiert `hA` und `hB` hoch, wir warten kurz, der Kernel rechnet komplett im schnellen Grafikspeicher, und am Ende kopieren wir `dC` zurück nach `hC`.

`[Taste T · Code Buffer & Accessor]`
Und im Vergleich dazu **Stufe 2b mit Buffern**: Wir wrappen die Host-Vektoren in `sycl::buffer`, fordern im `q.submit`-Block passende `read_only`- und `write_only`-Accessoren an — und sobald die geschweifte Klammer verlassen wird, kopiert der Destruktor das Ergebnis `C` automatisch zurück zum Host.

### 3.3 Stufe 3 — Abhängigkeiten & eigene Work-Groups (`09:20–10:55`)

`[Klick · Stufe 3 Konzept zentriert]`
Die **dritte Stufe** beschäftigt sich mit **Abhängigkeiten** und der **eigenen Aufteilung des Indexraums**.

Meistens gibt es ja nicht nur eine große Rechnung, sondern mehrere Schritte, die in einer bestimmten Reihenfolge laufen müssen. Standardmäßig ist eine `sycl::queue` eine **Out-of-Order-Queue**: Alles ohne Abhängigkeit darf parallel laufen. Oben im Bild seht ihr, wie Kopie A und Kopie B gleichzeitig über den Bus laufen können; der Kernel meldet per `depends_on(eA, eB)` an, dass er erst startet, wenn beide Events fertig sind — und danach hängt Kopie C am Kernel.

Bei streng iterativen Problemen wie unserem 2D-Stencil mit 100 Zeitschritten hintereinander will man hingegen eine feste Kette ohne dauerndes Event-Verketten. Dafür legt man unten einfach eine **In-Order-Queue** an, bei der jeder Auftrag automatisch auf seinen Vorgänger wartet.

`[Klick · Konzept links + nd_range Code]`
Im Code rechts wechseln wir außerdem von `sycl::range` auf **`sycl::nd_range`**. Bisher hat die Laufzeit selbst entschieden, wie Work-Items gebündelt werden. Jetzt legen wir neben dem globalen Raum `np × np` explizit eine **lokale Work-Group-Größe `W × W`** fest — zum Beispiel `16 × 16` Work-Items pro Gruppe — und lesen unsere Koordinaten über `it.get_global_id()`. Die Rechnung liegt hier zwar noch im globalen Speicher, aber die eigene Gruppenstruktur ist die zwingende Basis für Stufe 4.

### 3.4 Stufe 4 — Lokaler Speicher & Tiling (`10:55–12:30`)

`[Klick · Stufe 4 Tiling-Animation zentriert]`
In der **vierten Stufe** kommt ein Optimierungstrick zum Einsatz, der auch außerhalb von SYCL — etwa in CUDA — unverzichtbar ist: **Work-Group Tiling** im schnellen **On-Chip Local Memory**.

Ohne Tiling liest jedes einzelne Work-Item immer wieder ganze Zeilen aus `A` und Spalten aus `B` aus dem langsamen globalen Grafikspeicher. Mit Tiling teilen wir das Problem in kleine quadratische `T × T`-Kacheln auf, wie ihr es in der Animation seht. Alle Work-Items einer Work-Group arbeiten jetzt als Team in drei Phasen:
1. Alle laden gemeinsam genau eine Kachel aus `A` und eine aus `B` in den schnellen lokalen Speicher auf dem Chip.
2. Alle warten an einer **`group_barrier`**, bis wirklich jeder fertig geladen hat.
3. Dann rechnet jedes Work-Item seine Teilsumme nur noch lokal weiter — gefolgt von einer zweiten Barriere, damit niemand die Kachel überschreibt, während Nachbarn noch rechnen.

Dadurch sinkt der globale Speicherverkehr um den Faktor `T` — bei `T = 16` sechzehnmal weniger Zugriffe aufs VRAM!

`[Klick · Konzept links + Tiling-Code]`
Im SYCL-Code rechts ist das kompakt gelöst: `sycl::local_accessor<float, 2>` legt `tileA` und `tileB` im lokalen Speicher an, jedes Work-Item lädt sein Element an `[li][lj]`, und die zwei `sycl::group_barrier`-Aufrufe trennen sauber Laden und Rechnen.

### 3.5 Stufe 5 — Hardwarelimits & Laufzeit-Anpassung (`12:30–14:00`)

`[Klick · Stufe 5 Hardwarelimits zentriert]`
Die **fünfte und letzte Stufe** baut direkt auf Stufe 4 auf — und sie zeigt, dass derselbe Code am Ende doch auf harte Hardwaregrenzen treffen kann.

Wenn wir eine feste Kachelgröße `T` wählen müssen, stecken wir im Dilemma: `T = 8` ist etwas klein, **`T = 16`** mit 256 Work-Items ist auf den GPUs der Sieger, `T = 32` mit 1024 Work-Items liegt genau am GPU-Maximum. Auf unserer AMD-CPU ist aber **`T = 64`** mit 4096 Work-Items am schnellsten — und genau damit bricht das Programm auf **jeder einzelnen getesteten GPU** sofort ab, weil maximal 1024 Work-Items pro Gruppe erlaubt sind!

`[Klick · Konzept links + get_info Code]`
Stufe 5 fragt deshalb die Hardware erst zur Laufzeit ab: Über `d.get_info` lesen wir `max_work_group_size` und `local_mem_size` aus, filtern ungültige Kandidaten wie `T = 64` auf GPUs per `continue` sauber aus, messen die erlaubten Größen kurz an und übergeben den schnellsten Sieger per **`set_specialization_constant`** an den JIT-Compiler.

---

## Abschnitt 4 · Ergebnisse, Synthese & Fazit (`14:00–20:00` · 6:00 Min)

### Metriken & Einstieg (`14:00–14:40`)

`[Klick · Rauszoomen auf Gesamtübersicht]`
Alle fünf Stufen stehen — zurück in der Gesamtübersicht sehen wir wieder unsere drei Probleme, fünf Stufen und vier Zielgeräte.

`[Klick · Harter Cut: 4.1 Messmetriken]`
Bevor wir in die Zahlen gehen, ganz kurz: Wie messe ich eigentlich — und warum gibt es zwei verschiedene Metriken?

**Die gemeinsame Grundlage für beide Metriken ist die Zeit.** Ich starte auf dem Host eine Stoppuhr, `steady_clock`, schicke den Auftrag an das Gerät und stoppe, sobald das Ergebnis da ist. Den allerersten Lauf werte ich nicht, weil dort noch der JIT-Compiler den Kernel für das Gerät übersetzt. Danach messe ich fünfmal und nehme den **Median** — also den mittleren Wert, damit ein einzelner Ausreißer nichts verfälscht. Diese Stoppuhr ist für alle drei Probleme exakt dieselbe, in SYCL genauso wie in CUDA.

Nur: Reine Millisekunden lassen sich schlecht vergleichen. Eine doppelt so große Matrix dauert eben länger, und „15 Millisekunden" sagt allein noch nicht, ob das gut oder schlecht ist. Deshalb rechne ich die Zeit in einen **Durchsatz** um — also: Wie viel schafft das Gerät pro Sekunde? Und genau hier trennen sich die Wege, je nachdem, was das Problem ausbremst.

**Links: GFLOPS — für die Matrixmultiplikation.** Sie ist **rechengebunden**: Jeder geladene Wert wird sehr oft wiederverwendet, die Daten sind also schnell da, und dann rechnen die Rechenwerke durch. Der Engpass ist das Rechnen. Also zähle ich Rechenoperationen: Für zwei `n × n`-Matrizen sind das `n³` Multiplikationen und `n³` Additionen, zusammen `2 · n³`. Diese Zahl messe ich nicht, die folgt direkt aus der Formel. Geteilt durch die gemessene Zeit ergibt das Milliarden Rechenoperationen pro Sekunde. Die Frage dahinter: **Wie schnell wird gerechnet?**

**Rechts: GB/s — für Stencil und Reduktion.** Diese beiden sind **speichergebunden**. Beim Stencil wird pro Gitterpunkt nur ein Mittelwert aus vier Nachbarn gebildet, bei der Reduktion pro Zahl nur eine einzige Addition. Die Rechenwerke langweilen sich und warten fast die ganze Zeit darauf, dass Daten aus dem Speicher nachkommen. Würde ich hier GFLOPS angeben, sähe die H100 mit ein, zwei Prozent ihrer Spitzenleistung katastrophal aus — obwohl sie ihren Speicher fast ausreizt. Also zähle ich hier **Bytes**.

Auch die Bytes messe ich nicht, ich rechne sie aus — nämlich wie viele Daten das Problem **mindestens** bewegen muss: Beim Stencil wird jeder der `n²` Punkte einmal gelesen und einmal geschrieben, je 4 Byte, und das in jedem der 100 Zeitschritte. Bei der Reduktion wird jede der `n` Zahlen genau einmal gelesen, also 4 Byte mal `n`. Geteilt durch dieselbe gemessene Zeit ergibt das Gigabyte pro Sekunde. Die Frage dahinter: **Wie schnell kommen die Daten nach?**

Ein schöner Nebeneffekt: GB/s kann ich direkt mit dem Datenblatt vergleichen. Die RTX 5060 Ti schafft laut Hersteller 448 GB/s — unser bester Stencil kommt auf rund 360, also etwa 80 Prozent dessen, was die Hardware überhaupt hergibt.

Kurz zusammengefasst: **Eine Stoppuhr, zwei Umrechnungen** — und jedes Problem wird an dem gemessen, was es tatsächlich ausbremst.

`[Klick · Rückzoom auf Gesamtübersicht]`
Soo — jetzt kommen die interessanten Zahlen! Starten wir mit der Matrixmultiplikation.

### 4.2 Ergebnis 1 — Matrixmultiplikation (`14:40–15:50`)

`[Klick · Zoom in P_RES1: Matrixmultiplikation]`
Hier seht ihr die GFLOPS bei `n = 2048`: **Schwarz** ist immer SYCL, **Grün** direkt darunter das entsprechende native CUDA.

Bevor wir uns die Unterschiede zwischen den Stufen anschauen, lohnt sich ein kurzer Blick darauf, wo wir eigentlich hergekommen sind.

`[Klick · Schwenk nach rechts: Vergleich mit einem CPU-Kern]`
Erinnert euch an **Stufe 0** — die drei verschachtelten `for`-Schleifen, ganz normales C++ auf einem einzigen CPU-Kern. Bei `n = 1024` braucht dieser eine Kern für die Matrixmultiplikation rund **4 bis 7 Sekunden**, je nachdem, in welchem Rechner er steckt.

Der schnellste SYCL-Kernel braucht für dieselbe Rechnung auf der **H100** gerade einmal **0,35 Millisekunden**. Das ist rund **16.000-mal schneller** — auf der L40S ähnlich. Die RTX 5060 Ti, also eine ganz normale Spielegrafikkarte, schafft immerhin noch rund das **3.200-Fache**. Und selbst wenn wir gar keine Grafikkarte haben: Derselbe SYCL-Code nutzt auf dem Ryzen alle sechs Kerne und die Vektoreinheiten und ist damit schon **360-mal** schneller als ein einzelner Kern.

Um sich das vorzustellen: **Was die H100 in einer Sekunde rechnet, bräuchte ein einzelner CPU-Kern rund viereinhalb Stunden.** Und dafür mussten wir im Kern nur die beiden äußeren Schleifen durch ein `parallel_for` ersetzen.

`[Klick · Schwenk zurück zur Matrixmultiplikation]`
Zurück zu unserer Tabelle. Innerhalb der Stufen springen drei Dinge sofort ins Auge:
- **Stufe 2b (Buffer)** fällt schraffiert überall stark ab — auf der H100 von `4.811` auf `2.468` GFLOPS, weil jeder Lauf die Transfers mitbezahlt.
- **Stufe 3 vs. Stufe 4**: Auf dem Ryzen (`149` GFLOPS, Faktor 3!) und der **H100** (`6.348`) gewinnt Tiling. Auf **RTX** (`1.595`) und **L40S** (`5.563`) ist in SYCL dagegen Stufe 3 im globalen Speicher schneller und schlägt dort sogar CUDA — während **grünes CUDA** beim Tiling deutlich davonzieht (`2.055`, `6.883`, `7.949` GFLOPS).
- **Stufe 5** verliert auf den GPUs wieder etwas Leistung, weil DPC++ Specialization Constants im CUDA-Backend emuliert.

`[Taste T zweimal → Transfer-Ansicht]`
Noch ein schneller Blick auf den Datentransfer bei `n = 2048`: Auf der CPU liegt er bei 1 %. Je schneller aber die GPU wird, desto stärker bremst der PCIe-Bus — auf der **H100** macht der Transfer bereits **74 % der Kernelzeit** aus!

### 4.2 Ergebnis 2 — 2D-Stencil (`15:50–16:35`)

`[Klick · P_RES3: 2D-Stencil]`
Beim speichergebundenen **2D-Stencil** — jetzt wie angekündigt in GB/s statt GFLOPS — dreht sich das Bild komplett:
**Stufe 1 (`malloc_shared`)** bricht auf der H100 um massive **74 %** ein (`410` statt `1.553` GB/s), weil die automatische Migration über 100 Zeitschritte bremst. Buffer kosten ebenfalls `43 %`. Der klare Sieger ist hier nicht Tiling, sondern **Stufe 3 (`W = 16`) im globalen Speicher**: Auf der H100 springt SYCL auf **`1.931` GB/s** und schlägt natives CUDA (`1.910`) — und selbst im lokalen Speicher liegt SYCL (`1.238`) deutlich vor CUDA (`762`). Das Problem entscheidet also, welche Stufe gewinnt.

### 4.2 Ergebnis 3 — Reduktion (`16:35–17:20`)

`[Klick · P_RES4 Ansicht 1: Reduktion]`
Bei der **Reduktion** sehen wir das drastischste Ergebnis direkt links bei **Atomic**: Grünes CUDA erreicht `142` bis `202` GB/s, während SYCL mit `atomic_ref<float>` auf **`0,01` bis `0,03` GB/s** abstürzt — auf der H100 sind das **39 Sekunden statt 1,9 Millisekunden**, Faktor 20.500! Ursache im erzeugten PTX-Code: CUDA nutzt eine einzige Hardware-Instruktion (`atom.global.add.f32`), DPC++ dagegen erzeugt eine langsame Compare-and-Swap-Schleife.

Erst die **Baumreduktion** (Stufe 3/4) und **Stufe 5** holen massiv auf: Auf RTX und L40S erreicht Stufe 5 mit `370` bzw. `715` GB/s nahezu CUDA (`407` bzw. `726`). Auf der H100 bleibt SYCL dagegen mit `564` GB/s weit hinter CUDA (`2.149`) zurück.

### 4.2 Gesamtvergleich CUDA (F3) & Portabilität (F2) (`17:20–18:35`)

`[Klick · P_RES4 Ansicht 2: Gesamtvergleich CUDA]`
Alle sechs Benchmarks relativ zur grünen **`100 % = CUDA`-Linie** zeigen das klare Gesamtbild zu **F3**: Im globalen Speicher — Matmul und Stencil — liegt SYCL bei `97` bis `108 %`, bei Stencil lokal sogar bei `162 %`. Die Sprachabstraktion SYCL selbst kostet also **nichts**! Die Rückstände sitzen gezielt im **DPC++-PTX-Backend** beim Local-Memory-Tiling (`69–80 %`) und vor allem bei den Float-Atomics (`28 %` und `5 %`).

`[Klick · P_F2: Performance-Portabilität CPU & GPUs]`
Und direkt daneben das Gegenstück zu **F2** über unsere CPU (schraffiert) und alle drei GPUs: Mit festem **`T = 16`** erreichen alle GPUs `100 %` und die CPU `88 %` — hervorragende **`PP = 0,97`**. Das CPU-Optimum **`T = 64`** bricht dagegen auf allen drei GPUs ab (`PP = 0,00`). **Stufe 5** fängt das per `get_info` sauber ab und erreicht ganz ohne Crash **`PP = 0,94`**.

### 4.3 Synthese: Antworten auf F1–F3 (`18:35–19:20`)

Damit lassen sich alle drei Forschungsfragen klar beantworten:

`[Klick · Antwort F1]`
**F1:** SYCL liefert einen fein abgestuften Baukasten — Stufe 1 löst die Herstellerbindung sofort mit einem einzigen Binary, Stufen 2 bis 5 skalieren stufenlos von bequemem `malloc_shared` bis zur vollen Hardwarekontrolle.

`[Klick · Antwort F2]`
**F2:** Funktional laufen die Stufen portabel über CPU und GPUs hinweg — aber echtes Tuning bleibt nötig, weil harte Hardwarelimits (`T = 64`) und die optimale Stufe je Problemklasse gerätespezifisch bleiben.

`[Klick · Antwort F3]`
**F3:** Im globalen Speicher erreicht SYCL `81` bis `108 %` von CUDA — die Abstraktion selbst ist kostenlos, Einbrüche entstehen gezielt im DPC++-PTX-Backend.

### 4.4 Reserve: Drei Erkenntnisse (`19:20–19:45`, **optional — keine Folie**)

> Nur sagen, wenn noch Zeit übrig ist — noch auf der F3-Folie, vor dem Klick zu „Vielen Dank!". Steht auch in den Sprechernotizen von „Antwort auf F3".

Zum Schluss drei Erkenntnisse zum Mitnehmen:

Erstens: *„Einmal schreiben, überall ausführen"* hält SYCL für die **funktionale Korrektheit** zu 100 Prozent ein.

Zweitens: SYCL vereinheitlicht die **Schnittstelle**, nicht die Physik der Hardware — Speichermodell und Gruppengrößen bleiben Entwickleraufgabe.

Und drittens: Auf den letzten Metern entscheiden **Compiler-Backends und Codeerzeugung** über den Abstand zu CUDA — der nächste spannende Schritt wären AdaptiveCpp und Messungen auf einer AMD MI300A.

### Schluss

`[Klick · Vielen Dank!]`
Vielen Dank für eure Aufmerksamkeit — ich freue mich auf eure Fragen!
