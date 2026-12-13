# Mecari C# サンプル（WPF）：入力するとすぐ読みとアクセントが出るアプリ

公開Web版と同じく、日本語を入力するとその場で読みとピッチアクセントの予測を表示する、Windows 用の GUI アプリです。
解析は C# 版 Mecari（`../../src/Mecari`）がアプリの中で行います。WASM もサーバーも使いません。

## 起動

`csharp/` で次を実行します。

```sh
dotnet run --project sample/Mecari.Sample.Wpf
```

動かすには Windows と .NET 10 SDK が必要です。

公開されているモデル（`mecari_*.bin.xz`）は、次の順に探します。

1. `--models <ディレクトリ>`（例：`dotnet run --project sample/Mecari.Sample.Wpf -- --models D:\models`）
2. 環境変数 `MECARI_MODELS_DIR`
3. 実行ファイルの場所か作業ディレクトリから上の階層へたどって、最初に見つかる `.models` か `csharp/.models`

見つかったモデルが上部のボタンに並びます。`mecari_pron_aligner.bin` が同じ場所にあれば、ふりがな表示で漢字の部分だけにルビを振ります。

## できること

- **読み・アクセント表示**：語ごとに読みを並べ、線の高さで音の高低を描きます。
  - 線が下がる所がアクセントの下がり目（核）です。
  - 読みの間の小さなすき間は、アクセント句の切れ目です。
  - アクセントが出るのは `*_pitch` モデルのときだけです。
- **ふりがな表示**：公開Web版と同じ対応付けで、かなと同じ部分にはルビを振りません。
- **トークンの詳細**（下部の「トークンの詳細」を開く）：表層形、正規化後の文字列、読み、アクセント（`^3` は句頭・3型）、数詞などの読み上げか、外国語か、を一覧にします。
- **モデルの切り替え**：ボタンで切り替えます。初めて使うモデルは読み込みに数秒かかります。
- 語にマウスを乗せると、読みとアクセントがツールチップに出ます。

## 構成

| ファイル | 役割 |
|---|---|
| `MainWindow.xaml` | 画面のレイアウト（モデル切り替え、入力欄、結果、詳細の表） |
| `MainWindow.xaml.cs` | 入力が止まって 0.12 秒たったら別スレッドで解析し、結果を描画する |
| `PitchContour.cs` | Mecari のアクセント注記（句頭・核の位置）から、モーラごとの高低を計算する |
| `AnalyzeService.cs` | `MecariWebDemoEngine.Analyze` の結果を、モーラ分割とふりがなの区切りを付けた表示用データにする |
| `ModelCatalog.cs` | モデルを探し、モデルごとに `MecariWebDemoEngine` を初回利用時に読み込む |

自分のアプリに組み込むなら、`Mecari.WebDemo.MecariWebDemoEngine` か `Mecari.MecariAnalyzer`（`csharp/README.md` を参照）を使います。
どちらも読み込み後はスレッドセーフで、1文あたり数ミリ秒〜数十ミリ秒で解析できます。
