# CastSieve

生成AI画像に埋め込まれたプロンプトからキャラクターを判別して、キャラクター別のフォルダに仕分ける、Windows と Mac のアプリです(C# / Avalonia / .NET 10)。

キャラクターかどうかは、プロンプトのタグを **Danbooru のタグ情報(カテゴリ: character)** で調べて判断します。メタデータが消えている画像は、オプションで画像そのものからキャラクターを推定することもできます。

![CastSieve のメイン画面。上に入力・出力フォルダとオプションのタブ、下に解析結果の一覧があり、サムネイル・メタデータの種類・検出キャラクター・仕分け先・状態が仕分け先ごとにまとまっている](docs/images/main.png)

## 機能

- **解析してから実行**: まず「解析して確認」で仕分け結果を一覧で確認し(ファイルは変更しません)、問題なければ「この結果で実行」でコピーまたは移動します
- **手で直せる**: 一覧で右クリック(または `F2`)して、選んだ画像の仕分け先を手で決められます
- **複数キャラの扱い**: `_multiple` にまとめる / 最初の1人のフォルダに入れる / 各キャラのフォルダにコピー、から選べます
- **上書きリスト**: `タグ,フォルダ名` の CSV で、フォルダ名を好きな名前に変えられます(例: `hatsune miku,初音ミク`)
- **画像からの推定(任意)**: メタデータのない画像や、タグからキャラクターが分からなかった画像を WD Tagger のモデルで解析し、キャラクターを推定します。GPU(DirectML)にも対応しています
- **一覧の表示**: サムネイル、仕分け先ごとのグループ表示、列での並べ替え、ダークモード
- **ログ**: 実行すると、出力フォルダに `sort_log_日時.csv`(元ファイル・メタデータの種類・検出したキャラクター・仕分け先)を保存します

### 対応しているメタデータ

- AUTOMATIC1111 / Forge: PNG の `parameters`、JPEG / WebP の Exif UserComment
- NovelAI: PNG の `Comment` / `Description`(V4 のキャラクター別プロンプトを含む)
- ステルス PNGInfo: 通常のメタデータがない PNG / WebP の、アルファチャンネルに埋め込まれた情報(NovelAI と、同じ形式で書き込む A1111 / Forge の拡張機能)
- ComfyUI: PNG の `prompt`(KSampler の positive につながるノードをたどり、ネガティブは除く)
- InvokeAI: PNG の `invokeai_metadata`

## ダウンロード

[Releases](https://github.com/yuu10/CastSieve/releases) からダウンロードしてください。インストールは不要で、.NET も入れる必要はありません。

| OS | ファイル | 起動のしかた |
|---|---|---|
| Windows 10 / 11(64 ビット) | `CastSieve-<バージョン>-win-x64.zip` | 展開して `CastSieve.exe` を実行 |
| Mac(Apple シリコン、**試験版**) | `CastSieve-<バージョン>-osx-arm64.zip` | 下の「Mac で初めて起動するとき」を参照 |
| Mac(Intel、**試験版**) | `CastSieve-<バージョン>-osx-x64.zip` | 同上 |

Mac 版は 2.0.0 からです。GitHub の Mac で起動までを確かめていますが、実機での操作はまだ確認していません。

### Mac で初めて起動するとき

Apple の公証を受けていないため、そのままでは開けません。`CastSieve.app` をアプリケーションフォルダに移し、ターミナルで次を実行してから開いてください。

```
xattr -cr /Applications/CastSieve.app
```

### Windows で初めて起動するとき(SmartScreen の警告)

CastSieve の exe にはコード署名をしていません。そのため、ダウンロードした exe を初めて開くと、「Windows によって PC が保護されました」という画面が出ることがあります。

起動するには、「詳細情報」をクリックしてから「実行」を押してください。2回目からは表示されません。

ウイルス対策ソフトが誤って警告することもあります。気になる場合は、下の「開発者向けの情報」の手順でソースコードからビルドしてください。

## 動作環境

- Windows 10 / 11(64 ビット)、または macOS 12 以降(試験版)
- インターネット接続(Danbooru への問い合わせと、モデルのダウンロードに使います。2 回目以降はキャッシュを使います)
- 画像からの推定を GPU で動かす場合は、DirectX 12 に対応した GPU(なければ CPU で動きます)。Mac 版は CPU だけで動きます

## 使い方

1. 入力フォルダを選ぶ(ドラッグ&ドロップでも指定できます)。出力フォルダはその中の `sorted` になります。別の場所にしたいときは、続けて出力フォルダを選びます
2. 「解析して確認」を押し、一覧で仕分け結果を確認する(ファイルは変更されません)
3. 必要なら、一覧で右クリック(または `F2`)して、選んだ画像の仕分け先を手で直す
4. 問題なければ「この結果で実行」を押す(コピーか移動かは「操作」で選びます)。再解析はせず、確認した結果のとおりに仕分けます。設定を変えると結果は無効になり、解析し直しが必要です(「操作」の切り替えを除く)

詳しい使い方は、アプリのメニュー「ヘルプ」→「使い方」(`F1`)で開くマニュアルにあります。

### 仕分け先の特別なフォルダ

| フォルダ | 入る画像 |
|---|---|
| `_unknown` | プロンプトはあるが、キャラクターのタグがない(画像からの推定でも決まらなかった) |
| `_no_metadata` | メタデータがない(画像からの推定でも決まらなかった) |
| `_multiple` | 複数のキャラクターが含まれる(「複数キャラ」の設定による) |

### オプション

| タブ | 項目 | 説明 |
|---|---|---|
| 基本 | サブフォルダも対象 | 入力フォルダの下のフォルダも読む |
| 基本 | 操作 | コピー / 移動 |
| 基本 | 複数キャラ | `_multiple` に入れる / 最初の1人のみ / 各フォルダにコピー |
| 判別 (Danbooru) | Danbooruで判別 | オフにすると通信せず、キャッシュと簡易判定のみで仕分け |
| 判別 (Danbooru) | 別名タグも解決 | 初回のみ時間がかかる(存在しないタグ 1 つにつき 1 リクエスト) |
| 判別 (Danbooru) | 最小投稿数 | 投稿数がこの値未満のキャラクタータグを無視(誤検出対策) |
| 画像から推定 | 使う / タグで分からない画像も / モデル / しきい値 / GPU | 下の「画像からの推定」を参照 |
| 仕分け先 | 空白を `_` に | フォルダ名の空白を `_` に置き換える |
| 仕分け先 | `_unknown` / `_no_metadata` も仕分ける | オフにすると、その画像は「対象外」になり動かさない |
| 上書きリスト | ファイル | `タグ,フォルダ名` の CSV。Danbooru の判定より優先(例: `hatsune miku,初音ミク`) |

## 通信とデータの保存

- **Danbooru**: 送るのはタグ名だけです。画像や、画像のファイル名・パスは送りません。リクエストの間隔は 250ms 以上空けています
- **Hugging Face**: 「画像から推定」を初めて使うとき、確認のうえでモデルをダウンロードします
- これ以外の通信(利用状況の送信など)はしません
- 設定、Danbooru の問い合わせ結果のキャッシュ、モデルは `%LOCALAPPDATA%\CastSieve\`(Mac は `~/Library/Application Support/CastSieve/`)に保存します。アンインストールするときは、このフォルダも消してください

## 制限事項

- ステルス PNGInfo は、画像の縮小、JPEG への変換、透明度の削除などで壊れると読めません。RGB に埋め込む方式(拡張機能の `rgb` モード)には対応していません
- SNS などでメタデータが消された画像は、標準では `_no_metadata` に入ります(「画像から推定」をオンにすると推定できます)
- 画像からの推定は、投稿数の多い有名なキャラクターほど当たりやすく、マイナーなキャラクターや自作のキャラクターは苦手です
- `solo` のようなタグがなくても、プロンプトに複数のキャラクターが含まれれば、複数キャラとして扱います

## 更新履歴

- **2.0.0** Mac に対応した(試験版)。Windows 版も同じ新しい画面(Avalonia)に置き換えた
- **1.9.0** NovelAI の「ステルス PNGInfo」(アルファチャンネルに埋め込まれたメタデータ)を読めるようにした。通常のメタデータが消えていても、これが残っていれば仕分けられる
- **1.8.2** 「中止」ボタンを、押せるときは赤で表示するようにした。ダークモードのチェックボックスを、オンとオフが見分けやすい見た目にした
- **1.8.1** 入力フォルダを変えると、出力フォルダもその中の `sorted` に変わるようにした
- **1.8.0** .NET 10 に移行した(配布用の exe に含まれるランタイムが .NET 10 になった。使い方は変わらない)
- **1.7.0** メタデータはあるがタグからキャラクターが見つからなかった画像も、画像から推定するようにした(オプション「タグでキャラクターが分からない画像も推定」、標準でオン)
- **1.6.0** 最初の公開版

## ライセンス

CastSieve は [MIT License](LICENSE) で配布しています(Copyright (c) 2026 yuto)。

### 使用しているライブラリ

- [SkiaSharp](https://github.com/mono/SkiaSharp)(MIT License)— 画像の読み込みと縮小
- [ONNX Runtime](https://github.com/microsoft/onnxruntime)(MIT License)— 画像からの推定
- [DirectML](https://github.com/microsoft/DirectML)(Microsoft Software License Terms)— 推定の GPU 実行(Windows のみ)
- [Avalonia](https://github.com/AvaloniaUI/Avalonia)(MIT License)— 画面の部品
- .NET 10 ランタイム(MIT License)— 配布用の exe に含まれています

これらのライセンス文は [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) にあります。`LICENSE` と `THIRD-PARTY-NOTICES.txt` は、ビルド・発行のたびに出力先へコピーされます。配布するときは、この2つを exe と一緒に入れてください。

### モデルとデータ

- 画像からの推定に使う [WD Tagger v3](https://huggingface.co/SmilingWolf)(SmilingWolf)のモデルは Apache License 2.0 です。CastSieve には同梱せず、利用者が Hugging Face から直接ダウンロードします
- キャラクターの判別には [Danbooru](https://danbooru.donmai.us/) の公開 API を使います。CastSieve は Danbooru とは関係のない非公式のツールです

## 開発者向けの情報

### ビルドと実行

必要なもの: .NET 10 SDK

```
dotnet test                                    # テスト(Core のみ。Linux/macOS でも可)
dotnet run --project src/CastSieve.Desktop     # GUI を起動
dotnet publish src/CastSieve.Desktop -c Release -r win-x64 --self-contained false
```

`CastSieve.sln` を Visual Studio 2026 で開いてもビルドできます。

main へのプッシュと PR のたびに、GitHub Actions でビルドとテストが通るかを確かめています(`.github/workflows/build.yml`)。

### Mac 版(試験版)

- 対象は macOS 12 以降(Intel / Apple シリコン)です。推定は CPU で行います(DirectML は Windows だけのため)
- ONNX Runtime は `CastSieve.Core.csproj` で OS ごとに切り替えます。Windows は DirectML 版の 1.20.1、Mac は 1.19.2 です(1.20 以降の Mac 用ライブラリは macOS 13.3 以降が必要なため)
- `.app` は `tools/make_macos_app.sh` で作ります。署名はアドホックで、Apple の公証は受けていません。ダウンロードした `.app` は、`xattr -cr CastSieve.app` を実行してから開きます
- GitHub Actions では、Mac でのテストと、`.app` が起動するかの確認までを行います
- 設定やモデルは `~/Library/Application Support/CastSieve` に保存します

### リリースの手順

1. `Directory.Build.props` の `<Version>` を上げて、main にマージする
2. 同じバージョンのタグを付けて push する(例: `git tag v1.6.0` → `git push origin v1.6.0`)
3. GitHub Actions(`.github/workflows/release.yml`)が、テストのあと自己完結型の単一 exe(.NET のインストール不要)を発行し、`LICENSE` と `THIRD-PARTY-NOTICES.txt` と一緒に zip にまとめて、Releases に**下書き**で載せる。続けて Mac 版の zip(Intel / Apple シリコン)も下書きに加える。タグと `<Version>` が違うと止まる
4. Releases で下書きを開き、「変更点」を書いて「Publish release」を押す

単一 exe は、ONNX Runtime・DirectML・Skia のネイティブ DLL を中に持ち、起動時に一時フォルダへ展開します(`IncludeNativeLibrariesForSelfExtract`)。exe は約 70MB です。起動を速くするため、ReadyToRun でコンパイルしています。

マニュアルの元は `src/CastSieve.Desktop/manual.html` で、アプリに埋め込まれます。アイコンは `src/CastSieve.Desktop/Assets/app.ico` です。

### キャラクター判別の仕組み

1. 画像のメタデータからポジティブプロンプトを取り出し、重み `(tag:1.2)`、強調 `[]{}`、`<lora:...>` を除いてタグに分解
2. 未知のタグをまとめて Danbooru API に照会し、**カテゴリ 4 (character)** のものをキャラクターとみなす
   - 一括照会 `tags.json?search[name_comma]=...`(40 タグずつ)。サーバーが受け付けない場合は 1 タグずつの照会に自動で切り替え
   - Danbooru に存在しないタグは、有効な**別名 (tag alias)** を探して正規タグで再判定(`ganyu` → `ganyu_(genshin_impact)`)
3. 結果は `%LOCALAPPDATA%\CastSieve\danbooru_tags.json` にキャッシュ(見つかったタグ 30 日、見つからなかったタグ 3 日)。2 回目以降は通信しません
4. Danbooru に接続できなかったタグだけ、「名前 (作品名)」形式の簡易判定にフォールバック(`(cosplay)` `(weapon)` などは除外)

**通信内容**: Danbooru に送るのはタグ名だけで、画像や画像のパスは送りません。リクエスト間隔は 250ms 以上空け、429/5xx は待って再試行します。

### 仕分け先の手動指定

解析のあと、実行の前に、一覧で選んだ画像の仕分け先を手で決められます。

- `SortPlan.AssignManually(items, folder)` が仕分け先をそのフォルダ1つにします。フォルダ名は `FolderNames.Sanitize` で直します。対象外だった画像も実行の対象になります
- `SortPlan.ResetToAutomatic(items)` で、解析で決まった仕分け先と対象外の状態に戻します。何回指定しても、戻る先は解析の結果です
- 実行済みのプランに対しては、どちらも `InvalidOperationException` を投げます
- 手で決めた内容はプランの中にだけあるので、設定を変えたり解析し直したりすると消えます
- 候補: 推定でしきい値に届かなかったキャラクター(確信度 0.1 以上、最大5人)を `SortItem.CandidateCharacters` に残し、上書きリストを反映したフォルダ名を `CandidateFolders` に入れます。右クリックメニューの「候補: …」と、ダイアログの選択肢に使います
- `IImageTagger.PredictCharacters` はしきい値で絞らず返し、しきい値による採用と候補の振り分けは `SortService` が行います

### 一覧の並べ替えと、画像を開く

- 見出しをクリックすると、その列で昇順/降順を切り替えます。比較は `NaturalComparer` で、数字は数の大きさで比べ、同じ値どうしはファイル名で並べます。見出しに ▲/▼ を付けます
- 解析中や実行中は並べ替えとグループ分けをせず、終わってからまとめて行います(`MainWindow.RebuildList`)。標準(どの列もクリックしていないとき)は解析した順で、ファイル名の昇順です
- 行のダブルクリック・`Enter` と右クリックの「ファイルを開く」で、関連付けられたアプリで開きます(Windows は `UseShellExecute`、Mac は `open`)。開くのは1枚だけです。移動した後は移動先を開きます

### サムネイル表示

結果の一覧に画像のサムネイルを表示します。メニュー「表示」で、オン/オフとサイズ(48 / 80 / 120px)を切り替えられます(`%LOCALAPPDATA%\CastSieve\settings.json` に保存。サムネイル自体は保存しません)。

- サムネイルはメモリ上だけで作り、ディスクには書き出しません(`ThumbnailMaker` が SkiaSharp で縮小し、BMP のバイト列として返します)
- **画面に見えている行だけ**を非同期で読み込みます(同時に2枚まで)。見えなくなった行の読み込みは取りやめます
- 作ったサムネイルは LRU キャッシュ(300枚)に置き、超えた分は破棄します
- オフのときは、サムネイル関連の処理は動きません

### 画像からの推定

オプション「メタデータなしの画像は画像から推定」をオンにすると、メタデータのない画像と、タグからキャラクターが見つからなかった画像を [WD Tagger](https://huggingface.co/SmilingWolf)(SmilingWolf)の ONNX モデルにかけ、キャラクタータグを推定します。

- 推論は ONNX Runtime で行います。Windows では GPU(DirectML)を選べます。GPU で失敗したら CPU に自動で切り替えます
- モデルは wd-swinv2(標準)/ vit / eva02-large から選べます
- 画像の読み込みと前処理は `SkiaSharp` で行います(EXIF の向きを反映 → 白で正方形に余白を足す → 448px に縮小 → BGR・0〜255 の float、NHWC)
- モデルは初回に Hugging Face から `%LOCALAPPDATA%\CastSieve\models\<モデル名>\` へダウンロードします(`model.onnx` と `selected_tags.csv`)。手動で置いても使えます
- メタデータのある画像は、Danbooru 照会の後で、タグからキャラクターが見つからなかったものだけ推定します(`SortOptions.InferUnknown`、画面では「タグでキャラクターが分からない画像も推定」、標準でオン)。タグで見つかった画像は推定しません
- 推定結果は確信度(しきい値 標準 0.85)以上のキャラクターだけ採用し、上書きリストを反映します
- 推定にかけた画像は、一覧とログの「メタデータ」列が `image-ai` になります。メタデータのある画像は `a1111 + image-ai` のように形式名を残します

### 画面とテーマ(ダークモード)

画面は `src/CastSieve.Desktop`(Avalonia 12)です。2.0.0 で WinForms 版(1.x。コードは `v1.9.0` のタグに残っています)から置き換えました。

- メニュー「表示」→「テーマ」で、システムに合わせる(既定)/ ライト / ダークを選びます(`settings.json` の `Theme`)。`RequestedThemeVariant` を切り替えるだけで、「システムに合わせる」のときは OS の切り替えに追従します
- 色は `App.axaml` の `ThemeDictionaries` にまとめています
- メニューは `NativeMenu` です。Mac では画面上端のメニューバーに、Windows では窓の中に出ます
- 一覧は、フォルダの見出し(`GroupRow`)と画像(`ImageRow`)を1つの `ListBox` に並べたものです。見えている行だけが作られます
- 使い方は、埋め込みの `manual.html` をデータフォルダに書き出して、ブラウザーで開きます

### 構成

```
src/CastSieve.Core   読み取り・タグ解析・Danbooru 連携・仕分け (net10.0)
src/CastSieve.Desktop Avalonia の画面 (net10.0)
tests/CastSieve.Tests xUnit (Danbooru は偽サーバーで検証)
```

設定 (`settings.json`)、Danbooru のキャッシュ、モデルは `%LOCALAPPDATA%\CastSieve\` に置きます(`AppPaths.DataRoot`)。1.6.0 で M Sorter から改名したため、起動時に `AppPaths.MigrateFromOldName()` が、旧フォルダ `%LOCALAPPDATA%\MSorter\` があって新フォルダがないときだけ、フォルダごと移します。
