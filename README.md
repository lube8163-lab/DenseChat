# Dense Chat v0.4.0

**[日本語で読む](README.ja.md)** · [Download for Windows x64](https://github.com/lube8163-lab/DenseChat/releases/download/v0.4.0/DenseChat-0.4.0-rtx5070-win-x64.zip) · [SHA-256](https://github.com/lube8163-lab/DenseChat/releases/download/v0.4.0/DenseChat-0.4.0-rtx5070-win-x64.zip.sha256) · [Release notes](https://github.com/lube8163-lab/DenseChat/releases/tag/v0.4.0) · [Build from source](BUILD.md)

Run **Qwen3.8 27B** locally on a desktop **RTX 5070 12 GB** and a compatible CPU. Follow the live token rate, see how long it took to get the first response, and save a performance chart without sharing your chat. The Windows interface is in Japanese. [Button guide](#controls)

**Normal is the default.** This release adds **Fast (experimental)** for the same Q4_K_M model. Fast skips part of the computation. It can change answers, introduce mistakes or repeat text. Speed varies with the prompt, memory pressure and hardware.

![One warm run of the built-in speed test in Fast mode, with extra CPU work](docs/benchmark-speed.png)

[See the benchmark screen](docs/benchmark.png) · One run on the test PC with the CPU+12 placement. The plot shows the recent pace. The large number is the average between the first and last delivered token IDs.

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

Fast verifies up to five positions in a pass, processes attention in groups of up to two positions and prefetches the FFNs it runs. For draft predictions it selects 98,304 vocabulary rows using the prompt, confirmed history and a [token ranking](NOTICE.txt). The target still scores the full vocabulary. Input processing keeps all FFNs. Both modes use the same quantized weights, template, F16 KV cache and greedy decoding.

The app chooses how much FFN work to give the CPU at startup. Fast uses the main placement at 11,500 MiB free or more, `CPU+10` at 11,350–11,499 MiB and `CPU+12` at 11,250–11,349 MiB. These numbers are CPU blocks per layer in layers 34–63, indexed from zero. **Every Fast placement skips the same eight FFNs.** Placement can also affect results. If free memory is insufficient, the app reports the requirement. You can switch back to Normal.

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

**Windows ZIP, one run per mode.** Ryzen 7 9850X3D, RTX 5070 12 GB, driver 581.80, 32 GiB RAM, Windows 11, eight CPU threads and one sequence. The built-in speed test warms up, then generates exactly 192 tokens from 333 input tokens. Normal retains its earlier 2,048 benchmark context. Fast uses 8,192. The different contexts and CPU placements matter.

| Mode | Delivered tok/s | First text | Test time | p95 token gap |
| --- | ---: | ---: | ---: | ---: |
| Normal | 22.32 | 1.18 s | 9.73 s | 115.50 ms |
| Fast CPU+12 | 24.75 | 1.08 s | 8.79 s | 118.92 ms |

Test time excludes startup and warm-up. First text can be thinking. The p95 column measures the 95th percentile of gaps between delivered IDs. The faster average still had a slightly longer p95 gap.

In a separate two-turn Japanese chat (8,192 context, 2,048 output budget), **Normal finished the first answer in 20.95 s and Fast in 25.65 s**, including verification and startup. The follow-up took 4.01 s and 2.72 s respectively. Both got the correction and total right. Output lengths and disk reads varied. The extracted ZIP was also checked with a 4,462-token input, an English mid-chat mode change, stops during thinking and writing, and a new chat. The Fast runs used CPU+12. The other two placements were not benchmarked in this ZIP.

<details>
<summary>Earlier research results on the main placement</summary>

The research engine used the main Fast placement on the same PC. On 28 regression questions the aggregate rate went from 20.84 to 26.14 tok/s. On 12 questions held out from method selection it went from 21.41 to 29.33 tok/s. Across all 40, total delivered IDs after the first ID of each response divided by total delivery time gave 20.97 and 26.87 tok/s. The task rubric passed 38/40 and 39/40. Combined completion time excluding engine startup fell by 37.6%. Fast also produced fewer tokens. These small samples do not establish general accuracy or a guaranteed speed.

</details>

## Privacy and limitations

Normal use runs locally through an authenticated loopback server on `127.0.0.1`. Keep it local. The optional model download connects to Hugging Face and its delivery hosts over HTTPS. Existing local weights were used for this release. A fresh full download, authenticated proxies, other CPUs or GPUs, and physical high-DPI and multi-monitor setups were not verified. Download resumption is unsupported.

Review important answers against your sources. A model can miss conditions or invent details in either mode. This project modifies llama.cpp b12167. See [notices](NOTICE.txt), [the upstream MIT license](LLAMA-LICENSE.txt) and the bundled licenses. NVIDIA runtime components are for this app only. No new project-wide license is granted.
