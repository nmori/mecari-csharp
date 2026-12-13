# Mecari.MeCabCompat — MeCab から Mecari へ差し替えるための互換レイヤー

MeCab を呼んでいる C# コードを、ほぼそのままで Mecari（読みとピッチアクセントの予測）に切り替えるためのライブラリです。
名前空間は MeCab と同じ `MeCab` にしてあるので、多くの場合は参照先をこのプロジェクトに替えるだけで動きます。

```xml
<ProjectReference Include="path/to/csharp/src/Mecari.MeCabCompat/Mecari.MeCabCompat.csproj" />
```

モデルは `-d <フォルダ>` か `-m <モデルファイル>` で指定します。
指定がなければ、環境変数 `MECARI_MODELS_DIR`、上の階層の `.models` か `csharp/.models` の順に探します。
フォルダを指定したときは、次の順で最初に見つかったモデルを使います。

1. `mecari_readings_pitch.bin.xz`
2. `mecari_readings.bin.xz`
3. `mecari_prons_pitch.bin.xz`
4. `mecari_prons.bin.xz`
5. `mecari_tenji.bin.xz`

## 3 つの呼び方

### 1. MeCab.DotNet 風（`MeCabTagger`）

```csharp
using MeCab;

using var tagger = MeCabTagger.Create();            // 引数は MeCab と同じ書式: "-Owakati", "-d dir" など
Console.Write(tagger.Parse("東京都に行きました。"));
// 東京	*,*,*,*,*,*,*,トウキョウ,トウキョウ
// 都	*,*,*,*,*,*,*,ト,ト
// ...
// EOS

foreach (MeCabNode node in tagger.ParseToNodes("東京都に行きました。"))
{
    if (node.Stat is MeCabNodeStat.Bos or MeCabNodeStat.Eos) continue;
    Console.WriteLine($"{node.Surface} {node.Reading} {node.AccentedPron}");
}
```

- `ParseToNode` は BOS ノードを返し、`Next` / `Prev` でたどれます。
- `ParseToArray` は BOS/EOS を除いた配列を返します（NMeCab の `Parse` に相当）。

### 2. MeCab 本家 SWIG バインディング風（`Tagger` / `Node`）

```csharp
using MeCab;

var tagger = new Tagger("-Owakati");
Console.Write(tagger.parse("東京に行く"));          // 東京 に 行く
for (Node? n = tagger.parseToNode("東京に行く"); n != null; n = n.next)
    Console.WriteLine($"{n.surface}\t{n.feature}");
```

### 3. C API 風（`mecab_*` 関数）

```csharp
using static MeCab.MeCabApi;

var mecab = mecab_new2("-Oyomi");
Console.Write(mecab_sparse_tostr(mecab, "東京に行く"));   // トウキョウニイク
mecab_destroy(mecab);
```

C と同じく、失敗すると `null` を返し、`mecab_strerror` で理由を取り出せます。

## 出力の中身（MeCab との違い）

Mecari は読みとアクセントを予測するもので、品詞や原形は予測しません。

- **`Feature`**：IPADIC と同じ 9 列（`品詞,品詞細分類1,品詞細分類2,品詞細分類3,活用型,活用形,原形,読み,発音`）です。
  - 品詞から原形までの 7 列は `*` です。
  - 読み・発音の列には Mecari の予測がカタカナで入ります。読みモデル（`mecari_readings*`）では両方とも読み（トウキョウ）、発音モデル（`mecari_prons*`）では両方とも発音（トーキョー）です。
  - 句読点などの記号は、IPADIC と同じく表層形をそのまま読みにします。
  - 読めない語は MeCab の未知語と同じ 7 列（`*,*,*,*,*,*,*`）で、`Stat` は `Unk` です。
- **IPADIC の列名でも読めます**：`PartsOfSpeech`、`Reading`、`Pronunciation` など（NMeCab の `MeCabIpaDicNode` と同じ名前）。
- **区切り方は Mecari のモデルに従います**：IPADIC とは違うことがあります（例：数字の「1,234」は 1 語）。
- **`-O` の書式**：既定のほかに `wakati`、`yomi`、`mecari` が使えます。`mecari` は「表層形＋タブ＋アクセント記号付きの発音」です。
- **使えない引数**：`-N`（n-best）、`-F` などのノード書式は使えません。指定すると `ArgumentException` になります。`-r` / `-u` / `-a` などは受け付けて無視します。
- **値の単位**：`Length` / `RLength` / `BPos` / `EPos` は MeCab と同じく UTF-8 のバイト数です。
- **ダミーの値**：MeCab にあって Mecari では計算しない値（`PosId`、`Cost`、`Alpha` など）は 0 です。
- **入力の正規化**：全角英字や㈱などは解析前に正規化しますが、`Surface` は入力のままです。正規化後の文字列は `NormalizedSurface` で取れます。
- **複数行の入力**：1 行ずつ解析します。`Parse` の出力は行ごとに `EOS` で区切ります（`mecab` コマンドと同じ）。

## Mecari ならではの情報

`MeCabNode` には MeCab にない次の情報があります。

| プロパティ | 内容 |
|---|---|
| `Pron` | 読み（ひらがな） |
| `AccentedPron` | アクセント記号付きの読み。`^` が句頭、`!` が下がり目。例：`^とーきょ!ー` |
| `AccentType` | アクセント型（0 = 平板、n = n モーラ目のあとで下がる）。アクセントのないモデルでは null |
| `PhraseStart` | アクセント句の始まりかどうか |
| `Prons` | 読みの部分ごとの詳細。数字などは複数の部分に分かれる |
| `IsSemiotic` | 数字・日付・金額などとして読み上げた語かどうか |

アクセントが入るのは `*_pitch` モデルのときだけです。

## そのほか

- `MeCabTagger` はスレッドセーフで、複数のスレッドから同時に `Parse` を呼べます（MeCab と違う点）。
- モデルはプロセス内で共有するので、同じモデルの Tagger を何度作っても読み込みは最初の 1 回だけです（数秒）。
