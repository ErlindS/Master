# Live-Spickzettel · Ergebnis-Folien

---

## 1 · Matrixmultiplikation (`n = 2048` · GFLOPS)

| # | Aspekt | Kernzahl | Grund |
| :-: | :--- | :--- | :--- |
| **1** | **St. 2 → St. 3 (`16 × 16`)** | L40S **2×** (`2.938 → 5.563`), RTX **+44 %** | Endlich `16 × 16` wie CUDA → Cache & Coalescing |
| **2** | **St. 4 (Kacheln) & St. 5** | CPU **3×** (`51 → 149`, St. 5 `176`), H100 `6.348` · RTX/L40S sinken | Hilft CPU & H100; in CUDA zieht St. 4 überall ab (`8.001`) |
| **3** | **Buffer & Transfer (`[T]`)** | St. 2b: H100 **halbiert** (`2.468`) · PCIe = **74 %** der Kernelzeit | Je schneller die GPU, desto stärker bremsen Transfers |

> **Merksatz:** Allein `16 × 16` holt CUDA ein; Kacheln helfen CPU & H100, Transfers bremsen schnelle GPUs.

---

## 2 · 2D-Stencil (`n = 8192` · GB/s)

| # | Aspekt | Kernzahl | Grund |
| :-: | :--- | :--- | :--- |
| **1** | **St. 1 Shared & St. 2b Buffer** | H100 **−76 %** (`379`) bzw. **−44 %** (`874`) | Speicherbound → Datenmigration über 100 Schritte voll sichtbar |
| **2** | **St. 3 (`W = 16`, global) = Sieger** | H100 **`1.562 → 1.938`** (`100 %` von CUDA `1.931`) | Allein die Blockgröße schließt die Lücke — ohne lokalen Speicher |
| **3** | **St. 4 (Lokal) = Überraschung** | Beide langsamer als St. 3, aber **SYCL `1.247` > CUDA `770` (+62 %)** | L2-Cache reicht; auf H100 schlägt LLVM/JIT hier `nvcc` |

> **Merksatz:** Das Problem entscheidet die Sieger-Stufe — hier schlägt St. 3 (global) das Tiling.

---

## 3 · Reduktion (`n = 2²⁶` · GB/s)

| # | Aspekt | Kernzahl | Grund |
| :-: | :--- | :--- | :--- |
| **1** | **St. 1–2b (Atomic/Item) = Totalschaden** | SYCL **`0,01–0,03`** vs. CUDA `111–202` · H100 **39 s** statt **1,9 ms** | CUDA = Hardware-Befehl, SYCL = CAS-Schleife (**Faktor 20.500**) |
| **2** | **St. 3/4 (Baum): besser = langsamer** | RTX **`404`** → L40S **`208`** → H100 **`111`** (`5 %` von CUDA `2.125`) | Mehr Recheneinheiten = quadratisch mehr CAS-Stau an `*sum` |
| **3** | **St. 5 (weniger Gruppen ~1.100)** | L40S **`208 → 715`** (`99 %` CUDA) · H100 **5×** (`111 → 564`) | Weniger Gruppen entlasten die CAS-Schleife drastisch |

> **Merksatz:** Mehr Recheneinheiten machen eine schlechte CAS-Schleife langsamer statt schneller.

---

## 4 · Gesamtvergleich vs. CUDA (`100 % = CUDA` · F3)

| # | Aspekt | Kernzahl | Grund |
| :-: | :--- | :--- | :--- |
| **1** | **Globaler Speicher = kostenlos** | Matmul **`99–104 %`** · Stencil **`97–100 %`** | Die Abstraktion SYCL selbst kostet keine Leistung |
| **2** | **Compiler-Ausreißer für SYCL** | Stencil lokal H100: **`162 %`** (`1.247` vs. `770`) | Compiler-Unterschiede schlagen auch mal für SYCL aus |
| **3** | **Gezielte Backend-Lücken** | Matmul lokal `69–79 %` · Reduktion `96 → 28 → 5 %` · `reduction` `33–85 %` | DPC++ → PTX verliert bei Local Memory & Float-Atomics |

> **Merksatz:** Die Sprache SYCL bremst nicht — die letzten Meter entscheidet der Compiler.

---

## 5 · Performance-Portabilität (`P_F2` · F2)

| # | Aspekt | Kernzahl | Grund |
| :-: | :--- | :--- | :--- |
| **1** | **Fester Sieger `T = 16`** | **`PP = 0,97`** (GPUs `100 %`, CPU `88 %`) | Bester fester Kompromiss über alle 4 Geräte |
| **2** | **CPU-Optimum `T = 64` crasht GPUs** | **`PP = 0,00`** (CPU `100 %`, alle 3 GPUs Abbruch) | `64 × 64 = 4.096 > 1.024` Work-Items pro Gruppe |
| **3** | **Stufe 5 rettet Portabilität** | **`PP = 0,94`** (CPU `100 %`, GPUs `87–95 %`, kein Crash) | `get_info` filtert `T = 64` auf GPUs automatisch aus |

> **Merksatz:** Ohne Geräteabfrage crasht das CPU-Optimum auf jeder GPU.

---

### Nachschlage-Tabelle · Balkenwerte Gesamtvergleich (F3)

| Balkengruppe | Quelle | RTX 5060 Ti | L40S | H100 |
| :--- | :--- | :--- | :--- | :--- |
| Matmul global (St. 3) | Folie Matmul | `1.595 / 1.536` = **104 %** | `5.563 / 5.390` = **103 %** | `5.351 / 5.396` = **99 %** |
| Matmul Kachel (St. 4) | Folie Matmul | `1.426 / 2.055` = **69 %** | `4.933 / 7.114` = **69 %** | `6.348 / 8.001` = **79 %** |
| Stencil global (St. 2) | Folie Stencil | `357 / 368` = **97 %** | `669 / 671` = **100 %** | `1.562 / 1.931` = **81 %** *(St. 3: 100 %)* |
| Stencil lokal (St. 4) | Folie Stencil | `300 / 297` = **101 %** | `682 / 696` = **98 %** | `1.247 / 770` = **162 %** |
| Reduktion Baum (St. 3/4) | Folie Reduktion | `404 / 419` = **96 %** | `208 / 744` = **28 %** | `111 / 2.125` = **5 %** |
| `sycl::reduction` vs. CUB | `tab:reduktion_stufen` | `356 / 419` = **85 %** | `618 / 723` = **85 %** | `892 / 2.697` = **33 %** |
