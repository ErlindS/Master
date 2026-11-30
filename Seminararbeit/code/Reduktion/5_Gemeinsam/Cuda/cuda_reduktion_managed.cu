// CUDA-Gegenstück zu reduktion5_gemeinsam (Stufe 1: gemeinsamer Speicher)
//
// cudaMallocManaged entspricht sycl::malloc_shared: Der Host schreibt die
// Werte direkt in den gemeinsamen Speicher, das Verschieben übernimmt der
// Treiber. Der Kernel ist derselbe wie in cuda_reduktion_atomar; nur das
// Speichermodell unterscheidet sich.
//
// Aussagekräftig, weil die Reduktion jeden Wert genau einmal liest: Hier kann
// sich kein Rechenaufwand über die Kosten des Speichermodells legen.

#include "cuda_rahmen.cuh"

__global__ void reduce(const float* x, float* sum, std::size_t n, std::size_t G) {
  float p = 0.0f;
  for (std::size_t k = blockIdx.x * blockDim.x + threadIdx.x; k < n; k += G) p += x[k];
  atomicAdd(sum, p);
}

int main(int argc, char** argv) {
  const auto cfg = bench::parse_args(argc, argv);
  const std::size_t W = 256, G = rahmen::global_size(cfg.n, W);
  auto launch = [&](const float* x, float* sum, std::size_t n) {
    reduce<<<G / W, W>>>(x, sum, n, G);
  };
  return rahmen::reduktion_managed("cuda_reduktion_managed", cfg, launch);
}
