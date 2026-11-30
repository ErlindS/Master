# Messplan: alle Zellen der Ergebnistabellen füllen

Stand 30.11.2026. Die Folien `Praesentation/sycl_praesentation.html` (Panels
`P_RES1`, `P_RES3`, `P_RES4`) haben noch leere Zellen. Hier steht, was fehlt,
was dafür neu gebaut wurde und mit welchen Befehlen gemessen wird.

## Was fehlt

| Tabelle | Gerät | Lücke | Weg |
|---|---|---|---|
| Stencil | Ryzen 5 5600X, RTX 5060 Ti | SYCL Stufe 1, 2b, 3, 5 | lokal neu messen (die Varianten 4–7 gab es am 15.11. noch nicht) |
| Stencil | RTX, L40S, H100 | CUDA Stufe 1, 3, 5 | **neu**: `cuda_stencil_managed`, `cuda_stencil_gruppe`, `cuda_stencil_geraet` |
| Reduktion | Ryzen, RTX | SYCL Stufe 1, 2b, 5 | lokal neu messen |
| Reduktion | RTX, L40S, H100 | CUDA Stufe 1, 5 | **neu**: `cuda_reduktion_managed`, `cuda_reduktion_geraet` |
| Matmul | RTX, L40S, H100 | CUDA Stufe 5 | **neu**: `cuda5_anpassung` |

Bewusst leer bleiben: CUDA bei Stufe 2b (Buffer und Accessoren sind ein reiner
SYCL-Begriff) und alle CUDA-Spalten der CPU-Zeile.

## Neue CUDA-Gegenstücke

| Datei | Stufe | Gegenstück zu |
|---|---|---|
| `Matmul/Stufe5/Cuda/cuda5_anpassung.cu` | 5 | `stufe5_anpassung` |
| `Stencil/4_Gemeinsam/Cuda/cuda_stencil_managed.cu` | 1 | `stencil4_gemeinsam` |
| `Stencil/6_Gruppe/Cuda/cuda_stencil_gruppe.cu` | 3 | `stencil6_gruppe` (W als Argument) |
| `Stencil/7_Geraet/Cuda/cuda_stencil_geraet.cu` | 5 | `stencil7_geraet` |
| `Reduktion/5_Gemeinsam/Cuda/cuda_reduktion_managed.cu` | 1 | `reduktion5_gemeinsam` |
| `Reduktion/7_Geraet/Cuda/cuda_reduktion_geraet.cu` | 5 | `reduktion7_geraet` |

Zwei Entscheidungen, die in der Arbeit erklärt gehören:

* **Stufe 1** ist `cudaMallocManaged` (= `sycl::malloc_shared`). Kernel und
  Zeitfenster sind identisch zur Fassung mit Gerätespeicher, nur das
  Speichermodell unterscheidet sich.
* **Stufe 5** ist in CUDA **dynamischer Shared Memory** plus
  `cudaGetDeviceProperties`. Specialization Constants gibt es in CUDA nicht;
  dynamischer Shared Memory erzeugt dieselbe Lage (Größe erst beim Kernelstart,
  für den PTX-Compiler keine Konstante), in die DPC++ auf dem CUDA-Backend
  durch Emulation gerät. Der Vergleich gegen die Fassung mit fester Kachel
  (`cuda_stencil_shared_B16`, `cuda4_tiling_T16`) trennt damit die Kosten der
  Laufzeitgröße von den Kosten des DPC++-Backends.

Der gemeinsame Rahmen (`gemeinsam/cuda_rahmen.cuh`) hat dafür
`stencil_managed`, `reduktion_managed` und `geraet_grenzen()` bekommen.

## DACHS (L40S und H100)

```bash
# 1. hochladen (im Ordner code)
dachs push

# 2. auf dem Login-Knoten alles neu bauen (SYCL + CUDA, sm_89 und sm_90)
dachs bash gemeinsam/dachs/bauen.sh

# 3. Smoke-Test: laufen die neuen Programme und stimmen die Ergebnisse?
dachs sbatch -p gpu1 gemeinsam/dachs/smoke.sh
dachs squeue --me
dachs cat ergebnisse_dachs/smoke_<jobid>.out

# 4. Messläufe, je Beispiel und Partition (gpu1 = L40S, gpu8 = H100)
dachs 'cd Stencil   && sbatch -p gpu1 gemeinsam/dachs.sbatch'
dachs 'cd Stencil   && sbatch -p gpu8 gemeinsam/dachs.sbatch'
dachs 'cd Reduktion && sbatch -p gpu1 gemeinsam/dachs.sbatch'
dachs 'cd Reduktion && sbatch -p gpu8 gemeinsam/dachs.sbatch'
dachs 'cd Matmul    && sbatch -p gpu1 gemeinsam/dachs/messung.sbatch'
dachs 'cd Matmul    && sbatch -p gpu8 gemeinsam/dachs/messung.sbatch'

# 5. Ergebnisse holen
dachs pull Stencil/ergebnisse   Stencil/
dachs pull Reduktion/ergebnisse Reduktion/
dachs pull Matmul/ergebnisse    Matmul/
```

Nur die neuen CUDA-Programme messen (kürzer, wenn die SYCL-Zahlen schon
stehen):

```bash
dachs 'cd Stencil && VARIANTEN="" GRUPPEN="8 16 32" sbatch -p gpu8 gemeinsam/dachs.sbatch'
dachs 'cd Reduktion && VARIANTEN="" GRUPPEN="64 256 1024" sbatch -p gpu8 gemeinsam/dachs.sbatch'
```

Die Reduktion braucht lange (`reduktion1_atomar` über 30 s je Lauf, Stufe 1 und
2b auf der GPU noch länger); der Job ist auf 4 h eingestellt.

## Lokal (RTX 5060 Ti und Ryzen 5 5600X)

Hier fehlen vor allem die SYCL-Varianten 4–7, die beim Lauf vom 15.11. noch
nicht existierten:

```bash
source ~/sycl/env.sh

cd Stencil
make SYCL_TARGETS=nvptx64-nvidia-cuda,spir64 EXTRA=--cuda-path=$CUDA_HOME
make cuda
bash gemeinsam/messen.sh      # -> ergebnisse/<datum>_<rechner>.csv

cd ../Reduktion
make SYCL_TARGETS=nvptx64-nvidia-cuda,spir64 EXTRA=--cuda-path=$CUDA_HOME
make cuda
bash gemeinsam/messen.sh

cd ../Matmul
make SYCL_TARGETS=nvptx64-nvidia-cuda,spir64 EXTRA=--cuda-path=$CUDA_HOME
make cuda cuda-kacheln
bash gemeinsam/run_benchmark.sh ergebnisse/stufen_lokal.csv
bash gemeinsam/run_cuda.sh      ergebnisse/cuda_lokal.csv
```

## Welche Zeile gehört in welche Zelle

| Spalte der Folie | Stencil | Reduktion | Matmul |
|---|---|---|---|
| Stufe 1 Shared | `stencil4_gemeinsam` / `cuda_stencil_managed_B16` | `reduktion5_gemeinsam` / `cuda_reduktion_managed` | `1_usm_shared` / `cuda_1_managed` |
| Stufe 2 Device | `stencil1_2d` / `cuda_stencil_global_B16` | `reduktion1_atomar` / `cuda_reduktion_atomar` | `2_usm_device` / `cuda_2_device_B16` |
| Stufe 2b Buffer | `stencil5_buffer_wieder` / – | `reduktion6_buffer_wieder` / – | `2b_buffer` / – |
| Stufe 3 | `stencil6_gruppe_W16` / `cuda_stencil_gruppe_W16` | `reduktion3_gruppe_W256` / `cuda_reduktion_shared_W256` | `3_ndrange` / `cuda_2_device_B16` |
| Stufe 4 Lokal | `stencil3_lokal_B16` / `cuda_stencil_shared_B16` | (fällt mit 3 zusammen) | `4_tiling_T16` / `cuda_4_tiling_T16` |
| Stufe 5 Gerät | `stencil7_geraet` / `cuda_stencil_geraet_B<B>` | `reduktion7_geraet_W<W>` / `cuda_reduktion_geraet_W<W>` | `5_angepasst_T<T>` / `cuda_5_angepasst_T<T>` |
