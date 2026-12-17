# Dense Chat v0.4.0 を Windows x64 で再ビルドする

**[English](BUILD.md)** ・ [日本語の使い方](README.ja.md)

アプリを使うだけなら [リリース](https://github.com/lube8163-lab/DenseChat/releases/tag/v0.4.0) の ZIP を展開してください。ここでは開発用に、独立した空の作業場所でエンジンとアプリを作り直します。モデルはビルドに使いません。

## 入力を固定する

1. [llama.cpp b12167](https://github.com/ggml-org/llama.cpp/tree/240d68fcfe0c2a1f298c8e18ca181368b1914259) の未変更ソースを `llama-src` に置きます。直下に `LICENSE`、`ggml`、`vendor`、`tools` などが必要です。
2. [b12167 の Windows x64 CUDA 12.4 版](https://github.com/ggml-org/llama.cpp/releases/download/b12167/llama-b12167-bin-win-cuda-12.4-x64.zip) を `llama-bin` に展開します。ZIP の SHA-256 は `2fcea9d2e62b481cfa7a7893a915d15962cca7fc86a9ef5fab83bcde54bfd411`。直下に DLL と `LICENSE-LLVM-OpenMP` が必要です。サーバーをリンクする際のエクスポート確認用に `llama-server-impl.dll` も残してください。
3. NVIDIA の [CUDA 12.9 Update 1 配布情報](https://developer.download.nvidia.com/compute/cuda/redist/redistrib_12.9.1.json) にある Windows x86_64 版の CUDA Runtime 12.9.79、cuBLAS 12.9.1.4 を使用します。`cuda` 直下にCUDA Runtime 付属の `LICENSE` と DLL 用の `bin` を用意します。cuBLAS のアーカイブの `LICENSE` は別途 `cuda` 直下に `LICENSE-cuBLAS` としてバイトを保って保存します。[CUDA 利用条件](https://docs.nvidia.com/cuda/archive/12.9.1/eula/index.html) と [同梱物の表記](NOTICE.txt) を確認してください。高速版のコンパイルには別途 CUDA Toolkit 12.9 の nvcc、ヘッダーと `cudart.lib` が必要です。
4. このソースを `DenseChat` に置き、上の 3 フォルダーを同じ親の下に置きます。空の `obj` と `dist` も同じ親の下に作成します。パスは短くしてください。

## ビルド

`CUDA_PATH` は CUDA 12.9 のルート、`CUDA_HOST_MSVC` は nvcc と組み合わせる MSVC 14.38.33130 のルート（`bin`、`include`、`lib` を含むディレクトリ）に設定します。x64 開発者コマンドプロンプトの主コンパイラは下記の版のままにします。1 回目は通常版、2 回目は高速版を `obj/fast` に生成します。両方が必要です。

x64 Native Tools Command Prompt で `cl`、`link`、`lib`、`dumpbin` が使えることを確認します。テストした構成は MSVC 14.51.36231、Windows SDK 10.0.26100.0、Python 3.12.14、.NET Framework 4.7.2 参照アセンブリ、.NET SDK 10.0.401 の Roslyn です。Python は標準ライブラリのみ必要です。別の .NET SDK は環境変数 `DENSE_SDK` で指定できますが、未検証です。

```bat
cd DenseChat
python -B build\compile.py ..\llama-src ..\llama-bin ..\obj
python -B build\compile.py ..\llama-src ..\llama-bin ..\obj "%CUDA_PATH%" "%CUDA_HOST_MSVC%"
python -B build\package.py ..\llama-src ..\llama-bin ..\cuda ..\obj ..\dist ..\cuda\LICENSE-cuBLAS
```

Python の最適化オプションは使用しないでください。検査に assert を使います。

- [compile.py](build/compile.py) が [差分](patch/dense-b12167.patch) を作業用のコピーに適用し、各ファイルの変換前後を [SHA-256](patch/hashes.json) で照合します。入力のソースは変更しません。MSVC のファイル名埋め込みを避けるため、コピーした一部のヘッダーに相対名の行指示を付けます。
- 高速版の [追加差分](patch/fast.patch) は通常版への適用後に重ね、[前後のハッシュ](patch/fast-hashes.json) を検査します。[rows.cu](patch/rows.cu) は SM 120 向けにコンパイルします。候補用の [語彙順位表](patch/rank.txt) と [Apache License 2.0](patch/Apache-2.0.txt) は内容を変えずに同梱します。
- `ggml-base.dll` 内のスケジューラは AVX-512 向けにビルドします。b12167 の DLL からインポートライブラリを生成し、server と speculative.cpp を同じ EXE にリンクします。ブラウザー用 UI は使用しません。
- [package.py](build/package.py) が WinForms アプリを x64 で作成し、固定の速度テスト用入力を埋め込みます。許可したファイルをまとめ、`dist` に ZIP と外側の SHA-256、ZIP 内に個別の SHA256SUMS.txt を作ります。
- 新しい場所に展開して `DenseChat.exe` を開き、[利用方法](README.ja.md) に沿って確認してください。`DenseChat.exe --selftest` はモデルなしで取得・保存・入力上限の簡易検査を行い、同じフォルダーの `selftest.txt` に結果を書きます。開発用の `--verify` では検査データがローカルに残るため、私的な会話は使用しないでください。

## 画面だけをビルドする

リポジトリ直下で次の PowerShell コマンドを実行すると、空の作業フォルダーに WinForms アプリを作成して、モデル不要の検査を実行します。検査対象には入力の改行・字下げ、本文が変更された場合の送信拒否、配信間隔と平均速度の計算が含まれます。通常のチャットには前述のエンジンと依存ファイルも必要です。

```powershell
python -B -c "import pathlib, sys; sys.path.insert(0, 'build'); import package; p = pathlib.Path('../ui-test').resolve(); p.mkdir(); package.app(p)"
Start-Process -Wait -FilePath ..\ui-test\DenseChat.exe -ArgumentList '--selftest' -WindowStyle Hidden
Get-Content ..\ui-test\selftest.txt
```

アイコンは `src/Terminal.ico` を使用します。図形からアイコンを作り直す場合だけ Windows 上の PowerShell 7 で `./build/mark.ps1` を実行してください。

公開 ZIP の通常エンジンは v0.3.0 の実行ファイルと DLL をそのまま使っています。リンカーの時刻や ZIP の更新日時が異なる場合があります。配布した ZIP の照合には Release のチェックサムを使ってください。

## 使用した外部 DLL の SHA-256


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
