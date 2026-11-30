// CUDA-Gegenstück zu stencil7_geraet (Stufe 5: Kachelgröße zur Laufzeit)
//
// Dieselbe Aufgabe wie in SYCL: Die Kachelgröße B steht beim Übersetzen noch
// nicht fest, sondern wird erst auf dem Gerät gewählt:
//   1. Geräteabfragen (cudaGetDeviceProperties) sortieren aus, was das Gerät
//      nicht erlaubt -- Threads je Block, Threads je Dimension und Shared
//      Memory für (B+2)^2 Werte. Das ist das Gegenstück zu device::get_info.
//   2. Die übrigen Kandidaten werden kurz gemessen (je drei Zeitschritte).
//   3. Der Sieger wird für die eigentliche Messung verwendet.
// Fehler beim Start fängt cudaGetLastError ab, statt das Programm zu beenden
// (Gegenstück zu try/catch um sycl::exception).
//
// CUDA kennt keine Specialization Constants. Das direkte Gegenstück ist
// dynamischer Shared Memory: Die Kachelgröße steht erst beim Kernelstart fest
// und ist dem PTX-Compiler keine Konstante -- genau die Lage, in die DPC++ auf
// dem CUDA-Backend durch die emulierte Specialization Constant gerät. Der
// Vergleich mit cuda_stencil_shared_B16 (festes B) zeigt deshalb, wie viel von
// den Kosten der Stufe 5 auf das Backend entfällt und wie viel die Sache
// selbst kostet.
//
//   ./cuda_stencil_geraet <n> [wiederholungen] [B]   (ohne B wählt das Programm)

#include "cuda_rahmen.cuh"

constexpr std::size_t kandidaten[] = {8, 16, 32};

// Ein Zeitschritt mit Halo-Kachel im dynamischen Shared Memory. B ist ein
// gewöhnliches Kernelargument, keine Übersetzungskonstante.
__global__ void step(const float* in, float* out, long N, long B) {
  extern __shared__ float tile[];   // (B + 2) * (B + 2) Werte
  const long S = B + 2;
  const long li = threadIdx.y, lj = threadIdx.x;
  const long i0 = long(blockIdx.y) * B - 1, j0 = long(blockIdx.x) * B - 1;

  for (long k = li * B + lj; k < S * S; k += B * B) {
    const long ti = k / S, tj = k % S;
    const long gi = i0 + ti, gj = j0 + tj;
    tile[ti * S + tj] = (gi >= 0 && gi < N && gj >= 0 && gj < N) ? in[gi * N + gj] : 0.0f;
  }
  __syncthreads();

  const long i = i0 + 1 + li, j = j0 + 1 + lj;
  if (i >= 1 && i < N - 1 && j >= 1 && j < N - 1)
    out[i * N + j] = rahmen::update(tile[li * S + lj + 1], tile[(li + 2) * S + lj + 1],
                                    tile[(li + 1) * S + lj], tile[(li + 1) * S + lj + 2]);
}

static void starte(const float* in, float* out, std::size_t n, std::size_t B) {
  const dim3 block{unsigned(B), unsigned(B)};
  const dim3 grid{unsigned((n + B - 1) / B), unsigned((n + B - 1) / B)};
  const std::size_t shared = (B + 2) * (B + 2) * sizeof(float);
  step<<<grid, block, shared>>>(in, out, long(n), long(B));
}

int main(int argc, char** argv) {
  const auto cfg = bench::parse_args(argc, argv);
  const std::size_t n = cfg.n;
  const std::size_t vorgabe = (argc > 3) ? std::strtoul(argv[3], nullptr, 10) : 0;

  const rahmen::Grenzen g = rahmen::geraet_grenzen();
  std::fprintf(stderr,
               "[cuda_stencil7] %s: max. %zu Threads je Block, max. je Dimension %zu x %zu, "
               "Shared Memory %zu Byte\n",
               rahmen::device_name().c_str(), g.max_threads, g.max_dim_x, g.max_dim_y,
               g.shared_byte);

  std::size_t B = 0;
  if (vorgabe > 0) {
    B = vorgabe;
    std::fprintf(stderr, "[cuda_stencil7] B = %zu per Kommandozeile vorgegeben\n", B);
  } else {
    // Probeläufe auf eigenen Puffern, damit die Auswahl die Messung nicht stört.
    float *a, *b;
    CUDA_CHECK(cudaMalloc(&a, n * n * sizeof(float)));
    CUDA_CHECK(cudaMalloc(&b, n * n * sizeof(float)));
    CUDA_CHECK(cudaMemset(a, 0, n * n * sizeof(float)));
    CUDA_CHECK(cudaMemset(b, 0, n * n * sizeof(float)));

    double beste_ms = 0.0;
    for (const std::size_t t : kandidaten) {
      const bool passt = t * t <= g.max_threads && t <= g.max_dim_x && t <= g.max_dim_y &&
                         (t + 2) * (t + 2) * sizeof(float) <= g.shared_byte;
      if (!passt) {
        std::fprintf(stderr, "[cuda_stencil7] B = %zu: vom Gerät nicht erlaubt\n", t);
        continue;
      }
      starte(a, b, n, t);                      // erster Start: Caches und Kontext
      if (cudaGetLastError() != cudaSuccess || cudaDeviceSynchronize() != cudaSuccess) {
        std::fprintf(stderr, "[cuda_stencil7] B = %zu: startet nicht\n", t);
        cudaGetLastError();                    // Fehlerzustand löschen
        continue;
      }
      double ms = 1e300;                       // schnellster von drei Läufen
      for (int r = 0; r < 3; ++r) {
        bench::Timer tv;
        starte(a, b, n, t);
        CUDA_CHECK(cudaDeviceSynchronize());
        ms = std::min(ms, tv.ms());
      }
      std::fprintf(stderr, "[cuda_stencil7] B = %zu: %.3f ms je Zeitschritt\n", t, ms);
      if (B == 0 || ms < beste_ms) {
        B = t;
        beste_ms = ms;
      }
    }
    CUDA_CHECK(cudaFree(a));
    CUDA_CHECK(cudaFree(b));
  }

  if (B == 0) {
    std::fprintf(stderr, "[cuda_stencil7] keine Kachelgröße läuft auf diesem Gerät\n");
    return 2;
  }
  std::fprintf(stderr, "[cuda_stencil7] gewählt: B = %zu\n", B);

  auto launch = [&](const float* in, float* out) { starte(in, out, n, B); };
  return rahmen::stencil("cuda_stencil_geraet_B" + std::to_string(B), cfg, launch);
}
