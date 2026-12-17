# Rebuild Dense Chat v0.4.0 for Windows x64

**[日本語のビルド手順](BUILD.ja.md)** · [User guide](README.md) · [Download the app](https://github.com/lube8163-lab/DenseChat/releases/tag/v0.4.0)

Build both engines in a fresh directory. You can build offline once you have the inputs below. No model or research files are required. Use short paths. The scripts use Python assertions for file checks, so leave Python optimization off.

## Inputs

Create sibling directories `DenseChat` (this repository), `llama-src`, `llama-bin`, `cuda`, `obj` and `dist`. Start with empty `obj` and `dist`.

1. Place a clean [llama.cpp b12167 tree](https://github.com/ggml-org/llama.cpp/tree/240d68fcfe0c2a1f298c8e18ca181368b1914259) in `llama-src` with `LICENSE`, `ggml`, `vendor` and `tools` at its root.
2. Extract [llama-b12167-bin-win-cuda-12.4-x64.zip](https://github.com/ggml-org/llama.cpp/releases/download/b12167/llama-b12167-bin-win-cuda-12.4-x64.zip) to `llama-bin`. Its SHA-256 is `2fcea9d2e62b481cfa7a7893a915d15962cca7fc86a9ef5fab83bcde54bfd411`. Keep the original DLLs, including `llama-server-impl.dll` for import generation, and `LICENSE-LLVM-OpenMP`.
3. Use the Windows x86_64 CUDA Runtime 12.9.79 and cuBLAS 12.9.1.4 from [CUDA 12.9 Update 1](https://developer.download.nvidia.com/compute/cuda/redist/redistrib_12.9.1.json). Put their runtime DLLs in `cuda/bin`. Keep the runtime license as `cuda/LICENSE` and save the original cuBLAS license unchanged as `cuda/LICENSE-cuBLAS`. Review the [CUDA terms](https://docs.nvidia.com/cuda/archive/12.9.1/eula/index.html) and [notices](NOTICE.txt).
4. Install the CUDA 12.9 build tools with nvcc, headers and `lib/x64/cudart.lib`. Set `CUDA_PATH` to the toolkit root. Set `CUDA_HOST_MSVC` to the MSVC 14.38.33130 toolset directory containing `bin`, `include` and `lib`. Only the CUDA translation unit uses that host compiler.

## Build

Use the x64 Native Tools Command Prompt. The tested tools are MSVC 14.51.36231 (`cl`, `link`, `lib`, `dumpbin`), Windows SDK 10.0.26100.0, Python 3.12.14 (standard library), .NET Framework 4.7.2 reference assemblies and Roslyn from the .NET SDK 10.0.401. `DENSE_SDK` selects another installed SDK, which has not been tested.

```bat
cd DenseChat
python -B build\compile.py ..\llama-src ..\llama-bin ..\obj
python -B build\compile.py ..\llama-src ..\llama-bin ..\obj "%CUDA_PATH%" "%CUDA_HOST_MSVC%"
python -B build\package.py ..\llama-src ..\llama-bin ..\cuda ..\obj ..\dist ..\cuda\LICENSE-cuBLAS
```

[compile.py](build/compile.py) applies [the base patch](patch/dense-b12167.patch) in a private tree and checks the [file hashes](patch/hashes.json). It generates import libraries from b12167, builds the scheduler for AVX-512 and links the server and speculative decoding code into one executable. The second call applies [the Fast overlay](patch/fast.patch) to the same base, verifies [another hash list](patch/fast-hashes.json) and builds [the draft projection](patch/rows.cu) for SM 120. The Fast engine goes in `obj/fast`.

[package.py](build/package.py) builds the x64 WinForms executable with a fixed benchmark input. It checks the [token ranking](patch/rank.txt) and [license](patch/Apache-2.0.txt), then writes an allow-listed ZIP, a checksum file and a per-file manifest. Both engines share the runtime DLLs. The official ZIP retains the Normal engine binaries from v0.3.0. Linker and archive timestamps can change. Use the published SHA-256 only for the official download.

## Check the result

Extract into a fresh local directory. `DenseChat.exe --selftest` checks input handling, storage and capacity without loading a model. Inspect `selftest.txt` next to the executable. Open the app and check both modes following the [user guide](README.md). Developer verification runs can write local prompts, answers and diagnostics. Keep private data out of test plans. The tracked icon is ready to use. [mark.ps1](build/mark.ps1) is optional for regenerating it with PowerShell 7.

## External DLL hashes (SHA-256)

```text
90052a83efd1b57a8e3616a6590b335855f81b814a4f16eecb7b5bf6d1b1d4eb  cublas64_12.dll
c3a05ea244c937314afec09f87b91f814c7e27977681f6c67eb51bb06ced3a4a  cublasLt64_12.dll
760c38928bbe5759f7b31ed6692599eb7ec83cedd5702e84c2b72028a89837e1  cudart64_12.dll
942f75b4f3e967567530a541d08207711f4ac2475a31f2c3faf84e8325d7f6a9  ggml-cpu-zen4.dll
7b73880e2dcc68db424ab2d85091f07410d49c9f54c6e2f2c3e3281b44bffeec  ggml-cuda.dll
c2feb5a9d7b0871877bcf518b9902e4ccb81b5be430d8b502628d28b4b12404b  ggml.dll
a12116ba72d1d6820407cf30be23da04ce79d6bb8a71a5ee71759c5a1faa6f1c  libomp.dll
e89133a6a706e2c04439e42969c7fa85d76f859ed18b17d0656edcb58c58cee0  llama-common.dll
77cdc2b281f6d606ef36679872beb1aacd0485e7e3ae62b5263b0ccf5a129ca9  llama.dll
c3521cc05e6e3d76838f4f27dd3c494890fb89d6215b90304b2cdeceba23a35d  mtmd.dll
```
