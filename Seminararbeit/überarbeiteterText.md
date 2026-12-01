# Vortragsnotizen & Lernleitfaden: SYCL — Ein C++-Quellcode für jede Hardware?

> **Zielzeit:** ca. **20:00 Minuten**
> **Aufbau dieser Notizen:** Jeder **fette Stichpunkt** ist das, was du mindestens sagen solltest. Direkt darunter steht die **ausführliche Erklärung (Hintergrund & Analogien)** — so kannst du beim Üben alles wirklich verstehen und im Vortrag flexibel entscheiden, wie tief du bei jedem Punkt reingehst.
> **Steuerung (`sycl_praesentation.html`):** `[Klick]` / `→` / `Space` = weiter · `←` = zurück · `[Taste T]` = Ansicht umschalten · `[Taste P]` = Referentenfenster

---

## Abschnitt 1 · Einstieg, Problemstellung & Forschungsfragen (`00:00–04:00` · 4:00 Min)

### 1.1 Story-Einstieg (Cold Open) (`00:00–01:15`)

`[Klick · SW0 · finger.png]`
- **Direkter Einstieg ins Gedankenexperiment: Hallo zusammen — stellt euch vor, ihr seid ein Softwareentwickler mit einer rechenintensiven Simulation.**
  - *Ausführliche Erklärung:* Mit dem Finger-Bild holst du das Publikum direkt ab („Ihr selbst seid jetzt der Entwickler“). Eure Simulation dauert auf der normalen CPU viel zu lange — Stunden statt Sekunden. Also wollt ihr massiv beschleunigen und Grafikkarten (GPUs) einsetzen, weil die tausende Rechenkerne gleichzeitig beschäftigen können.

`[Klick · SW1 · Grafikkarte.png]`
- **Entscheidung für NVIDIA & CUDA: Ihr kauft NVIDIA-Grafikkarten und schreibt euren gesamten Code in CUDA.**
  - *Ausführliche Erklärung:* NVIDIA ist der Platzhirsch im GPU-Computing und **CUDA** der De-facto-Standard mit riesigem Ökosystem und top Leistung. Ihr investiert Wochen oder Monate, portiert eure Simulation sauber nach CUDA — und am Anfang läuft alles wunderbar und rasend schnell.

`[Klick · SW2 · jensen_happy.png]`
- **Jensen Huang freut sich: Ihr steckt jetzt fest im NVIDIA-Ökosystem.**
  - *Ausführliche Erklärung:* Der lockere Lacher mit dem Daumen-hoch-Bild von NVIDIA-Chef Jensen Huang macht das eigentliche Geschäftsmodell sichtbar: Sobald euer Code in CUDA geschrieben ist, seid ihr als Kunde extrem schwer wieder loszuwerden. Egal wie teuer die nächste GPU-Generation wird oder welche Hardware euer Rechenzentrum als Nächstes anschafft — ihr hängt an NVIDIA.

`[Klick · SW3 · AMDGrafikkarte.png]`
- **Hardwarewechsel: Bei der nächsten Beschaffung wollt ihr stattdessen auf eine AMD-Grafikkarte wechseln.**
  - *Ausführliche Erklärung:* Gründe dafür gibt es in der Praxis genug: NVIDIA-Karten sind extrem teuer oder schlicht nicht lieferbar, euer Rechenzentrum baut einen neuen Cluster mit AMD-Beschleunigern (z. B. Radeon PRO oder Instinct MI300) — oder ihr wollt einfach unabhängig von einem einzigen Hersteller bleiben.

`[Klick · SW4 · AMDError.png]`
- **Die Wand: Ihr baut die AMD-Karte ein — und euer Code läuft überhaupt nicht!**
  - *Ausführliche Erklärung:* Genau hier knallt es in der Praxis: CUDA ist rein proprietär für NVIDIA. Auf einer AMD-GPU lässt sich euer Code weder ausführen noch einfach neu übersetzen. Für **AMD** bräuchte man statt CUDA nämlich **HIP**, für **Intel** wiederum **Level Zero** und für **normale CPUs** wieder etwas anderes wie **OpenMP** oder **OpenCL**.

---

### 1.2 Problemstellung & Lösungsidee SYCL (`01:25–02:55`)

`[Klick · 1.2 Ausgangslage, großes Architektur-Diagramm]`
- **Architektur-Bild erklären: Oben CUDA-Quellcode, darunter `nvcc`, unten trägt genau eine einzige Verbindung (NVIDIA).**
  - *Ausführliche Erklärung:* Die drei gekappten roten Verbindungen zu AMD (HIP), Intel (Level Zero) und CPU (OpenCL/OpenMP) zeigen den Kern der Ausgangslage. Wichtig als Überleitung: Diese Fehlermeldung ist nur das Symptom — dahinter steckt ein **Dilemma, aus dem auch die naheliegenden Auswege nicht sauber herausführen**.

`[Klick · Karte 01: Herstellerbindung]`
- **01 · Herstellerbindung (Vendor Lock-in): Bleibt man bei CUDA, wird ein Hardwarewechsel zur Neuentwicklung.**
  - *Ausführliche Erklärung:* Entscheidend ist nicht ein kurzer Fehler beim Übersetzen, sondern die strategische Konsequenz: Eure Hardwarewahl steht dauerhaft fest. Wenn in zwei Jahren ein neuer Supercomputer oder ein günstigerer Anbieter andere GPUs hat, reicht kein simples Neu-Kompilieren — große Teile der Software müssen neu entwickelt und neu getestet werden.

`[Klick · Karte 02: Mehrfache Codebasen]`
- **02 · Mehrfache Codebasen (Ausweg 1): Schreibt man den Code für jeden Hersteller nativ (CUDA + HIP), zahlt man alles doppelt.**
  - *Ausführliche Erklärung:* Der erste Reflex vieler Entwickler ist: „Dann schreiben wir die rechenintensiven Kernels eben zweimal — einmal in CUDA und einmal in HIP.“ Das umgeht zwar den Lock-in, erzeugt aber ein Wartungsproblem: Jede Optimierung muss zweimal eingebaut werden, jeder Bug muss zweimal gesucht werden, und über die Monate driften beide Versionen fast zwangsläufig auseinander (Code-Drift).

`[Klick · Karte 03: Offene Alternativen]`
- **03 · Offene Alternativen (Ausweg 2): Bisherige Standards zwingen zu einem Kompromiss zwischen Abstraktion und Kontrolle.**
  - *Ausführliche Erklärung:* Der zweite Reflex ist: „Dann nehmen wir halt einen offenen Standard!“ Doch bisher landete man zwischen zwei Extremen:
    - **OpenCL** läuft zwar auf fast jeder Hardware, ist aber extrem hardwarenah und sperrig — selbst ein simples Programm braucht dutzende Zeilen Verwaltungs- und Boilerplate-Code (Kontext, Plattform, Kompilieren von Kernel-Strings zur Laufzeit).
    - **OpenMP** (Pragmas über Schleifen) ist das andere Extrem: sehr bequem mit wenigen Zeilen, lässt aber kaum feingranulare Kontrolle über Speicherhierarchie (wie On-Chip Local Memory) und genaue Thread-Ausführung auf GPUs.

`[Klick · SYCL ersetzt CUDA]`
- **Die Lösung heißt SYCL: ein offener Standard (Khronos Group) auf Basis von ganz normalem Standard-C++17 für heterogene Hardware.**
  - *Ausführliche Erklärung:*
    - **Khronos Group:** Das ist dasselbe gemeinnützige Industriekonsortium, das auch OpenGL, Vulkan und OpenCL pflegt — also kein Einzelhersteller-Standard.
    - **Standard-C++17:** Kein Dialekt mit eigener Dateiendung wie `.cu` — man nutzt reguläre C++-Klassen, Templates und Lambdas.
    - **„Heterogen“ einfach erklären:** Gegenteil von „homogen“ — bedeutet schlicht „unterschiedlich“. Man schreibt **einen** C++-Quellcode und kann ihn auf völlig unterschiedlichen Geräten (NVIDIA, AMD, Intel, CPUs, theoretisch FPGAs) ausführen.
    - **SYCL-Implementierungen zwischen Code und Hardware:** SYCL ist nur die *Spezifikation* (wie ein Vertrag). Umgesetzt wird er durch Compiler/Laufzeiten — vor allem **DPC++** von Intel (Basis meiner Messungen) und **AdaptiveCpp** von der Uni Heidelberg. Beide erfüllen denselben Standard und übersetzen denselben Code automatisch auf das jeweilige Ziel-Backend (CUDA, HIP, Level Zero, OpenCL/CPU).
    - **Klassischer Einsatzbereich:** Besonders wertvoll für **Großrechenzentren / HPC**, deren Hardware sich alle paar Jahre bei der nächsten Ausschreibung ändert (heute NVIDIA, morgen AMD oder Intel).

---

### 1.3 Titelfolie & Forschungsfragen (`02:45–04:00`)

`[Klick · Titelfolie]`
- **Titel-Drop & Leitfrage: Genau darum geht es in meinem Vortrag — *SYCL: Ein C++-Quellcode für jede Hardware?***
  - *Ausführliche Erklärung:* Nach dem Story-Einstieg und der Lösungsidee SYCL setzt die Titelfolie den perfekten dramaturgischen Punkt: Wer du bist, worum es im Master-Seminar geht, und die zentrale Leitfrage — ob SYCL in der Praxis wirklich nicht nur überall *läuft*, sondern auch **schnell** läuft. Daraus leitest du direkt deine drei konkreten Forschungsfragen ab.

`[Klick · F1]`
- **F1 (Konzepte & Problemlösung): Welche Konzepte bietet SYCL für eine schrittweise Portierung — und wie führen sie aus dem Dilemma heraus?**
  - *Ausführliche Erklärung:* Hier geht es um das **Programmiermodell** selbst. Wie steigt man minimal-invasiv ein, und welche Werkzeuge schaltet man Schritt für Schritt dazu, um vom einfachen Einstieg bis zur vollen Hardwarekontrolle zu kommen?

`[Klick · F2]`
- **F2 (Performance-Portabilität): Welche Stufen laufen unverändert auf CPU & GPUs — und wo muss man doch wieder die Hardware beachten?**
  - *Ausführliche Erklärung:* Der wichtige Unterschied zwischen **funktionaler Portabilität** („läuft überall korrekt durch“) und **Performance-Portabilität** („läuft überall auch nah am Optimum“). Laufen dieselben Einstellungen auf CPU und GPU, oder knallt es irgendwo an harten Hardwarelimits?

`[Klick · F3]`
- **F3 (Vergleich gegen CUDA): Wie nah kommt portables SYCL auf NVIDIA-GPUs an natives CUDA — und woher kommen Unterschiede?**
  - *Ausführliche Erklärung:* Die entscheidende Praxisfrage für jeden Skeptiker: Zahle ich für die Portabilität von SYCL einen dauerhaften „Abstraktions-Steuer“-Verlust — oder ist die Sprache SYCL selbst kostenlos, und mögliche Unterschiede entstehen erst im darunterliegenden **Compiler-Backend** (bei mir: DPC++ → PTX)?

---

## Abschnitt 2 · Methodik & Versuchsaufbau (`04:00–06:00` · 2:00 Min)

`[Klick · 3 Fallbeispiele groß]`
- **Drei bewusst gegensätzliche Fallbeispiele implementiert: Matrixmultiplikation, 2D-Stencil und Reduktion.**
  - *Ausführliche Erklärung:* Warum drei und nicht nur eins? Weil sich Hardware-Optimierungen je nach Flaschenhals völlig gegensätzlich verhalten:
    1. **Matrixmultiplikation (`C = A · B`, `n = 2048`):** **Rechengebunden (compute-bound).** Jeder geladene Zahlenwert wird extrem oft wiederverwendet (`2 · n³` Rechenoperationen auf nur `3 · n²` Zahlen). Hier sind die Rechenwerke der Engpass.
    2. **2D-Stencil (Wärmeleitung, 5-Punkt-Jacobi über 100 Zeitschritte, `n = 8192`):** **Speichergebunden (memory-bound).** Pro Gitterpunkt werden 4 Nachbarn gelesen, gemittelt (`0,25 · (oben + unten + links + rechts)`) und 1 Wert geschrieben — kaum Rechenarbeit, der Speicherbus ist der Engpass.
    3. **Reduktion (`2²⁶ ≈ 67 Mio.` Zahlen auf eine einzige Summe):** **Synchronisations- und speichergebunden.** Jede Zahl wird genau 1× gelesen und addiert, am Ende müssen aber Millionen parallele Ergebnisse sauber auf **eine einzige Variable** zusammengeführt werden — hier ist die Synchronisation zwischen Threads der Engpass.

`[Klick · 5 Portierungsstufen]`
- **Jedes Beispiel in 5 aufeinander aufbauende Stufen unterteilt — von einfach nach hardwarenah.**
  - *Ausführliche Erklärung:* Statt nur „naiv vs. voll optimiert“ zu vergleichen, isoliert jede Stufe genau **ein neues SYCL-Konzept**:
    - **Stufe 1:** Queue, Kernel, `parallel_for` (automatischer gemeinsamer Speicher)
    - **Stufe 2 / 2b:** Explizite Speichertrennung (VRAM + `memcpy` bzw. Buffer/Accessoren)
    - **Stufe 3:** Eigene Work-Groups (`nd_range`), noch im globalen Speicher
    - **Stufe 4:** Lokaler On-Chip-Speicher + Barriere (Tiling / Baumreduktion)
    - **Stufe 5:** Geräteanpassung zur Laufzeit (`get_info` + Specialization Constants)

`[Klick · SYCL- & CUDA-Matrix]`
- **Jede Stufe in SYCL (schwarz) umgesetzt — und 1:1 in nativem CUDA (grün) als direkte Referenz.**
  - *Ausführliche Erklärung:* Nur durch den fairen 1:1-Vergleich (gleicher Algorithmus, gleiche Parameter) lässt sich F3 seriös beantworten.
  - **Wichtiges Detail bei Reduktion (Stufe 3: „mit St. 4“):** Bei der Reduktion fallen Stufe 3 und 4 zusammen. *Warum?* Weil eine eigene Gruppengröße allein dort nichts bringt — jeder Thread liest seine eigenen Zahlen ohne Nachbar-Überlappung und hämmert trotzdem per Atomic auf dieselbe Summe. Erst zusammen mit dem lokalen Speicher (Stufe 4) fasst die Gruppe intern zusammen und senkt die Atomics von ~1 Million auf 4.096.

`[Klick · 4 Zielgeräte]`
- **Ausführung auf 4 völlig unterschiedlichen Zielgeräten mit ein und demselben SYCL-Binary (DPC++ 7.2).**
  - *Ausführliche Erklärung:* Kein Umschreiben, kein Neukompilieren zwischen CPU und GPU auf demselben Rechner — nur die Geräteauswahl wechselt!
    - **Lokal (Arbeitsplatzrechner):** **AMD Ryzen 5 5600X** (6-Kern-CPU, OpenCL-Backend) + **NVIDIA GeForce RTX 5060 Ti** (16 GB, Consumer-GPU).
    - **DACHS-Cluster (HS Esslingen):** **NVIDIA L40S** (Rechenzentrums-GPU mit GDDR6) + **NVIDIA H100** (80 GB **HBM3**, HPC-Flaggschiff mit ~3× so viel Speicherbandbreite wie L40S).

`[Klick · Zuordnung F1–F3]`
- **Direkte Verankerung der Forschungsfragen in der Matrix: Stufen → F1 · Geräte → F2 · SYCL vs. CUDA → F3.**
  - *Ausführliche Erklärung:* Das gibt dem Publikum eine glasklare Landkarte für die nächsten 14 Minuten: Jede Dimension unserer Messmatrix beantwortet genau eine der drei Forschungsfragen.

`[Klick · Fokus-Zoom auf Matrixmultiplikation × Stufe 1–5]`
- **Überleitung in den Werkzeugkasten: Wir gehen jetzt die 5 Konzepte am roten Faden der Matrixmultiplikation durch.**
  - *Ausführliche Erklärung:* Damit die Konzepte nicht abstrakt bleiben, schauen wir uns jede Stufe erst als einfaches Bild und dann direkt am echten Matrixmultiplikations-Code an.

---

## Abschnitt 3 · Werkzeugkasten: Stufen 1 bis 5 (`06:00–14:00` · 8:00 Min)

### 3.1 Stufe 1 — Queue, Kernel & `parallel_for` (`06:00–07:40`)

`[Klick · Zoom in Stufe 1 · Host]`
- **Unterscheidung Host vs. Gerät: Der Host ist immer die CPU, auf der das Programm startet.**
  - *Ausführliche Erklärung:* Jedes SYCL-Programm beginnt wie jedes normale C++-Programm auf der CPU — dem **Host**.

`[Klick · Hauptprogramm]`
- **Im Host läuft ganz regulär eure `main()`-Funktion.**
  - *Ausführliche Erklärung:* Dort bereitet ihr Daten vor, steuert den Ablauf, messt Zeiten und prüft Ergebnisse.

`[Klick · Queue & Kernel]`
- **Über eine `sycl::queue` reichen wir den Kernel als normales C++-Lambda ein.**
  - *Ausführliche Erklärung:* Eine Queue kennt jeder aus Algorithmen & Datenstrukturen als Warteschlange für Aufträge. Das Besondere in SYCL (**Single-Source**): Host-Code und Geräte-Code stehen in **derselben `.cpp`-Datei**, der Kernel ist einfach eine normale C++-Lambda-Funktion `[=](...) { ... }`.

`[Klick · Gerät & Work-Items]`
- **Die Queue delegiert den Kernel ans Zielgerät — tausende Work-Items arbeiten parallel.**
  - *Ausführliche Erklärung:* Das Zielgerät kann eine GPU oder auch wieder die CPU sein. Jedes kleine Kästchen rechts ist ein **Work-Item** — bei der Matrixmultiplikation berechnet genau ein Work-Item genau ein Feld `C[i, j]` der Ergebnismatrix. Bei `n = 2048` sind das über **4 Millionen Work-Items**.

`[Klick · Konzept wandert links + Stufe 1 Code]`
- **Minimal-invasiver Code-Umbau: `sycl::queue q;` + `q.parallel_for(sycl::range<2>{n, n}, ...)` ersetzen die zwei äußeren Schleifen.**
  - *Ausführliche Erklärung:*
    - **`sycl::range<2>{n, n}` verständlich erklären:** `<2>` heißt 2-dimensional (Zeilen × Spalten), `{n, n}` heißt `n` Zeilen mal `n` Spalten = `n · n` parallele Work-Items. Jedes Work-Item bekommt automatisch seine eigene 2D-Koordinate `sycl::id<2> idx` (`i = idx[0]`, `j = idx[1]`).
    - Die eigentliche Rechenschleife über `k` bleibt **Zeile für Zeile identisch** zu normalem C++!
    - `.wait()` sorgt dafür, dass der Host wartet, bis alle Work-Items fertig sind.
    - *Wichtige Einschränkung von `range`:* Wir nennen nur die Gesamtgröße — wie die Work-Items intern gruppiert werden, entscheidet noch komplett die Laufzeit. Und beim Speicher nutzen wir hier im Hintergrund `malloc_shared` (automatisch verwalteter Speicher), was uns direkt zu Stufe 2 bringt.

---

### 3.2 Stufe 2 (& 2b) — Speichermodell (`07:40–09:20`)

`[Klick · Stufe 2 Konzept zentriert]`
- **Getrennte Speicherwelten: Host-RAM (CPU) und VRAM (GPU) sind über den PCIe-Bus getrennt — SYCL bietet zwei Wege: USM und Buffer.**
  - *Ausführliche Erklärung:* Bei einer diskreten Grafikkarte kann die GPU nicht direkt schnell im Host-RAM rechnen und die CPU nicht im GPU-VRAM. Daten müssen über PCIe rüber. SYCL bietet dafür drei praktische Stufen:
    1. **Stufe 1 · USM `shared` (`malloc_shared`):** Wie ein gemeinsamer C++-Zeiger. Der Treiber verschiebt Speicherseiten automatisch im Hintergrund hin und her. Extrem bequem — versteckt aber die tatsächlichen Transferkosten (besonders schmerzhaft bei speichergebundenen Problemen!).
    2. **Stufe 2 · USM `device` (`malloc_device`):** Daten liegen **fest** im schnellen GPU-VRAM. Der Host darf nicht direkt zugreifen; wir kopieren Eingaben (`hA`, `hB`) und Ergebnis (`hC`) explizit per `q.memcpy` hin und zurück. Volle Kontrolle, Transfers sind exakt trennbar und messbar.
    3. **Stufe 2b · Buffer & Accessor:** Ein `sycl::buffer` kapselt die Daten wie ein Container. Über **Accessoren** (`read_only`, `write_only`) sagt jeder Kernel an, was er braucht — die SYCL-Laufzeit baut daraus automatisch einen **Abhängigkeitsgraphen** und übernimmt alle Kopien selbst.

`[Klick · Konzept links + Code USM Device]`
- **USM Device im Code: `malloc_device` reserviert im VRAM, `q.memcpy` kopiert hin und nach dem Kernel wieder zurück.**
  - *Ausführliche Erklärung:* Man sieht im Code sofort, wo die Grenzen zwischen Transfer und Rechnung liegen. Gerade für Benchmarks und reale Anwendungen weiß man exakt, wann der PCIe-Bus beansprucht wird.

`[Taste T · Code Buffer & Accessor]`
- **Buffer im Code (Stufe 2b): `sycl::buffer` + `sycl::accessor` im `q.submit`-Block — der Destruktor kopiert `C` automatisch zurück.**
  - *Ausführliche Erklärung:* Sobald der geschweifte Scope `{ ... }` verlassen wird, zerstört C++ den Buffer — und erst in diesem Moment sorgt SYCL garantiert dafür, dass die Ergebnisse zurück im Host-Vektor `hC` liegen. Sehr elegant (RAII-Prinzip aus modernem C++), aber wie wir gleich in den Messungen sehen, oft spürbar langsamer, wenn der Buffer pro Lauf neu angelegt oder zurückkopiert wird.

---

### 3.3 Stufe 3 — Eigene Work-Groups (`09:20–10:55`)

`[Klick · Stufe 3 Konzept zentriert]`
- **Dasselbe Gerät-Bild wie Stufe 1 — aber die losen Work-Items sind jetzt in feste Work-Groups (`WG 1`, `WG 2`) aufgeteilt.**
  - *Ausführliche Erklärung:*
    - **Die natürliche Publikumsfrage direkt vorwegnehmen:** *„Wenn sowieso alle Work-Items parallel laufen, wozu braucht man dann überhaupt noch Gruppen?“*
    - **Antwort:** Ohne Work-Groups (Stufe 1 & 2 mit `sycl::range`) sind Work-Items **Einzelkämpfer** — die Laufzeit teilt sie irgendwie auf (oft ungünstige, längliche Streifen), ohne das 2D-Zugriffsmuster der Matrix zu kennen.
    - Mit eigenen **Work-Groups (`W × W`, z. B. `16 × 16`)** garantieren wir: Alle Work-Items einer Gruppe laufen **gleichzeitig auf derselben Recheneinheit** (auf der GPU ein Thread-Block auf einem SM, auf der CPU ein Thread auf einem Kern).
    - **Sofortiger Gewinn schon *ohne* lokalen Speicher:** Weil die Nachbar-Work-Items jetzt direkt nebeneinander auf demselben SM sitzen, teilen sie sich automatisch dessen **Hardware-L1-Cache** (16 Threads einer Zeile brauchen dieselbe Zeile aus `A`, 16 Threads einer Spalte dieselbe Spalte aus `B`) und greifen sauber nebeneinander auf den Speicher zu (*Memory Coalescing*).

`[Klick · Konzept links + nd_range Code]`
- **Im Code: Wechsel von `sycl::range` auf `sycl::nd_range<2>{{np, np}, {W, W}}` — Rechnung bleibt bewusst im globalen Speicher.**
  - *Ausführliche Erklärung:*
    - `np` rundet `n` auf ein Vielfaches von `W` auf (weil SYCL verlangt, dass die Gesamtgröße sauber durch die Gruppengröße teilbar ist); überzählige Threads am Rand steigen per `if (i >= n || j >= n) return;` sofort aus.
    - **Warum ist Stufe 3 noch kein Tiling?** Weil wir wissenschaftlich **sauber trennen** wollen, was allein die richtige Blockgröße bringt (und wie wir gleich sehen, verdoppelt allein dieser Schritt die Leistung auf der L40S und hebt den H100-Stencil auf 100 % CUDA!). Gleichzeitig ist die explizite Work-Group die zwingende Voraussetzung für Stufe 4.

---

### 3.4 Stufe 4 — Lokaler Speicher & Tiling (`10:55–12:30`)

`[Klick · Stufe 4 Konzept zentriert]`
- **Wieder exakt dasselbe Gerät-Bild — jetzt bekommt jede Work-Group innen eine `group_barrier` und eigenen `Local Memory` (`tileA`, `tileB`).**
  - *Ausführliche Erklärung:*
    - **Nahtlose Brücke zu Stufe 3:** In Stufe 3 haben wir uns noch darauf verlassen, dass der automatische Hardware-L1-Cache die Nachbarzugriffe abfängt. In Stufe 4 machen wir aus jeder Work-Group ein **echtes Team** und übernehmen das Zwischenspeichern selbst im ultraschnellen **On-Chip Local Memory** direkt auf der Recheneinheit.
    - **Anschauliche Analogie:** Statt dass 16 Nachbarn einzeln zum Supermarkt (langsames VRAM) fahren, gehen sie **einmal gemeinsam** einkaufen und legen alles auf den gemeinsamen Küchentisch (**Local Memory**).
    - **Die 3 Phasen des Work-Group Tilings:**
      1. **Kachel laden:** Alle Work-Items der Gruppe laden gemeinsam eine kleine `T × T`-Kachel aus `A` (`tileA`) und eine aus `B` (`tileB`) aus dem VRAM in ihren Local Memory.
      2. **Warten (`group_barrier`):** Weil Threads innerhalb einer Gruppe nicht exakt im Gleichschritt laufen, hält eine Barriere alle an, bis wirklich jeder seinen Teil geladen hat.
      3. **Lokal rechnen (+ 2. Barriere):** Jetzt rechnet jedes Work-Item seine Teilsumme nur noch blitzschnell aus `tileA` und `tileB` weiter — gefolgt von einer zweiten Barriere, damit niemand die nächste Kachel drüberschreibt, während Nachbarn noch rechnen.
    - **Effekt:** Der langsame globale VRAM-Verkehr sinkt um den **Faktor `T`** — bei `T = 16` sechzehnmal weniger Hauptspeicherzugriffe!

`[Klick · Konzept links + Tiling-Code]`
- **Im SYCL-Code: `sycl::local_accessor<float, 2>` reserviert `tileA` & `tileB`, zwei `sycl::group_barrier`-Aufrufe synchronisieren.**
  - *Ausführliche Erklärung:* Man braucht jetzt den ausführlichen `q.submit([&](sycl::handler& h) { ... })`-Block, weil `local_accessor` an den Command-Group-Handler `h` gebunden wird. Das Prinzip ist 1:1 identisch zu `__shared__` + `__syncthreads()` in CUDA — nur eben portabel in Standard-C++.

---

### 3.5 Stufe 5 — Hardwarelimits & Laufzeit-Anpassung (`12:30–14:00`)

`[Klick · Stufe 5 Hardwarelimits zentriert]`
- **Das Portabilitäts-Dilemma fester Kachelgrößen: Das CPU-Optimum `T = 64` crasht auf jeder getesteten GPU sofort!**
  - *Ausführliche Erklärung:*
    - `T = 8` (64 Work-Items): etwas klein, verschenkt Potenzial.
    - **`T = 16`** (256 Work-Items): Sweet Spot auf unseren GPUs.
    - `T = 32` (1.024 Work-Items): genau am Hardware-Limit der GPUs.
    - **`T = 64`** (**4.096 Work-Items** pro Gruppe!): Auf der AMD-CPU am schnellsten (große Caches, 179 GFLOPS) — aber **jede getestete GPU erlaubt maximal 1.024 Work-Items pro Work-Group** → das Programm stürzt beim Start sofort ab!
    - **Kernbotschaft für F2:** Ein fester Compile-Time-Wert kann also nicht gleichzeitig optimal für CPU und sicher für GPUs sein.

`[Klick · Konzept links + get_info Code]`
- **Lösung in Stufe 5: Hardware zur Laufzeit per `get_info` abfragen, gültige Kandidaten kurz anmessen, Sieger als Specialization Constant übergeben.**
  - *Ausführliche Erklärung:*
    1. **`d.get_info<...>`:** Liest zur Laufzeit `max_work_group_size` (z. B. 1.024 auf GPU) und `local_mem_size` aus und überspringt ungültige Größen wie `T = 64` per `continue` — Abstürze sind sauber ausgeschlossen (plus `try/catch` + Async Handler als Sicherheitsnetz).
    2. **Kurzes Auto-Tuning:** Die verbleibenden erlaubten Kandidaten (`8, 16, 32, …`) werden kurz angemessen, der schnellste gewinnt.
    3. **Specialization Constant (`set_specialization_constant`):** Übergibt den Laufzeit-Sieger `T` so an den Kernel, dass ein guter JIT-Compiler ihn wie eine Compile-Time-Konstante optimieren *könnte*. *(Wichtige Vorwegnahme für die Ergebnisse: Im DPC++-CUDA-Backend wird das leider emuliert, was später messbar Leistung kostet!)*

---

## Abschnitt 4 · Metriken, Ergebnisse, Synthese & Fazit (`14:00–20:00` · 6:00 Min)

### 4.1 Messmetriken (`14:00–14:40`)

`[Klick · Rauszoomen auf Gesamtübersicht]`
- **Kurzer Orientierungs-Stopp: Alle 5 Stufen stehen — jetzt gehen wir in die Messergebnisse.**
  - *Ausführliche Erklärung:* Nur 1 kurzer Satz zur Orientierung, bevor der harte Cut auf die Metriken kommt.

`[Klick · Harter Cut: 4.1 Messmetriken]`
- **Gemeinsame Basis: Stoppuhr `steady_clock` auf dem Host — 1. Lauf (JIT) getrennt, gewertet wird der Median aus 5 warmen Läufen.**
  - *Ausführliche Erklärung:*
    - **Warum 1. Lauf getrennt?** Beim allerersten Aufruf übersetzt der JIT-Compiler den Zwischencode (PTX) einmalig in nativen GPU-Maschinencode (SASS) — das kostet einige Millisekunden Startzeit. Danach läuft echter nativer Maschinencode ohne JIT-Overhead.
    - **Warum Median aus 5 Läufen?** Der mittlere Wert ist robust gegen einzelne System-Ausreißer.
- **Links · GFLOPS (Matrixmultiplikation): Milliarden Gleitkommarechnungen pro Sekunde — quasi die „km/h“ des Rechnens.**
  - *Ausführliche Erklärung:* Reine Millisekunden sagen ohne Matrixgröße wenig aus. Bei zwei `n × n`-Matrizen fallen exakt `2 · n³` Rechenoperationen (`n³` Multiplikationen + `n³` Additionen) an. Geteilt durch die gemessene Zeit `t` ergibt das **GFLOPS** (`je höher, desto schneller`). So lassen sich `n = 1024` und `n = 2048` sowie CPU und GPUs direkt vergleichen.
- **Rechts · GB/s (2D-Stencil & Reduktion): Effektive Speicherbandbreite — wie schnell kommen die Daten nach?**
  - *Ausführliche Erklärung:* Stencil und Reduktion rechnen fast nichts; die Rechenwerke warten auf den Speicher. GFLOPS wären dort irreführend (H100 sähe nach 1–2 % aus, obwohl der Speicher am Anschlag läuft!). Deshalb rechnen wir die **mindestens bewegten Bytes** aus (Stencil: jeder der `n²` Punkte 1× lesen + 1× schreiben × 4 Byte × 100 Schritte; Reduktion: `n × 4 Byte`) und teilen durch `t`. Schöner Bonus: GB/s kann man direkt mit dem **Datenblatt** vergleichen (z. B. RTX 5060 Ti: 448 GB/s Datenblatt → ~360 GB/s erreicht ≈ 80 % Auslastung!).
- **Merksatz:** *Eine Stoppuhr, zwei Umrechnungen — jedes Problem wird an dem gemessen, was es tatsächlich ausbremst.*

`[Klick · Rückzoom auf Gesamtübersicht]`
- **Überleitung zu den Ergebnissen: Starten wir mit der Matrixmultiplikation.**

---

### 4.2 Ergebnis 1 — Matrixmultiplikation (`14:40–15:50`)

`[Klick · Zoom in P_RES1: Matrixmultiplikation]`
- **Erste Orientierung in der Tabelle (`n = 2048`): Schwarz = SYCL, Grün direkt darunter = natives CUDA (in GFLOPS).**
  - *Ausführliche Erklärung:* Kurz ankündigen, dass wir vor dem Detailvergleich einmal kurz schauen, wo wir eigentlich herkommen (Stufe 0 auf 1 CPU-Kern).

`[Klick · Schwenk nach rechts: P_CPU · Vergleich mit einem CPU-Kern]`
- **Riesiger Grund-Speedup gegenüber 1 CPU-Kern (Stufe 0, `n = 1024`): bis zu 16.000× schneller auf der H100!**
  - *Ausführliche Erklärung:*
    - Klassisches sequentielles C++ auf 1 CPU-Kern braucht **4 bis 7 Sekunden**.
    - SYCL auf der **H100**: **0,35 Millisekunden** (~**16.000× schneller**, L40S ähnlich).
    - **RTX 5060 Ti** (normale Gaming-GPU): **~3.200× schneller**.
    - **Ryzen 5 5600X** (alle 6 Kerne + SIMD-Vektoreinheiten, derselbe SYCL-Code!): schon **~360× schneller** als 1 Kern!
    - **Starkes Bild fürs Publikum:** *Was die H100 in **1 Sekunde** rechnet, bräuchte ein einzelner CPU-Kern rund **viereinhalb Stunden**.*

`[Klick · Schwenk zurück zur Matrixmultiplikation (P_RES1)]`
- **Punkt 1 · Stufe 2b (Buffer) fällt überall stark ab (H100: `4.811 → 2.468` GFLOPS).**
  - *Ausführliche Erklärung:* Weil jeder Lauf die Buffer-Verwaltung und implizite Transfers mitbezahlt (auf GPUs bis zu 64 % Verlust gegenüber USM Device).
- **Punkt 2 · Riesensprung von Stufe 2 → Stufe 3 (`16 × 16`-Work-Groups): L40S verdoppelt sich fast (`2.938 → 5.563` GFLOPS)!**
  - *Ausführliche Erklärung:* **Genau hier zahlt sich unser Stufe-3-Konzept aus!** Obwohl die Rechenschleife komplett unverändert bleibt, springt SYCL auf RTX (`1.110 → 1.595`, +44 %) und L40S (`2.938 → 5.563`, +89 %) massiv hoch — und zieht damit exakt mit CUDA gleich (`1.536` / `5.390` / `5.396`). *Warum?* Weil CUDA von Anfang an fest `16 × 16` nutzt, während SYCL in Stufe 2 eine suboptimale Blockform wählte. Erst `16 × 16` bringt sauberes L1-Cache-Sharing und Coalescing!
- **Punkt 3 · Stufe 3 vs. Stufe 4 (Tiling): Gewinnt auf Ryzen (`149`, Faktor 3!) und H100 (`6.348`), aber auf RTX & L40S bleibt SYCL in Stufe 3 schneller — während CUDA beim Tiling davonzieht (`2.055`, `7.114`, `8.001`).**
  - *Ausführliche Erklärung:* Hier sieht man erstmals den Unterschied im Compiler-Backend: Bei manuellem Local-Memory-Tiling erzeugt `nvcc` deutlich effizienteren Code (`69–80 %` erreicht SYCL hier nur). Auf der CPU dagegen bringt Tiling den größten Schub (von 51 auf 149 GFLOPS), weil die Kacheln perfekt in die CPU-Caches passen.
- **Punkt 4 · Stufe 5 verliert auf GPUs leicht (`6.348 → 5.497` auf H100), gewinnt aber auf der CPU (`176` GFLOPS mit `T = 64`) — und auch dynamisches CUDA verliert kräftig (`8.001 → 6.130`).**
  - *Ausführliche Erklärung:* Ein ganz wichtiges faires Ergebnis: Laufzeit-Flexibilität kostet **beide** Sprachen! Bei Matrixmultiplikation verliert das dynamische CUDA-Gegenstück sogar rund **30 %**, SYCL nur **5 bis 13 %** — gegen gleich flexibles CUDA erreicht SYCL starke **90 bis 96 %**!

`[Taste T zweimal → Transfer-Ansicht]`
- **Datentransfer bei `n = 2048`: Je schneller die GPU, desto mehr bremst PCIe — auf der H100 sind es bereits 74 % der Kernelzeit!**
  - *Ausführliche Erklärung:* Auf der CPU liegt der Transfer bei ~1 % (liegt eh im RAM). Auf der extrem schnellen H100 ist die Rechnung so blitzschnell fertig, dass das Hin- und Herkopieren über PCIe fast so lange dauert wie das Rechnen selbst — deshalb lohnt sich die GPU erst bei großen Problemen oder wenn Daten über viele Schritte auf der GPU bleiben.

---

### 4.2 Ergebnis 2 — 2D-Stencil (`15:50–16:35`)

`[Klick · P_RES3: 2D-Stencil]`
- **Komplett anderes Bild beim speichergebundenen Stencil (in GB/s): Bequeme Speichermodelle brechen brutal ein!**
  - *Ausführliche Erklärung:* Weil der Stencil kaum rechnet, gibt es keine Rechenzeit, hinter der sich Speicher-Overhead verstecken könnte. Auf der **H100 (HBM3 bis ~1,94 TB/s)** dauert ein Zeitschritt nur **0,26 ms** — jeder feste Overhead schlägt wie unter einem Brennglas durch:
    - **Stufe 1 (`malloc_shared`):** bricht auf der H100 um **−76 %** ein (`379` statt `1.562` GB/s; selbst CUDA fällt auf `423` GB/s) — die automatische Seitenmigration über 100 Schritte deckelt die H100 praktisch auf L40S-Niveau!
    - **Stufe 2b (Buffer):** kostet auf der H100 **−44 %** (wiederverwendet: `874` GB/s) bzw. bis zu **−60 %** (neu angelegt).
- **Klarer Sieger ist Stufe 3 (`W = 16`, globaler Speicher): H100 springt von `1.562` auf `1.938` GB/s (= 100 % von CUDA `1.931`)!**
  - *Ausführliche Erklärung:* Allein die selbst gewählte `16 × 16`-Gruppengröße holt auf der H100 die fehlenden 19 % zu CUDA komplett auf (`81 % → 100 %`). `W = 8` bricht dagegen auf `848` GB/s ein, `W = 32` fällt auf `1.575` GB/s — auf der H100 ist die Gruppengröße extrem sensibel!
- **Stufe 4 (Local Memory) schadet auf der H100 beiden — aber CUDA verliert viel stärker (`770` GB/s) als SYCL (`1.247` GB/s, SYCL +62 % schneller!).**
  - *Ausführliche Erklärung:*
    - *Warum verlieren beide gegen Stufe 3?* Ein 5-Punkt-Stencil hat nur 4 Nachbarn — der riesige **50-MB-L2-Cache** der H100 fängt das im globalen Speicher schon fast kostenlos ab. Das manuelle Halo-Laden (`324` statt `256` Werte, unkoalesziertes `k / 18`, Barriere) bremst auf der extrem schnellen H100 mehr als es hilft.
    - *Warum ist CUDA hier sogar 38 % langsamer als SYCL (und über alle 5 H100-Jobs < 1 % reproduzierbar)?* Gleicher Code, auf RTX (`300` vs. `297`) und L40S (`682` vs. `696`) gleichauf! Auf `sm_90` erzeugt **`nvcc 12.8`** anderen Maschinencode als **DPC++/LLVM + Treiber-JIT 13.2** (Occupancy-/Unrolling-Klippe — Indiz: CUDA Stufe 5 ohne festes Unrolling steigt sogar wieder auf `812` GB/s!).
- **Stufe 5 kippt SYCL auf `729` GB/s (−42 % gegen Stufe 4) unter CUDA (`812` GB/s).**
  - *Ausführliche Erklärung:* Anders als bei Matmul liegt der Einbruch hier klar im DPC++-Backend: DPC++ emuliert `specialization_id` 100× pro Lauf (+0,25–0,30 ms konstanter Overhead je Schritt; Variante mit/ohne Division fast identisch: `725` vs. `729` GB/s), während CUDA `B` kostenlos als Argument übergibt.
- **Kernaussage:** *Das Problem entscheidet, welche Stufe gewinnt — bei Matmul oft Tiling (Stufe 4), beim Stencil klar Stufe 3 im globalen Speicher!*

---

### 4.2 Ergebnis 3 — Reduktion (`16:35–17:20`)

`[Klick · P_RES4 Ansicht 1: Reduktion]`
- **Drastischstes Ergebnis der ganzen Arbeit (Stufen 1–2b, naives Atomic): SYCL stürzt auf `0,01–0,03` GB/s ab — Faktor 20.500 langsamer als CUDA!**
  - *Ausführliche Erklärung:* Auf der H100 braucht SYCL für 67 Millionen Zahlen **39 Sekunden** statt **1,9 Millisekunden** in CUDA (`142` bis `202` GB/s)!
  - **Ursache im erzeugten PTX-Code:** CUDA nutzt eine einzige Hardware-Instruktion (`atom.global.add.f32`), die der L2-Cache direkt ausführt. DPC++ dagegen emuliert `atomic_ref<float>` über eine **Compare-and-Swap-Schleife (CAS)**: *Wert lesen → addieren → versuchen zurückzuschreiben → wenn jemand anders schneller war, alles nochmal von vorn!*
- **Überraschendes Phänomen in Stufe 3/4 (Baumreduktion im lokalen Speicher): Je besser die GPU, desto *langsamer* wird SYCL (`404 → 208 → 111` GB/s)!**
  - *Ausführliche Erklärung:* Obwohl die Baumreduktion die Atomics von ~1 Million auf **4.096** senkt (1 pro Gruppe), passiert etwas völlig Kontra-Intuitives:
    - Auf der kleinen **RTX 5060 Ti** reicht das fast (`404` vs. `419` GB/s = 96 % von CUDA).
    - Auf der **L40S** halbiert sich SYCL auf `208` GB/s (CUDA steigt auf `744`), auf der **H100** halbiert es sich nochmal auf `111` GB/s (CUDA explodiert auf `2.125` GB/s!).
    - **Anschauliche Erklärung (*Kassen-Stau / quadratische Kollisionen*):** Alle 4.096 Gruppen müssen am Ende per CAS-Schleife auf **eine einzige Variable `sum`** addieren. Auf der kleinen RTX kommen die Gruppen eher nacheinander an. Auf der riesigen H100 (132 SMs) werden **hunderte Gruppen gleichzeitig fertig** und hämmern im selben Moment auf `sum` ein: 1 Gruppe gewinnt, 99 scheitern → 1 gewinnt, 98 scheitern → die Fehlversuche wachsen **quadratisch**! Mehr Recheneinheiten machen die schlechte CAS-Schleife also langsamer statt schneller!
- **Stufe 5 (weniger Gruppen per `get_info`, ~1.100 statt 4.096) holt massiv auf: L40S erreicht `715` GB/s (~99 % von CUDA `726`), H100 springt auf `564` GB/s (bleibt aber hinter CUDA `2.149`).**
  - *Ausführliche Erklärung:* Durch 4× weniger Gruppen sinkt der CAS-Stau drastisch — auf RTX (`370` vs. `407`) und L40S (`715` vs. `726`) ist SYCL fast auf CUDA-Niveau. Auf der extrem parallelen H100 reichen aber selbst ~1.100 CAS-Schleifen noch aus, um SYCL auf ~26 % von CUDA zu bremsen. *(In der Arbeit liegt die eingebaute `sycl::reduction` auf H100 bei ~892–1.020 GB/s, aber immer noch hinter CUB mit ~2.700 GB/s.)*

---

### 4.2 Gesamtvergleich CUDA (F3) & Portabilität (F2) (`17:20–18:35`)

`[Klick · P_RES4 Ansicht 2: Gesamtvergleich CUDA]`
- **Gesamtbild gegen die grüne `100 % = CUDA`-Linie (Antwort-Grundlage für F3): Die Sprache SYCL selbst kostet nichts!**
  - *Ausführliche Erklärung:*
    - **Globaler Speicher (Matmul & Stencil):** SYCL liegt bei **81 bis 104 %** (mit `W = 16` sogar **97 bis 104 %**), bei **Stencil lokal auf H100 sogar bei 162 %**! Das beweist: Die C++-Abstraktion von SYCL hat **keinen** grundsätzlichen Overhead.
    - **Wo sitzen die Rückstände?** Ganz gezielt im **DPC++-PTX-Backend**: beim Local-Memory-Tiling der Matrixmultiplikation (`69–79 %`) und dramatisch bei den emulierten Float-Atomics (`28 %` auf L40S, `5 %` auf H100).

`[Klick · P_F2: Performance-Portabilität CPU & GPUs]`
- **Performance-Portabilität über CPU (schraffiert) & alle 3 GPUs (Antwort-Grundlage für F2): `T = 16` top (`PP = 0,97`), `T = 64` crasht (`PP = 0,00`), Stufe 5 rettet alles (`PP = 0,94`).**
  - *Ausführliche Erklärung:*
    - Die Metrik **`PP`** (Pennycook-Performance-Portabilität, harmonisches Mittel zwischen 0 und 1) bestraft jeden Absturz sofort mit **`0,00`**.
    - **`T = 16`** ist ein starker Kompromiss: 100 % auf allen GPUs, 88 % auf der CPU → **`PP = 0,97`**.
    - **`T = 64`** ist auf der CPU Spitze (100 %), bricht aber auf allen drei GPUs ab (`4.096 > 1.024` Work-Items) → **`PP = 0,00`**.
    - **Stufe 5** fängt den Absturz per `get_info` sauber ab, wählt auf der CPU `T = 64` (100 %) und auf den GPUs passende Größen (87–95 %) → **`PP = 0,94`** ohne einen einzigen Crash!

---

### 4.3 Synthese: Antworten auf F1–F3 (`18:35–19:35`)

`[Klick · Antwort F1]`
- **F1 · Schrittweise statt alles auf einmal:**
  - *Ausführliche Erklärung:* Schon ein minimaler Umbau (Stufe 1) überwindet Herstellerbindung und mehrfache Codebasen mit einem einzigen C++-Quellcode für CPU und GPU. Wer mehr Leistung braucht, schaltet Kontrolle (Speichermodell, Work-Groups, Local Memory, Laufzeitwahl) stufenweise dazu.

`[Klick · Antwort F2]`
- **F2 · Läuft überall — aber nicht überall gleich schnell:**
  - *Ausführliche Erklärung:* Funktional hält SYCL das Versprechen zu 100 %. Für echtes Tempo bleiben aber harte Gerätegrenzen (`T = 64`) sowie die optimale Stufe je Problemklasse (Matmul → Tiling, Stencil → Stufe 3 `W = 16`, Reduktion → weniger Gruppen) hardware- und problemabhängig.

`[Klick · Antwort F3]`
- **F3 · SYCL bremst nicht — der Compiler entscheidet:**
  - *Ausführliche Erklärung:* Im globalen Speicher ist SYCL auf CUDA-Niveau — die Sprachabstraktion ist kostenlos. Große Rückstände entstehen gezielt in der Codeerzeugung des Compiler-Backends (DPC++ → PTX, v. a. Float-Atomics und Local-Memory-Tiling). Und dynamische Parameter (Stufe 5) kosten **beide** Sprachen — gegen gleich flexibles CUDA bleiben starke 86–96 %.

*(Optional, falls noch 20–30 s Zeit übrig sind — noch auf der Synthese-Folie vor dem letzten Klick):*
- **Ausblick in 1 Satz:** Nächste spannende Schritte wären der Vergleich mit **AdaptiveCpp** (anderer Compiler!) sowie Messungen auf einer **AMD MI300A**.

---

### Schluss (`19:35–20:00`)

`[Klick · Vielen Dank! + Methodik-Überblick]`
- **Bedanken & Diskussion eröffnen — der gesamte Methodik-Aufbau bleibt als Anker für Fragen stehen.**
  - *Ausführliche Erklärung:* „Vielen Dank für eure Aufmerksamkeit — ich habe euch hier nochmal unseren gesamten Aufbau stehen gelassen und freue mich auf eure Fragen!“

---

## Spickzettel für kritische Rückfragen (Q&A)

- **„Warum ist beim 2D-Stencil auf der H100 CUDA in Stufe 4 (`770` GB/s) so viel schlechter als SYCL (`1.247` GB/s)?“**
  - Der Quellcode ist zeilenweise identisch, und auf RTX (`300` vs. `297`) sowie L40S (`682` vs. `696`) sind beide gleich schnell. Auf der H100 (`sm_90`) erzeugt **`nvcc 12.8`** anderen Maschinencode als **DPC++/LLVM + neuerer Treiber-JIT 13.2** (klassische GPU-Occupancy-Klippe: wenige Register mehr durch Unrolling → deutlich weniger Blöcke/SM). Klares Indiz: CUDA Stufe 5 *ohne* festes Unrolling steigt sogar wieder auf `812` GB/s! Über **5 unabhängige H100-Jobs** ist das auf `< 1 %` reproduzierbar (`SYCL 1.237–1.247`, `CUDA 762–770` GB/s). Bestätigt F3 mal andersherum: Am Ende entscheidet der Compiler — und manchmal gewinnt LLVM!

- **„Macht Just-in-Time (JIT) SYCL nicht eigentlich langsamer?“**
  - **Nein — nur beim allerersten Lauf!** Beim ersten Start übersetzt der Treiber PTX einmalig in echten nativen Maschinencode (SASS) — z. B. `30,7 ms` im 1. Lauf → `10,7 ms` in den warmen Läufen. Ab Lauf 2 läuft fertiger nativer Maschinencode ohne jeden JIT-Overhead — und dank neuerem Treiber-Compiler (CUDA 13.2 vs. `nvcc 12.8`) kann er sogar schneller sein als vorab übersetztes CUDA.

- **„Warum wird bei der Reduktion (Stufe 4) SYCL auf besseren GPUs immer langsamer (`404 → 208 → 111` GB/s)?“**
  - Weil DPC++ `atomic_ref<float>` als **Compare-and-Swap-Schleife (CAS)** emuliert. Je mehr SMs eine GPU hat (RTX klein vs. H100 riesig mit 132 SMs), desto mehr der 4.096 Gruppen kommen **gleichzeitig** an der einen Adresse `*sum` an: 1 gewinnt, 99 scheitern → 1 gewinnt, 98 scheitern → quadratisch wachsende Fehlversuche (*Atomic Contention*). CUDA nutzt dagegen den echten Hardware-Befehl `atom.global.add.f32` mit 0 Fehlversuchen (`419 → 744 → 2.125` GB/s).

- **„Warum gibt es bei der Reduktion keine eigene Stufe 3?“**
  - Weil eine eigene Work-Group-Größe allein dort nichts verändert: Jedes Work-Item liest seine eigenen Zahlen ohne Nachbar-Überlappung und macht am Ende trotzdem 1 Atomic (~1 Mio. Atomics wie in Stufe 2). Erst zusammen mit dem lokalen Speicher (Stufe 4) werden die Teilsummen je Gruppe zusammengefasst und die Atomics auf 4.096 gesenkt.

- **„Warum nutzt du in deinem Matmul-Code kein `depends_on` für asynchrone Abhängigkeiten?“**
  - Weil ich Transferzeit und Kernelzeit mit `steady_clock` auf dem Host **getrennt messen** wollte — dafür trenne ich `copy_in()`, `kernel()` und `copy_out()` bewusst per `.wait()`. In den 6 Stencil-Programmen nutze ich dagegen die **`in_order`-Queue** für 100 Zeitschritte ohne dauerndes `.wait()`, und in Stufe 2b baut die Buffer-Laufzeit den Abhängigkeitsgraphen automatisch.
