# 告知ポスター工房(無料版)

[![Latest Release](https://img.shields.io/github/v/release/oogamiyuta/kokuchi-poster-koubou?label=release)](https://github.com/oogamiyuta/kokuchi-poster-koubou/releases)
[![License: GPL-3.0](https://img.shields.io/badge/license-GPL--3.0-blue.svg)](LICENSE)
[![BOOTH](https://img.shields.io/badge/BOOTH-Pro%20980%E5%86%86-fc4d50.svg)](https://booth.pm/ja/items/9386656?utm_source=github&utm_medium=readme&utm_campaign=poster)

無料版のダウンロードは [Releases](https://github.com/oogamiyuta/kokuchi-poster-koubou/releases) から。全4サイズ一括書き出し・テンプレート3種・複数プリセットの有料版Pro (980円) は [BOOTH](https://booth.pm/ja/items/9386656?utm_source=github&utm_medium=readme&utm_campaign=poster) で販売中です。


1回の入力で、単発配信の告知画像+X/Discord投稿文を生成する
Windows向けツール(VB.NET / WinForms、.NET 10)。

週間スケジュール表メーカーは既に存在するため、本ツールは「単発配信の告知」に絞り、
日本語環境ならではの面倒(25時表記、曜日自動表示、縦書き見出し、
禁則を意識した改行、全角半角の自動調整)に対応する。

![ポップテンプレートのサンプル(1280x720)](docs/samples/pop_1280x720.png)

## 無料版でできること

- 入力: 配信タイトル、サブタイトル/カテゴリ、日付、開始時刻
  (24〜29時の25時表記に対応し、曜日を自動表示)、配信先、配信者名、
  ハッシュタグ、立ち絵PNG(透過対応)、背景画像またはテーマカラー
- テンプレート: ポップ
  (GDI+描画、外部素材・有料フォント不使用、システムの日本語フォントを使用)
- 縦書き見出し(右端の帯)の切替
- PNG書き出し: 1280x720(YouTubeサムネ)/ 1200x675(X投稿)/
  1080x1080(正方形)/ 1080x1350(縦長)から、選択した1サイズを書き出し
  文字がはみ出さない自動フィット+禁則改行
- X投稿文・Discord告知文の同時生成とコピーボタン
  (Xの文字数は日本語1字=2、URL=23で数えて表示)
- スマホ縮小プレビュー(幅360px)と表示範囲ガイド(安全範囲/中央正方形/16:9中央)
- プリセット保存/読込(JSON、1件)
- クラッシュログ保存と、個人情報を含まない診断情報の書き出し

サンプル画像(ポップの実出力)は [docs/samples/](docs/samples/) にある。
ビルド済みzipは [Releases](https://github.com/oogamiyuta/kokuchi-poster-koubou/releases) から入手できる。

## 有料版との違い

有料版「告知ポスター工房 Pro」はBOOTHで980円で販売中。
https://booth.pm/ja/items/9386656?utm_source=github&utm_medium=readme&utm_campaign=poster

無料版で十分使えるが、以下の機能は有料版のみ。

| 機能 | 無料版 | 有料版 Pro(980円) |
| --- | --- | --- |
| テンプレート | ポップのみ | ポップ / ゲーミング・ダーク / ミニマル |
| PNG書き出し | 選択した1サイズずつ | 全4サイズ一括書き出し |
| プリセット | 1件 | 複数件(ファイルで保存/読込) |
| 25時表記・曜日・縦書き・投稿文生成 | ○ | ○ |

## 使い方

1. タイトル・日付・開始時刻などを入力する(プレビューは自動更新)
2. テーマカラーを選ぶ。立ち絵や背景画像も指定できる
3. プレビューサイズを選んで「このサイズでPNG保存」で保存する
4. X投稿文/Discord告知文はコピーボタンでそのまま貼れる

開始時刻は `21:00` のほか、深夜配信向けに `25:30` のような表記が使える。
曜日は入力した日付の曜日で表示される(金曜25時は「金曜」として告知される)。

## 動作環境・開発

- 動作環境: Windows(.NET 10)
- 開発: .NET 10 SDK(Windows)
- ビルド: `dotnet build -c Release`
- 自動検証: `StreamAnnounceMaker.exe --selftest [出力フォルダ]`
  - 受け入れ基準は [ACCEPTANCE.md](ACCEPTANCE.md)
  - ポップ×全サイズのサンプル生成、寸法・非空白・はみ出し・
    立ち絵位置の機械判定、投稿文の期待文字列一致、日付境界、異常系、
    プリセットのラウンドトリップ、無料版の範囲までを自動実行し、合否一覧を出す
  - 終了コード0=全合格。ログは出力フォルダの `selftest.log`、
    サンプル画像は `samples/` に残る(目視確認用)
- CI: `.github/workflows/build-selftest.yml`
  (windows-latestでビルド+selftest、失敗時にログとサンプルをartifact保存)

ロジック(25時表記・曜日、X文字数、禁則改行、文字自動フィット、投稿文生成)は
UIから分離してあり、selftestから直接検証できる。

## ライセンス

Copyright (C) 2026 Kokuchi Poster Koubou contributors

本ソフトウェア(無料版)は GNU General Public License v3.0(GPL-3.0)で
配布する。全文は [LICENSE](LICENSE) を参照。

- 利用・改変・再配布はGPL-3.0の条件に従うこと
  (改変版を配布する場合は、ソースコードの公開などGPL-3.0の義務がかかる)
- 本ツールで生成した画像は、商用利用可・クレジット表記不要で自由に使える
  (生成画像はGPL-3.0の対象ではない)
- 無保証。利用により生じた損害について作者は責任を負わない
- 製品名「告知ポスター工房」とロゴはライセンス対象外(商標として留保)

## セット（BOOTH）

- 配信者セット（告知ポスター工房＋切り抜きマーカー＋字幕辞書工房、単品合計2,940円→1,980円、2027年1月5日まで）: https://booth.pm/ja/items/9402077?utm_source=github&utm_medium=readme&utm_campaign=set20270105
