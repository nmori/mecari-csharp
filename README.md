# mecari-csharp

[Mecari](https://github.com/google/mecari)（日本語の読み・アクセント推定器、C++）を
C# / .NET 10 に移植したものです。公開モデルをそのまま読み込み、解析だけでなく
学習・インポータ・各種ツールまで移植しています。

A C# / .NET 10 port of [Mecari](https://github.com/google/mecari), Google's
Japanese pronunciation and pitch-accent predictor.
<img width="1020" height="770" alt="image" src="https://github.com/user-attachments/assets/c65957dd-edb6-4496-a6d1-b63e4c4b67da" />

## 構成 / Layout

| Path | 内容 |
|---|---|
| [`csharp/`](csharp/README.md) | C# 移植本体（ライブラリ、CLI、MeCab 互換レイヤ、WPF サンプル、テスト） |
| `origin/` | 移植元 google/mecari（git サブモジュール）。ビルドとテストが `.proto`・データ表・テストデータを参照します |

## はじめかた / Getting started

```sh
git clone --recurse-submodules https://github.com/nmori/mecari-csharp.git
cd mecari-csharp/csharp
dotnet build Mecari.slnx
```

既に clone 済みなら `git submodule update --init` で `origin/` を取得してください。
モデルの入手方法・CLI・ライブラリとしての使い方は [csharp/README.md](csharp/README.md)、
MeCab からの移行は [csharp/src/Mecari.MeCabCompat/README.md](csharp/src/Mecari.MeCabCompat/README.md) を参照してください。

## ライセンス / License

Apache License 2.0（[LICENSE](LICENSE)）。移植元 Mecari と同じライセンスです。
