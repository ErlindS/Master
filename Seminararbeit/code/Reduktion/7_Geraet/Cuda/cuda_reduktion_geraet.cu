// CUDA-Gegenstück zu reduktion7_geraet (Stufe 5: Parameter zur Laufzeit)
//
// Die Varianten 1 und 2 setzen beides fest: 256 Threads je Block und höchstens
// 2^20 Threads insgesamt. Hier kommen beide Werte zur Laufzeit zustande:
//   1. cudaGetDeviceProperties liefert die erlaubte Blockgröße und die Zahl
//      der Multiprozessoren (Gegenstück zu device::get_info),
//   2. die Kandidaten werden kurz gemessen (je drei Läufe),
//   3. der schnellste wird für die eigentliche Messung verwendet.
//
// Wie in SYCL braucht der Kernel dafür keine Übersetzungskonstante: Die
// Baumreduktion liegt im dynamischen Shared Memory, dessen Größe erst beim
// Kernelstart feststeht.
//
//   ./cuda_reduktion_geraet <n> [wiederholungen] [W]   (ohne W wählt das Programm)

#include "cuda_rahmen.cuh"

constexpr std::size_t kandidaten[] = {32, 64, 128, 256, 512, 1024};

__global__ void reduce(const float* x, float* sum, std::size_t n, std::size_t G) {
  extern __shared__ float s[];   // blockDim.x Werte
  const unsigned lid = threadIdx.x;
  float p = 0.0f;
  for (std::size_t k = blockIdx.x * blockDim.x + lid; k < n; k += G) p += x[k];
  s[lid] = p;
  __syncthreads();
  for (unsigned stride = blockDim.x / 2; stride > 0; stride /= 2) {
    if (lid < stride) s[lid] += s[lid + stride];
    __syncthreads();
  }
  if (lid == 0) atomicAdd(sum, s[0]);
}

int main(int argc, char** argv) {
  const auto cfg = bench::parse_args(argc, argv);
  const std::size_t n = cfg.n;
  const std::size_t vorgabe = (argc > 3) ? std::strtoul(argv[3], nullptr, 10) : 0;

  const rahmen::Grenzen g = rahmen::geraet_grenzen();
  std::fprintf(stderr, "[cuda_reduktion7] %s: max. %zu Threads je Block, %zu Multiprozessoren\n",
               rahmen::device_name().c_str(), g.max_threads, g.einheiten);

  // Zahl der Threads: so viele, dass jeder Multiprozessor mehrere Blöcke
  // bekommt, aber nie mehr als Werte vorhanden sind (wie in SYCL).
  auto global = [&](std::size_t W) {
    const std::size_t wunsch = std::min<std::size_t>(n, g.einheiten * W * 8);
    return std::max<std::size_t>(W, (wunsch + W - 1) / W * W);
  };
  auto starte = [&](const float* x, float* sum, std::size_t nn, std::size_t W, std::size_t G) {
    reduce<<<unsigned(G / W), unsigned(W), W * sizeof(float)>>>(x, sum, nn, G);
  };

  std::size_t W = 0, G = 0;
  if (vorgabe > 0) {
    W = vorgabe;
    G = global(W);
    std::fprintf(stderr, "[cuda_reduktion7] W = %zu per Kommandozeile vorgegeben\n", W);
  } else {
    // Probeläufe auf eigenem Speicher, damit die Auswahl die Messung nicht stört.
    const std::vector<float> hx = bench::reduktion::init(n);
    float *x, *sum;
    CUDA_CHECK(cudaMalloc(&x, n * sizeof(float)));
    CUDA_CHECK(cudaMalloc(&sum, sizeof(float)));
    CUDA_CHECK(cudaMemcpy(x, hx.data(), n * sizeof(float), cudaMemcpyHostToDevice));

    double beste_ms = 0.0;
    for (const std::size_t w : kandidaten) {
      if (w > g.max_threads || w * sizeof(float) > g.shared_byte) {
        std::fprintf(stderr, "[cuda_reduktion7] W = %zu: vom Gerät nicht erlaubt\n", w);
        continue;
      }
      const std::size_t gg = global(w);
      CUDA_CHECK(cudaMemset(sum, 0, sizeof(float)));
      starte(x, sum, n, w, gg);
      if (cudaGetLastError() != cudaSuccess || cudaDeviceSynchronize() != cudaSuccess) {
        std::fprintf(stderr, "[cuda_reduktion7] W = %zu: startet nicht\n", w);
        cudaGetLastError();
        continue;
      }
      double ms = 1e300;
      for (int r = 0; r < 3; ++r) {
        CUDA_CHECK(cudaMemset(sum, 0, sizeof(float)));
        CUDA_CHECK(cudaDeviceSynchronize());
        bench::Timer tv;
        starte(x, sum, n, w, gg);
        CUDA_CHECK(cudaDeviceSynchronize());
        ms = std::min(ms, tv.ms());
      }
      std::fprintf(stderr, "[cuda_reduktion7] W = %zu, %zu Threads: %.3f ms\n", w, gg, ms);
      if (W == 0 || ms < beste_ms) {
        W = w;
        G = gg;
        beste_ms = ms;
      }
    }
    CUDA_CHECK(cudaFree(x));
    CUDA_CHECK(cudaFree(sum));
  }

  if (W == 0) {
    std::fprintf(stderr, "[cuda_reduktion7] keine Blockgröße läuft auf diesem Gerät\n");
    return 2;
  }
  G = G ? G : global(W);
  std::fprintf(stderr, "[cuda_reduktion7] gewählt: W = %zu, %zu Threads\n", W, G);

  auto launch = [&](const float* x, float* sum, std::size_t nn) { starte(x, sum, nn, W, G); };
  return rahmen::reduktion("cuda_reduktion_geraet_W" + std::to_string(W), cfg, launch);
}
