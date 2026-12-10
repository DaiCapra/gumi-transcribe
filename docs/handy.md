# Handy

[Handy](https://github.com/cjpais/Handy) is an open-source app that does what Gumiko Transcribe does: press a hotkey, speak, and the text is pasted. It is built with Tauri: Rust for the back end, TypeScript for the UI. We use it as a reference, not as a dependency.

Notes below were read from its `main` branch on 2026-12-10. Check the source again before relying on a detail.

## Where to look

| What | File |
| --- | --- |
| Dependencies and GPU features per platform | `src-tauri/Cargo.toml` |
| Settings (accelerator, GPU device, ...) | `src-tauri/src/settings.rs` |
| Loading models and transcribing | `src-tauri/src/managers/transcription.rs` |
| Other managers (audio, models, ...) | `src-tauri/src/managers/` |
| Worker process and GPU to CPU fallback | `src-tauri/src/engine_supervisor/supervisor.rs` |

## Engine

- Every model, Whisper and Parakeet alike, runs through the `transcribe-cpp` crate (0.6.0), which is whisper.cpp's engine (GGUF/ggml files).
- Models come from Hugging Face. Handy also uses GGUF files it finds in the Hugging Face cache.
- Parakeet V3 is described as "CPU-optimized". Parakeet Unified EN 0.6B is a single Q8_0 GGUF file of 731 MB.
- Handy hosts model files on its own mirror (`blob.handy.computer`). We don't use it; see `plans/models.md`.
- Handy's model list is `src-tauri/src/catalog/catalog.json`. Each model names a Hugging Face repo under `handy-computer` (about 85 public `*-gguf` repos), a pinned revision, and a size and SHA-256 for every quant. It also holds Handy's benchmark results.
- 30 of the 84 catalog entries are marked `curated`: those are the ones Handy's app lists. Each has a `quant` field naming the file Handy downloads (Q8_0 for all of them). `capabilities.languageDetection` says whether the model can tell the language itself; `maxAudioSeconds` and `longFormStrategy` say how it handles long audio.
- We copied seven curated models into `ModelCatalog.cs`: Parakeet Unified English, Parakeet TDT v3, Parakeet Ultra, Cohere Transcribe 2 Nano, Canary 180M Flash, Parakeet TDT-CTC 110M and Qwen3-ASR 1.7B. They all use the Q8_0 file Handy picked.
- `transcribe-cpp` wraps [transcribe.cpp](https://github.com/handy-computer/transcribe.cpp) (MIT), which has a C API (`include/transcribe.h`) and prebuilt Windows CPU + Vulkan builds. It also loads whisper.cpp `.bin` files. See `plans/transcribe-cpp.md`.

## Model scores

The speed and accuracy bars come from benchmark results with fixed formulas, which we copied in `GumikoTranscribe/Data/ModelScores.cs`:

- `speed = round(100 · (1 − e^(−rtf / 8)))`, where `rtf` is the real-time factor
- `accuracy = round(100 · e^(−wer / 15))`, where `wer` is the word error rate in percent

## GPU

- **Backends per platform** (`Cargo.toml`):
  - Windows x64: `dynamic-backends` + `vulkan`
  - Windows ARM64: CPU only, because Qualcomm's Vulkan drivers are too buggy ("immature" in the source)
  - macOS Apple silicon: `metal`
  - macOS Intel: CPU only
  - Linux: `dynamic-backends` + `vulkan`
- **No CUDA or DirectML.** Vulkan covers NVIDIA, AMD and Intel GPUs.
- **Settings** (`settings.rs`):
  - `transcribe_accelerator`: `auto` (the default), `cpu` or `gpu`. Auto and GPU both map to the engine's `Backend::Auto`.
  - `transcribe_gpu_device`: a stable device key, or `null` to pick automatically.
- **The GPU is skipped** when the x64 build runs emulated on Windows ARM64 (`is_windows_x64_emulated_on_arm64`).

### Fallback (`engine_supervisor/supervisor.rs`)

Transcription runs in a separate worker process, so a GPU driver crash can't take down the app.

- **Loading:** if the GPU worker dies while loading, the GPU is marked unavailable and the model loads again in a CPU-only worker.
- **Later loads:** stay on the CPU, logging "the GPU failed earlier", until the user changes the accelerator or GPU device setting.
- **Transcribing:** a crash or hang is retried once. On the GPU, the first backend error restarts the GPU worker; a second error marks the GPU unavailable.
- **Explicit device:** a device the user picked by hand never falls back to the CPU.

### Vulkan and overlay tools

On Windows, Handy tells the Vulkan loader to skip implicit layers. Overlay and capture tools install these, and they can crash the app. The `HANDY_KEEP_VULKAN_IMPLICIT_LAYERS` environment variable turns this off.

## Not checked yet

- Handy's settings UI.
- How Handy records audio and picks the microphone.
- How Handy registers the hotkey, and whether it supports push-to-talk.
- How Handy pastes the text.
- Whether Parakeet runs on the GPU on Windows.

## Credits

- **README** ("Acknowledgments"): Whisper by OpenAI, ggml, Silero VAD, the Tauri team and community contributors. It also says the Handy name, logo, icon and brand assets are not open source.
- **About screen** (`src/components/settings/about/AboutSettings.tsx`): version, a donate button, a source code link, the app data and log folders, and one acknowledgment, for ggml. No license text.
- Handy is MIT, `Copyright (c) 2025 CJ Pais`. Since we copied its model list and score formulas, its notice is in `THIRD-PARTY-NOTICES.md`.
