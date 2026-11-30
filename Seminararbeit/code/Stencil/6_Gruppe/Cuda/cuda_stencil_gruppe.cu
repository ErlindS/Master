// CUDA-Gegenstück zu stencil6_gruppe (Stufe 3: Gruppengröße selbst festlegen)
//
// Gleicher Kernel wie cuda_stencil_global (nur globaler Speicher), aber die
// Blockgröße W kommt als Kommandozeilenargument statt als Übersetzungskonstante.
// Damit lässt sich dieselbe W-Reihe abfahren wie in SYCL und direkt gegen
// stencil6_gruppe_W<W> stellen:
//
//   ./cuda_stencil_gruppe <n> [wiederholungen] [W]      (Vorgabe W = 16)
//
// In SYCL ist Stufe 3 ein zusätzlicher Schritt (Variante 1 überlässt die
// Gruppengröße der Laufzeit). CUDA verlangt die Blockgröße immer -- dieses
// Programm macht sichtbar, dass auch in CUDA die Wahl von W Leistung kostet
// oder bringt, und ist damit der faire Vergleichspunkt zu Stufe 3.

#include "cuda_rahmen.cuh"

__global__ void step(const float* in, float* out, std::size_t n) {
  const std::size_t i = blockIdx.y * blockDim.y + threadIdx.y + 1;
  const std::size_t j = blockIdx.x * blockDim.x + threadIdx.x + 1;
  if (i >= n - 1 || j >= n - 1) return;
  out[i * n + j] = rahmen::update(in[(i - 1) * n + j], in[(i + 1) * n + j], in[i * n + j - 1],
                                  in[i * n + j + 1]);
}

int main(int argc, char** argv) {
  const auto cfg = bench::parse_args(argc, argv);
  const std::size_t n = cfg.n, m = n - 2;
  const std::size_t W = (argc > 3) ? std::strtoul(argv[3], nullptr, 10) : 16;

  const rahmen::Grenzen g = rahmen::geraet_grenzen();
  if (W == 0 || W > n || W * W > g.max_threads || W > g.max_dim_x || W > g.max_dim_y) {
    std::fprintf(stderr, "[cuda_stencil_gruppe] W = %zu ist auf diesem Gerät nicht erlaubt "
                         "(max. %zu Threads je Block)\n", W, g.max_threads);
    return 2;
  }

  const dim3 block{unsigned(W), unsigned(W)};
  const dim3 grid{unsigned((m + W - 1) / W), unsigned((m + W - 1) / W)};
  auto launch = [&](const float* in, float* out) { step<<<grid, block>>>(in, out, n); };
  return rahmen::stencil("cuda_stencil_gruppe_W" + std::to_string(W), cfg, launch);
}
