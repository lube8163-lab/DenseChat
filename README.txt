Dense Chat 0.4.0   |   Windows x64   |   Qwen3.8 27B

Quick start in English
Extract the entire ZIP to a new local folder. Read 利用条件.txt and licenses/.
Unsigned Windows 11 x64 build for one RTX 5070 12 GB, 32 GiB RAM and an
AVX-512F CPU. Requires .NET Framework 4.7.2+ and the Visual C++ v14 x64 runtime.
Start DenseChat.exe. Choose GGUF を選択 to open the exact local file below.
モデルを取得 downloads the model only after confirmation. Ctrl+Enter sends.
Enter adds a newline. 設定 opens settings. 停止 stops generation.

NORMAL starts by default. 高速（実験） offers experimental Fast mode for
8,192 context. Confirm with はい to skip eight FFNs during generation. Answers
and accuracy can change. Repetition and wrong answers are possible. No speed
guarantee. 通常に戻す restores Normal with the conversation intact. 新しい会話
clears it and restores Normal. 速度テスト runs a separate 333 → 192 test
with a 2,048 context in Normal and 8,192 in Fast. CPU+10 and CPU+12 indicate
more CPU work when free VRAM is below 11,500 and 11,350 MiB respectively.
Free RAM must be at least 15,800 MiB. Free VRAM must be at least 11,060 MiB
in Normal or 11,250 MiB in Fast. Local inference. No weights in this ZIP.
English guide and checksums at https://github.com/lube8163-lab/DenseChat

起動する
1. ZIP を PC 内の新しいフォルダーに「すべて展開」します。古い版との混在は避けてください。
   同梱の「利用条件.txt」と licenses を読み、条件を確認してください。
2. DenseChat.exe を開きます。管理者権限は不要です。未署名の実験版です。
   入手元と Release の SHA-256 を確認し、OS の保護機能は有効なまま使用してください。
3. 「設定」の「GGUF を選択」で手元の Qwen3.8-27B-Q4_K_M.gguf を指定します。
   すでにファイルがある場合は再取得不要です。
4. 下の欄に質問を入力し「送信」か Ctrl ＋ Enter。Enter だけで改行します。
   初回はファイル全体の SHA-256 を確認してから推論エンジンを起動します。

対象とする PC
・Windows 11 x64 と AVX-512F 対応の AMD Zen 4 / Zen 5 相当の CPU が必要です。
  実測は AMD Ryzen 7 9850X3D、GeForce RTX 5070 12 GB 1枚、RAM 32 GiB。
  ほかの CPU、GPU、OS や複数画面の構成は未確認です。本版の GPU 検出は RTX 5070 専用です。
・NVIDIA ドライバー付属の nvidia-smi、.NET Framework 4.7.2 以上、Visual C++ v14 x64 が必要です。
  https://learn.microsoft.com/ja-jp/cpp/windows/latest-supported-vc-redist
  Python、CUDA Toolkit、開発環境、外部の推論サーバーは起動に不要です。
・必要な空きの目安は RAM 15,800 MiB 以上、通常の VRAM 11,060 MiB 以上です。
  起動前の確認で空きが足りない場合や GPU が 83℃ 以上の場合は理由を表示します。
  起動後もほかのアプリの負荷で失速やエラーが起きることがあります。
・展開だけで約1.42 GB、重みの新規保存には別に17 GiB以上の空きを用意してください。

対応モデルは次の1ファイルだけです
  kabe0515/memt-Qwen3.8-27b-nf4-gguf
  https://huggingface.co/kabe0515/memt-Qwen3.8-27b-nf4-gguf
  固定リビジョン   9819ed9c19dfd0d1ca832fb4823f0cfdcf73d918
  ファイル         Qwen3.8-27B-Q4_K_M.gguf
  容量             16,810,714,592 バイト
  SHA-256          3fcd6dc9d5e83704bf9007845227319b185d5c9e1726d0343f23031b1daa6b48

重みは同梱していません。ファイルがない場合だけ、配布元と原モデルの条件を確認して
「モデルを取得」を押してください。確認画面の後、固定ドライブの新しい保存先を選びます。
処理にはインターネット接続が必要です。外部への送信内容に会話は含みません。
Hugging Face への HTTPS 接続とその配信先を利用し、既存ファイルは上書きしません。
容量やハッシュが合わないファイルを読み込みません。認証必須・プロキシ必須の環境は未対応です。
従来版で配信先、先頭部分の取得、保存と検証の小規模試験まで確認しました。全量の再取得は未検証です。

モードを選ぶ
・起動時は「通常」です。文脈 8,192 で「高速（実験）」を押し、確認後に切り替えます。
  高速は生成時に 8 層の FFN を省き、内蔵 MTP の候補を最大 4 個にします。
  回答や精度が変わり、誤りや繰り返しが増える可能性があります。速くなる保証はありません。
・高速の起動には空き VRAM 11,250 MiB 以上が必要です。11,500 MiB 未満では
  CPU 分担を増やし、11,350 MiB 以上なら CPU+10、それ未満なら CPU+12 と表示します。
・応答後または停止後に「通常に戻す」で履歴を保って戻れます。切替後は全履歴を再処理します。
  以前の発言はそのまま残ります。「新しい会話」は履歴を消去し、通常に戻ります。

会話を続ける
・初期設定は文脈 8,192、思考と回答の合計上限 2,048 トークンです。
  入力には過去のやり取りと思考も含みます。足りない場合は必要な量を表示します。
  「思考を表示」をオフにしても計算量と履歴は変わりません。回答前の待ちが長くなることがあります。
・「停止」の後は届いたところまでを履歴に残します。受信を打ち切り、推論用の状態を消して、
  次の送信時に履歴を処理し直します。高速時や消去を確認できない場合はエンジンを起動し直します。
  応答が始まる前の停止やモデルの切り替えなどでも、読み込みが必要になることがあります。
・「新しい会話」を選ぶと以前の会話は以後の質問に加えません。
  会話の保存・復元機能はありません。必要な回答は終了前にコピーしてください。
・通常起動中の会話は PC 内のエンジンで処理します。127.0.0.1 の一時ポートと
  起動ごとの認証を使用します。エンジンを直接公開しないでください。
  このフォルダーに別の実行ファイルや DLL を追加しないでください。

画面の読み方
・チャットは Enter で改行、Ctrl + Enter で送信します。行末コードを LF に揃えます。
  空行や字下げ、先頭と末尾の改行を保ちます。空白のみの入力や会話区切り記号は送信できません。
・初期状態では思考を折りたたみます。「思考を表示」で展開できます。
・CTX は全体の文脈枠、OUT は 1 回の思考と回答の合計上限です。
・平均生成速度は最初と最後の配信 ID の間隔から求めます。思考を含み、読み込み時間を除きます。
  生成ペースは約 1 秒の移動平均です。最初の約 0.45 秒は線を描かず、同時受信分はまとめます。
・初回受信は思考を含む最初のテキストまで、本文開始は思考終了後の最初の本文までの秒数です。
  会話の合計時間には初回の照合・起動も含みます。実際に文字が描画される時刻とは少しずれます。
・「画像を保存」はモデル・GPU・直近の速度とグラフ・計測条件だけを PNG に書き出します。
  入力と回答、ファイルパスを含みません。外部へ自動投稿しません。

速さの確認
・「速度テスト」は選択中のモード（通常は文脈 2,048、高速は 8,192）で暖機後 333 入力、192 固定出力で計測します。
  固定テストの初回受信と合計時間は準備・暖機を終えた後の値です。準備時間を別に表示します。
  TTFT は初回受信まで、p95 は隣り合う配信 ID の間隔の 95 パーセンタイルです。
  MTP はモデルの候補採用数と提案数です。実際の会話の速度は内容やほかの処理に左右されます。
・「会話に戻る」か次の送信で元の会話を続けられます。次の送信では履歴を処理し直します。
・信頼できるローカルモデルを指定して開くには DenseChat.exe --model "モデルの絶対パス" を使えます。
  送信や速度テストを始めるまでモデルを読み込みません。

使い方と更新情報
https://github.com/lube8163-lab/DenseChat/releases/tag/v0.4.0
