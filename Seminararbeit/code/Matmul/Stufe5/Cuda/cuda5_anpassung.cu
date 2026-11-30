// CUDA-Gegenstück zu Stufe 5 (An das Gerät anpassen)
//
// Problem der Stufe 4: Die Kachelgröße T steht beim Übersetzen fest
// (-DTILE=...). Die beste Wahl hängt aber vom Gerät ab, und T = 64 (4096
// Threads je Block) startet auf keiner der getesteten GPUs. Hier wird T erst
// zur Laufzeit festgelegt:
//   1. cudaGetDeviceProperties liefert die Grenzen -- Threads je Block,
//      Threads je Dimension, Shared Memory. Das ist das Gegenstück zu
//      device::get_info in Stufe 5.
//   2. Kachelgrößen, die das Gerät nicht erlaubt, werden aussortiert.
//   3. Die übrigen Kandidaten werden kurz gemessen (je drei Läufe), der
//      schnellste wird verwendet.
// Fehlerhafte Starts fängt cudaGetLastError ab, statt das Programm zu beenden
// (Gegenstück zu try/catch um sycl::exception und zum Async Handler).
//
// Specialization Constants gibt es in CUDA nicht. Das direkte Gegenstück ist
// dynamischer Shared Memory: Die Kachelgröße steht erst beim Kernelstart fest
// und ist dem PTX-Compiler keine Konstante. Genau diese Lage stellt DPC++ auf
// dem CUDA-Backend durch die emulierte Specialization Constant her -- der
// Vergleich mit cuda4_tiling_T16 (festes T) trennt deshalb die Kosten der
// Laufzeitgröße von den Kosten des Backends.
//
// Messung und Ausgabe wie in Stufe 4: Kernel- und Transferzeit getrennt.

#include "cuda_common.cuh"

// Kandidaten für die Kachelgröße (wie in Stufe 5 in SYCL)
constexpr std::size_t kandidaten[] = {8, 16, 32, 64};

// Kernel aus Stufe 4, aber mit T als gewöhnlichem Argument. Die beiden
// Kacheln liegen hintereinander im dynamischen Shared Memory.
__global__ void matmul_tiled(const float* A, const float* B, float* C, std::size_t n,
                             std::size_t T) {
  extern __shared__ float buf[];
  float* tileA = buf;              // T * T Werte
  float* tileB = buf + T * T;      // T * T Werte

  const std::size_t li = threadIdx.y, lj = threadIdx.x;
  const std::size_t i = blockIdx.y * T + li;
  const std::size_t j = blockIdx.x * T + lj;

  float sum = 0.0f;
  for (std::size_t t = 0; t < n; t += T) {
    tileA[li * T + lj] = (i < n && t + lj < n) ? A[i * n + t + lj] : 0.0f;
    tileB[li * T + lj] = (t + li < n && j < n) ? B[(t + li) * n + j] : 0.0f;
    __syncthreads();

    for (std::size_t k = 0; k < T; ++k) sum += tileA[li * T + k] * tileB[k * T + lj];
    __syncthreads();
  }
  if (i < n && j < n) C[i * n + j] = sum;
}

static void starte(const float* A, const float* B, float* C, std::size_t n, std::size_t T) {
  const dim3 block{unsigned(T), unsigned(T)};
  const dim3 grid{unsigned((n + T - 1) / T), unsigned((n + T - 1) / T)};
  matmul_tiled<<<grid, block, 2 * T * T * sizeof(float)>>>(A, B, C, n, T);
}

int main(int argc, char** argv) {
  const auto cfg = bench::parse_args(argc, argv);
  const std::size_t n = cfg.n;
  const std::size_t bytes = n * n * sizeof(float);
  const std::string dev = cuda_device_name();

  // 1) Geräteabfragen: Grenzen des gewählten Geräts
  int id = 0;
  CUDA_CHECK(cudaGetDevice(&id));
  cudaDeviceProp p{};
  CUDA_CHECK(cudaGetDeviceProperties(&p, id));
  std::fprintf(stderr,
               "[cuda5] %s: max. %d Threads je Block, max. je Dimension %d x %d, "
               "Shared Memory %zu Byte\n",
               dev.c_str(), p.maxThreadsPerBlock, p.maxThreadsDim[0], p.maxThreadsDim[1],
               std::size_t(p.sharedMemPerBlock));

  std::vector<float> hA(n * n), hB(n * n), hC(n * n);
  bench::fill_random(hA.data(), n * n, 1);
  bench::fill_random(hB.data(), n * n, 2);

  float *A, *B, *C;
  CUDA_CHECK(cudaMalloc(&A, bytes));
  CUDA_CHECK(cudaMalloc(&B, bytes));
  CUDA_CHECK(cudaMalloc(&C, bytes));

  auto copy_in = [&] {
    CUDA_CHECK(cudaMemcpy(A, hA.data(), bytes, cudaMemcpyHostToDevice));
    CUDA_CHECK(cudaMemcpy(B, hB.data(), bytes, cudaMemcpyHostToDevice));
  };
  auto copy_out = [&] { CUDA_CHECK(cudaMemcpy(hC.data(), C, bytes, cudaMemcpyDeviceToHost)); };

  bench::Timer t0;
  copy_in();

  // 2) Auswahl: aussortieren, dann messen. Der erste Lauf je Kachelgröße
  //    bleibt ungewertet (Kontext, Caches).
  std::size_t T = 0;
  double beste_ms = 0.0;
  for (const std::size_t t : kandidaten) {
    const bool passt = t * t <= std::size_t(p.maxThreadsPerBlock) &&
                       t <= std::size_t(p.maxThreadsDim[0]) &&
                       t <= std::size_t(p.maxThreadsDim[1]) &&
                       2 * t * t * sizeof(float) <= std::size_t(p.sharedMemPerBlock);
    if (!passt) {
      std::fprintf(stderr, "[cuda5] T = %zu: vom Gerät nicht erlaubt\n", t);
      continue;
    }
    starte(A, B, C, n, t);
    if (cudaGetLastError() != cudaSuccess || cudaDeviceSynchronize() != cudaSuccess) {
      std::fprintf(stderr, "[cuda5] T = %zu: startet nicht\n", t);
      cudaGetLastError();   // Fehlerzustand löschen
      continue;
    }
    double ms = 1e300;   // schnellster von drei Läufen
    for (int r = 0; r < 3; ++r) {
      bench::Timer tv;
      starte(A, B, C, n, t);
      CUDA_CHECK(cudaDeviceSynchronize());
      ms = std::min(ms, tv.ms());
    }
    std::fprintf(stderr, "[cuda5] T = %zu: %.3f ms\n", t, ms);
    if (T == 0 || ms < beste_ms) {
      T = t;
      beste_ms = ms;
    }
  }
  if (T == 0) {
    std::fprintf(stderr, "[cuda5] keine Kachelgröße läuft auf %s\n", dev.c_str());
    CUDA_CHECK(cudaFree(A));
    CUDA_CHECK(cudaFree(B));
    CUDA_CHECK(cudaFree(C));
    return 2;
  }
  std::fprintf(stderr, "[cuda5] gewählt: T = %zu (Auswahl %.1f ms)\n", T, t0.ms());

  auto kernel = [&] {
    starte(A, B, C, n, T);
    CUDA_CHECK_LAUNCH();
  };

  // Erster Lauf: hier einschließlich Abfrage und Auswahl
  kernel();
  copy_out();
  const double first = t0.ms();

  std::vector<double> kernel_times, transfer_times;
  for (int r = 0; r < cfg.reps; ++r) {
    bench::Timer tin;
    copy_in();
    const double in_ms = tin.ms();

    bench::Timer tk;
    kernel();
    kernel_times.push_back(tk.ms());

    bench::Timer tout;
    copy_out();
    transfer_times.push_back(in_ms + tout.ms());
  }

  const bool ok = bench::verify(hA.data(), hB.data(), hC.data(), n);
  bench::report("cuda_5_angepasst_T" + std::to_string(T), dev, n, first,
                bench::median(kernel_times), bench::median(transfer_times), ok);

  CUDA_CHECK(cudaFree(A));
  CUDA_CHECK(cudaFree(B));
  CUDA_CHECK(cudaFree(C));
  return ok ? 0 : 1;
}
