# Dense Chat v0.4.0

**[日本語で読む](README.ja.md)** · [Download for Windows x64](https://github.com/lube8163-lab/DenseChat/releases/download/v0.4.0/DenseChat-0.4.0-rtx5070-win-x64.zip) · [SHA-256](https://github.com/lube8163-lab/DenseChat/releases/download/v0.4.0/DenseChat-0.4.0-rtx5070-win-x64.zip.sha256) · [Release notes](https://github.com/lube8163-lab/DenseChat/releases/tag/v0.4.0) · [Build from source](BUILD.md)

Dense Chat runs **Qwen3.8 27B** locally on Windows 11 with a **desktop RTX 5070 (12 GB)**, 32 GiB of RAM and an AVX-512F CPU. The 16.81 GB model exceeds the card’s VRAM. Our modified llama.cpp engine splits work within a layer between the CPU and GPU. While they compute, it transfers the next set of weights.

**Normal** starts by default. **Fast (experimental)** uses the same Q4_K_M file and keeps the full chat history. It skips some computation during generation, so answers can change, contain mistakes or repeat. The interface is in Japanese. See the [English guide to the controls](#controls).

In a [40-response comparison](#40-responses-on-the-research-engine) on the research engine, Normal delivered **20.97 tok/s** and Fast **26.87 tok/s**. The Windows app shows the speed and elapsed time for each reply. In [the Windows app test](#measurements), startup time outweighed the speed gain on the first reply.

[How we tested CPU/GPU overlap, multi-token prediction and partial layer skipping (Zenn, Japanese)](https://zenn.dev/lube8163/articles/e9e1cdab6f64da)

## Get started

1. Check [system requirements](#system-requirements). Download the [ZIP](https://github.com/lube8163-lab/DenseChat/releases/download/v0.4.0/DenseChat-0.4.0-rtx5070-win-x64.zip) and [checksum](https://github.com/lube8163-lab/DenseChat/releases/download/v0.4.0/DenseChat-0.4.0-rtx5070-win-x64.zip.sha256). This is an **unsigned** build. Verify the source and hash and keep OS protections enabled.
2. Extract **all** files to a new folder on a local drive. Read `利用条件.txt` and the notices in `licenses`. Start `DenseChat.exe` as a regular user. No Python, CUDA toolkit or separate server is needed.
3. Under **設定** (Settings), click **GGUF を選択** to pick your [existing model](#model). If you need the file, review its terms and choose **モデルを取得**. The app asks before downloading.
4. Type a message. **Ctrl + Enter** sends it. **Enter** adds a newline. The first request verifies the entire file and loads the model, so it can take longer than follow-ups.

Upgrading from an earlier release? Extract to a separate folder and select the same GGUF. Copy any answers you need before closing the old window. Conversations last for the current window only.

<details>
<summary>Verify the ZIP with PowerShell</summary>

```powershell
Get-FileHash -Algorithm SHA256 .\DenseChat-0.4.0-rtx5070-win-x64.zip
```

Expected SHA-256 · `55be95028418799592a04b4ef30d21e8efe9f66ab33875a3ccdf3dad6834e250`

</details>

## Switch modes

Leave **CTX** at **8,192**. Press **高速（実験）** and read the warning. Choose **はい** (Yes) to enable Fast. Check for `FAST EXP` below the chart. After the response ends or you stop it, **通常に戻す** restores Normal. The next message reloads the engine and processes the full conversation, including earlier Fast replies. **新しい会話** starts a blank conversation in Normal.

| | Normal | Fast (experimental) |
| --- | --- | --- |
| Built-in multi-token prediction (MTP) | Up to 2 candidates | Up to 4 candidates |
| Generation | All feed-forward networks | Skips the FFN in 8 of 64 layers |
| Chat context | 8,192 or 2,048 | 8,192 only |
| Free VRAM at engine startup | ≥ 11,060 MiB | ≥ 11,250 MiB |

Both modes use the same quantized weights, prompt template, F16 KV cache and greedy decoding. The engine runs every feed-forward network (FFN) when it reads the prompt and conversation history.

<details>
<summary>How Fast mode schedules work and uses free VRAM</summary>

In Fast mode, the built-in predictor drafts up to four tokens. The model checks up to five positions together, processes attention in groups of up to two and prefetches weights only for FFNs it will run. The predictor scores 98,304 vocabulary rows selected using the prompt, confirmed history and a [token ranking](NOTICE.txt). The main model still scores the full vocabulary.

The app checks free VRAM when the engine starts. With less space, the CPU processes more 256-column blocks in each of layers 34–63 (zero indexed).

| Free VRAM | Fast mode | Blocks per layer on CPU |
| --- | --- | ---: |
| 11,500 MiB or more | Main | 7 |
| 11,350–11,499 MiB | `CPU+10` | 10 |
| 11,250–11,349 MiB | `CPU+12` | 12 |

**All three settings skip the same eight FFNs.** The split can still affect output and speed. Below 11,250 MiB the app shows the required memory. You can switch back to Normal.

</details>

## Controls

| Japanese UI | What it does |
| --- | --- |
| 設定 · GGUF を選択 · モデルを取得 | Open settings, choose a local GGUF, or request a download |
| 送信 · 停止 | Send or stop. The received portion stays in the conversation. Fast restarts its engine after a stop. |
| 高速（実験） · 通常に戻す | Opt into Fast or switch back to Normal |
| 新しい会話 | Clear history and return to Normal |
| 思考を表示 | Show or hide thinking. Hidden thinking still counts toward the budget and history. |
| 速度テスト · 会話に戻る | Run the selected mode’s fixed test, then return to chat. The next send reprocesses history. |
| 画像を保存 | Save a local PNG of metrics, mode and graph. No conversation, model path or automatic upload. |

**CTX** covers the full conversation. **OUT** covers thinking and the answer together, initially 2,048 tokens. If the input plus the requested output exceeds CTX, the app reports the required size. It never silently drops turns or reduces OUT. Line endings become LF. Blank lines, indentation and surrounding whitespace are retained.

## System requirements

- Windows 11 x64, an AMD Zen 4 / Zen 5 class CPU with AVX-512F enabled and one identifiable desktop RTX 5070 12 GB.
- 32 GiB of RAM, at least 15,800 MiB free. See the [mode table](#switch-modes) for VRAM. Startup is blocked at 83 °C or above.
- NVIDIA driver with `nvidia-smi`, .NET Framework 4.7.2 or later and [Visual C++ v14 x64 runtime](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist).
- About 1.42 GB for the extracted app on a local fixed drive. Allow an additional 17 GiB for a new model download.

## Model

Only this file from [the pinned revision of kabe0515/memt-Qwen3.8-27b-nf4-gguf](https://huggingface.co/kabe0515/memt-Qwen3.8-27b-nf4-gguf/tree/9819ed9c19dfd0d1ca832fb4823f0cfdcf73d918) is supported. Review the distributor and original model terms. Weights are distributed separately.

| Field | Value |
| --- | --- |
| File | `Qwen3.8-27B-Q4_K_M.gguf` |
| Revision | `9819ed9c19dfd0d1ca832fb4823f0cfdcf73d918` |
| Size | 16,810,714,592 bytes |
| SHA-256 | `3fcd6dc9d5e83704bf9007845227319b185d5c9e1726d0343f23031b1daa6b48` |

You can preselect a file with `DenseChat.exe --model "absolute path to GGUF"`. Verification starts when you send a message or run the speed test.

## Measurements

We used Windows 11, a Ryzen 7 9850X3D, one RTX 5070 12 GB (driver 581.80), 32 GiB RAM, eight CPU threads and one conversation at a time. Rates include thinking. We count confirmed tokens after the first one and divide by the elapsed time from the first to the last token.

### What to expect from the Windows download

In a Japanese chat, we corrected a value and asked for a new total. Both modes answered both turns correctly. We ran each mode once at 8,192 context with an output budget of 2,048. Fast used `CPU+12`.

| Turn | Normal | Fast | Normal time to finish | Fast time to finish |
| --- | ---: | ---: | ---: | ---: |
| First message | 24.02 tok/s | 30.03 tok/s | 20.95 s | 25.65 s |
| Follow-up | 21.46 tok/s | 28.87 tok/s | 4.01 s | 2.72 s |

Fast generated tokens more quickly on both turns. **The first answer took 4.70 s longer** with file verification and engine startup included. The follow-up finished 1.29 s sooner. Output lengths and disk reads varied.

<details>
<summary>Built-in speed test and screenshots from v0.4.0</summary>

![Fast mode speed test showing 24.75 tok/s for 192 tokens on CPU+12](docs/benchmark-speed.png)

[Full benchmark screen](docs/benchmark.png) · The graph tracks the recent pace. The large number covers the whole generation.

After warm-up, the test generates 192 tokens from a 333-token prompt. Normal uses a 2,048-token context for this test and Fast uses 8,192. Each row is a single run. Context size and work placement differ.

| Mode | Delivered tok/s | First text | Test time | p95 token gap |
| --- | ---: | ---: | ---: | ---: |
| Normal | 22.32 | 1.18 s | 9.73 s | 115.50 ms |
| Fast CPU+12 | 24.75 | 1.08 s | 8.79 s | 118.92 ms |

Test time excludes startup and warm-up. First text can be thinking. The p95 column measures the 95th percentile of gaps between delivered tokens. We also checked a 4,462-token input, an English mid-chat mode change, stops during thinking and writing, and a new chat. All Fast checks on the released ZIP used `CPU+12`.

</details>

### 40 responses on the research engine

We ran 20 two-turn conversations in Japanese and English with the main Fast placement. Each mode kept its own responses in the history. Both had the same 8,192-token context and 2,048-token output budget. We used 28 prompts during development and held back 12 for a separate check.

| Result | Normal | Fast |
| --- | ---: | ---: |
| Aggregate generation rate | 20.97 tok/s | **26.87 tok/s** |
| Median rate per response | 22.33 tok/s | **30.46 tok/s** |
| Total time to finish, excluding startup | 15 min 10 s | **9 min 28 s** |
| Tokens generated, including thinking | 18,369 | 14,442 |
| Responses meeting the task criteria | 38/40 | 39/40 |

Fast exceeded 30 tok/s on 20 of 40 responses. The slower half accounted for 74% of the time spent generating tokens, which pulled the aggregate rate below the median. The **37.6% reduction in total time** also reflects shorter outputs. These results describe this sample and cannot establish accuracy on other tasks.

<details>
<summary>What happened when we skipped 16 FFNs?</summary>

In a later experiment with more CPU work, skipping 16 FFNs reached 38.23 tok/s on a Japanese calculation and 28.50 tok/s on an English explanation. Each run measured only the first 160 tokens of thinking. A separate run completed the calculation correctly. In an earlier test with a different set of 16 FFNs, the model repeated its reasoning and returned no answer on two of eight prompts. The Windows app offers only the eight-FFN option.

</details>

## Privacy and limitations

Normal use runs locally through an authenticated loopback server on `127.0.0.1`. Keep it local. The optional model download connects to Hugging Face and its delivery hosts over HTTPS. Existing local weights were used for this release. A fresh full download, authenticated proxies, other CPUs or GPUs, and physical high-DPI and multi-monitor setups were not verified. Download resumption is unsupported.

Review important answers against your sources. A model can miss conditions or invent details in either mode. This project modifies llama.cpp b12167. See [notices](NOTICE.txt), [the upstream MIT license](LLAMA-LICENSE.txt) and the bundled licenses. NVIDIA runtime components are for this app only. No new project-wide license is granted.
