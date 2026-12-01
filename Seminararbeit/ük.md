# Live-Spickzettel · Konzepte (Stufen 1 bis 5)

> **Schnell-Legende:** `🖼` Bild · `💻` Code · `⚡` Wichtig/Achtung · `★` Überleitung zur nächsten Stufe

---

## Stufe 1 · Queue, Kernel & `parallel_for`

* **Kernidee:** Minimaler Umbau (~10 Zeilen) — aus zwei äußeren `for`-Schleifen wird paralleler GPU-/CPU-Code in **einer** normalen `.cpp`-Datei (*Single-Source*).
* **🖼 Bild (baut sich in 4 Klicks auf):**
  1. **Host (CPU):** Hier startet das Programm immer.
  2. **Hauptprogramm (`main`):** Bereitet Daten vor & steuert den Ablauf.
  3. **`sycl::queue` + Kernel (`λ`):** Warteschlange für Aufträge; der Kernel ist einfach eine normale C++-Lambda-Funktion.
  4. **Gerät (GPU / CPU):** Queue delegiert den Kernel → tausende **Work-Items (`WI`)** laufen parallel (jedes `WI` rechnet 1 Feld `C[i, j]`).
* **💻 Code:**
  * `sycl::queue q;` → verbindet Host mit Zielgerät
  * `q.parallel_for(sycl::range<2>{n, n}, [=](sycl::id<2> idx) { ... }).wait();`
  * **`sycl::range<2>{n, n}`:** 2D-Gitter mit `n × n` Work-Items; jedes bekommt seine Koordinate `idx[0], idx[1]`
  * Innere `k`-Schleife bleibt **1:1 unverändert** zu normalem C++!
* **★ Überleitung:** *Hier kümmert sich SYCL noch automatisch um den Speicher — aber genau das schauen wir uns jetzt in Stufe 2 an.*

---

## Stufe 2 (& 2b) · Speichermodell (USM vs. Buffer)

* **Kernidee:** CPU (**Host-RAM**) und GPU (**VRAM**) sind über PCIe getrennt — wer verschiebt die Daten?
* **🖼 Bild (3 Pfade zwischen Host-RAM und GPU-VRAM):**
  * **St. 1 · USM `shared` (`malloc_shared`):** Ein gemeinsamer Zeiger, Treiber verschiebt Seiten **automatisch** → bequem, aber versteckt Transferkosten.
  * **St. 2 · USM `device` (`malloc_device`):** Daten liegen **fest im VRAM**; Kopien laufen **explizit** per `q.memcpy` → volle Kontrolle, Transfers messbar.
  * **St. 2b · Buffer & Accessor:** Container kapselt Daten; Kernel meldet über Accessoren (`read_only` / `write_only`) seinen Bedarf an → Laufzeit baut **Abhängigkeitsgraphen** und kopiert selbst.
* **★ Überleitung:** *Der Speicher liegt jetzt sauber im VRAM — aber bisher entscheidet die Laufzeit allein, wie die Work-Items gruppiert werden. Das ändern wir in Stufe 3.*

---

## Stufe 3 · Eigene Work-Groups (`nd_range`)

* **Kernidee:** Aus losen Einzelkämpfer-Work-Items werden feste **`W × W`-Work-Groups** — noch **ohne** lokalen Speicher.
* **🖼 Bild (baut direkt auf Stufe 1 auf!):**
  * Exakt dasselbe `Host → Gerät`-Bild — aber die 12 `WI`-Kästchen sind jetzt in **`WG 1` und `WG 2`** geteilt!
  * **Wozu Gruppen, wenn doch alles parallel läuft?** Alle `WI` einer Work-Group landen garantiert **gleichzeitig auf derselben Recheneinheit (SM / CPU-Kern)** → teilen sich automatisch den **Hardware-L1-Cache** & greifen sauber nebeneinander zu (*Coalescing*).
  * **Rechnung bleibt im globalen Speicher** → so messen wir getrennt, was allein die Blockgröße bringt!
* **★ Überleitung:** *In Stufe 3 hilft nur der automatische L1-Cache — in Stufe 4 machen wir aus jeder Work-Group ein echtes Team mit eigenem schnellem Speicher.*

---

## Stufe 4 · Lokaler Speicher & Tiling (`local_accessor` + Barriere)

* **Kernidee:** Jede Work-Group lädt gemeinsam kleine `T × T`-Kacheln aus dem langsamen VRAM in den schnellen **On-Chip Local Memory** → **Faktor `T` weniger VRAM-Zugriffe** (bei `T = 16` → 16× weniger!).
* **🖼 Bild (baut direkt auf Stufe 3 auf!):**
  * Exakt dasselbe `Host → Gerät`-Bild mit `WG 1` & `WG 2` — jetzt hat jede Work-Group innen zusätzlich **`group_barrier`** und eigenen **`Local Memory` (`tileA`, `tileB`)**!
  * **Analogie:** Statt dass 16 Nachbarn einzeln zum Supermarkt (VRAM) fahren, kaufen sie **1× gemeinsam** ein und legen alles auf den Küchentisch (**Local Memory**).
  * **Ablauf je Kachel:** (1) Alle laden gemeinsam `tileA` & `tileB` → (2) **`group_barrier`** (alle warten) → (3) Alle rechnen blitzschnell lokal (+ 2. Barriere vor dem Überschreiben).
* **★ Überleitung:** *Klingt perfekt — aber welche Kachelgröße `T` nehmen wir, wenn derselbe Code auf CPU **und** GPU laufen soll? Genau da kommt Stufe 5.*

---

## Stufe 5 · Hardwarelimits & Laufzeit-Anpassung (`get_info`)

* **Kernidee:** Kein fester Compile-Time-Wert passt für CPU und GPUs gleichzeitig → Parameter erst **beim Programmstart passend zum Gerät** wählen!
* **🖼 Bild (Hardwarelimits `T = 8, 16, 32, 64`):**
  * `T = 16` (256 WI): GPU-Sieger · `T = 32` (1.024 WI): exakt am GPU-Limit
  * ⚡ **`T = 64` (4.096 WI):** **CPU-Optimum**, aber **crasht auf jeder GPU sofort**, weil GPUs maximal **1.024 Work-Items je Gruppe** erlauben!
  * Lösung: Harte Gerätegrenzen zur Laufzeit abfragen, zu große Kandidaten (`T = 64` auf GPUs) sauber aussortieren, Rest kurz anmessen und Sieger übernehmen → **kein Absturz**.
* **★ Überleitung:** *Damit stehen alle fünf Stufen unseres Werkzeugkastens — schauen wir jetzt, was die Messungen auf unseren vier Geräten tatsächlich liefern!*



T = 64 bedeutet eine 64 × 64-Work-Group = 4.096 Work-Items in einer einzigen Gruppe.

  
Jede getestete NVIDIA-GPU erlaubt aber ein hartes Hardware-Limit von maximal 1.024 Work-Items pro Work-Group (max_work_group_size = 1024), weil alle Work-Items einer Gruppe gleichzeitig auf demselben SM Platz finden müssen (Warp-Slots, Register, gemeinsame Barriere).

  
4.096 > 1.024 → die GPU lehnt den Kernelstart sofort ab (Abbruch!).