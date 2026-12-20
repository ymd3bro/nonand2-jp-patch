# 『存在/しない逐夢者：銀葱の森』 非公式 日本語化パッチ

**[ダウンロード](../../releases/latest)** ｜ [使い方](#使い方) ｜ [対応バージョン](#対応バージョン) ｜ [ゲームの Steam ページ](https://store.steampowered.com/app/3942480/)

**English:** Unofficial Japanese translation patch for the Steam game *The NOexistenceN of Morphean Paradox : The Forest of Silver Shallots* (不/存在的逐梦者：银葱之森, app ID 3942480). It translates the dialogue, UI, item and skill descriptions and text images. The game itself is not included. Documentation is in Japanese.

Steam 版『存在/しない逐夢者：銀葱の森』（原題：不/存在的逐梦者：银葱之森 / The NOexistenceN of Morphean Paradox : The Forest of Silver Shallots）を日本語で遊べるようにする、非公式のパッチです。

会話、UI、アイテム・スキル・天賦の説明、メニューの文字画像を日本語にします。

> 非公式のファン作品です。ゲームの開発元・販売元とは関係ありません。ゲーム本体は含まれていないので、Steam でゲームを購入している必要があります。

## 使い方

**必要なもの**

| 必要なもの | ダウンロード |
| --- | --- |
| ゲーム本体（Steam 版） | [Steam ストアページ](https://store.steampowered.com/app/3942480/) |
| この日本語化パッチ | [Releases](https://github.com/ymd3bro/nonand2-jp-patch/releases/latest) の `nonand2-jp-patch-v*.zip` |

BepInEx は不要です。

**手順**

1. [Releases](../../releases/latest) から `nonand2-jp-patch-v*.zip` をダウンロードして展開します。
2. ゲームを終了した状態で `Nonand2JP.exe` を実行します。
3. ゲームのフォルダは自動で探します。見つからないときは、Steam のライブラリでゲームを右クリック →「管理」→「ローカルファイルを閲覧」で開いたフォルダを、ツールの画面にドラッグ＆ドロップして Enter を押してください。
4. `1`（日本語化する）を入力して Enter を押します。
5. ゲームを起動します。英語や繁體中文で表示される場合は、設定の表示言語で「日本語」を選んでください。

日本語は簡体字中国語の枠に入れてあります（言語の選択肢では「简体中文」の表示が「日本語」に変わります）。English と繁體中文はそのまま使えます。

### 元に戻す

`Nonand2JP.exe` をもう一度実行して `2`（元に戻す）を選びます。Steam の「インストール済みファイルの整合性を確認」でも元に戻ります。

### うまくいかないとき

| 表示 | 対処 |
|---|---|
| 「対応バージョンと違います」 | ゲームが更新されたか、別の MOD が入っています。別の MOD の場合は Steam の整合性確認で元に戻してから実行してください。ゲームが更新された場合は、新しいパッチが出るまで使えません。 |
| 「ファイルを読み書きできません」 | ゲームを終了してから実行してください。 |
| ツールの文字がすべて「?」になる | v1.0.1 までの不具合です。Windows の「システム ロケール」が日本語以外だと起きます。v1.0.2 以降のツールを使ってください。 |
| Windows の「PC が保護されました」 | 署名のない実行ファイルなので表示されます。「詳細情報」→「実行」で起動できます。気になる場合は、下の手順で自分でビルドできます。 |

## 対応バージョン

| パッチ | ゲーム（Steam ビルド ID） |
|---|---|
| v1.0.2 | 25821321 |
| v1.0.1 | 25821321 |
| v1.0.0 | 25821321 |

ビルド ID は、Steam のライブラリでゲームを右クリック →「プロパティ」→「アップデート」で確認できます。ツールはゲームのファイルを照合してから作業するので、バージョンが違う場合は何も変更せずに止まります。

## このパッチがすること

- `project_nonmp_Data` フォルダの `resources.assets` と `sharedassets0.assets` を、日本語版に作り直して置き換えます。
- 置き換える前に、元のファイルを `resources.assets.jp-backup` / `sharedassets0.assets.jp-backup` という名前で同じフォルダに保存します（合わせて約 250 MB）。
- 作り直したファイルは、置き換える前に正しくできたかを照合します。照合に失敗した場合はゲームのファイルを変更しません。

## 既知の制限

- 日本語は原文より長くなるため、吹き出しや選択肢から文字がはみ出す場所があるかもしれません。
- 一部の固定ラベルが中国語のまま残っている可能性があります。
- 人名の読みは中国語の表記からカタカナにしたもので、公式英語版の綴りとは違うものがあります（例：アイリーン / Elin、シャトールー / Sartre）。

見つけた誤訳や表示の崩れは [Issues](../../issues) に書いてもらえると助かります。

## 更新履歴

### v1.0.2

- 適用ツールの修正：Windows の「システム ロケール」が日本語以外の PC で、ツールの文字がすべて「?」になっていたのを直しました。
  日本語を表示できないコンソールでは、ツールが動いている間だけ文字コードを UTF-8 に切り替えます。
- ツールのメニューと状態表示に、短い英語を添えました（`1 : 日本語化する (install)` など）。
- ツールを `project_nonmp_Data` フォルダに置いて実行したとき、「ゲームのフォルダ」の表示が 1 つ下のフォルダになっていたのを直しました。

翻訳の内容（パッチデータ）は v1.0.1 と同じです。すでに v1.0.1 で日本語化してある場合、入れ直す必要はありません。

### v1.0.1

- 早期アクセス版のエンド画面（開発元からのメッセージの画像）を日本語化。

v1.0.0 を入れている場合は、新しい `Nonand2JP.exe` を実行して `1` を選び、「控えのファイルを元にして日本語化しますか？」と聞かれたら `y` を入力すると更新できます（保存してある元のファイルから作り直します）。

### v1.0.0

- 最初の公開版。
- 天賦・スキルの説明文に出てくるアイテム名と敵の名前を、本体の名前に統一（9 項目）。
  - 大瓶の活力ポーション → 大瓶の活力薬
  - 蒼い結晶 → 青い結晶
  - 超々高濃縮エスプレッソスープ → 超超超濃縮コーヒースープ
  - 魂の物質 → 霊魂物質
  - 星空を見上げて → 星を見上げるパイ
  - 陸海空のごった煮 → 陸海空シチュー
  - 生ける屍 → 通常の生ける屍（召喚スキルの説明）

## 仕組みと、自分でビルドする方法

パッチデータ（`patch/nonand2_jp.n2jp`）には、変更したオブジェクトごとの差分だけが入っています。元のオブジェクトと同じ部分は「元のファイルのここからコピー」という指示になっていて、新しく書き換えた部分（翻訳テキスト、文字画像、日本語にしたエンド画面の画像）だけがデータとして入っています。適用ツールは、手元のゲームのファイルを SHA-256 で照合し、差分を当てて asset ファイルを作り直します。

```
patcher/Nonand2JP.cs   適用ツール（C#、.NET Framework 4.x）
patcher/build.ps1      ビルド用スクリプト
patch/nonand2_jp.n2jp  パッチデータ
tools/mkpatch.py       パッチデータを作るスクリプト（Python 3、追加ライブラリ不要）
tools/uassets.py       Unity の asset ファイルを読む小さなライブラリ
tools/fixes.json       翻訳済みファイルに追加で当てる用語の修正
```

適用ツールのビルド（Windows に最初から入っている C# コンパイラを使います）:

```powershell
powershell -ExecutionPolicy Bypass -File patcher\build.ps1
```

パッチデータの作り直し（[Python 3](https://www.python.org/downloads/windows/) と、元のゲームのファイル、翻訳済みの asset ファイルが必要です）:

```powershell
python -I tools\mkpatch.py <元の project_nonmp_Data> <翻訳済みファイルのフォルダ> patch\nonand2_jp.n2jp --fix tools\fixes.json --version 1.0.1 --build-id 25821321
```

## 関連

同じゲーム用の MOD です。この日本語化パッチとは独立していて、入れなくても日本語化はできます。

- [nonand2-dialog-keys](https://github.com/ymd3bro/nonand2-dialog-keys) … 会話の選択肢を数字キーで選ぶ、キー設定、敵レベルや依頼の推奨Lv の表示などのプラグイン
- [nonand2-trainer](https://github.com/ymd3bro/nonand2-trainer) … シングルプレイ用のトレーナー
- [nonand2-inflation](https://github.com/ymd3bro/nonand2-inflation) … HP やダメージをレベルに応じてインフレさせる MOD（試作版）
- [nonand2-portraits](https://github.com/ymd3bro/nonand2-portraits) … 会話の立ち絵を自分で用意した画像に差し替える MOD（試作版）

## ライセンスと権利

- このリポジトリのソースコード（`patcher/`、`tools/`）は [MIT ライセンス](LICENSE) です。
- ゲーム『存在/しない逐夢者：銀葱の森』と、その文章・画像などの権利は開発元・販売元にあります。翻訳テキストと画像（`patch/`。エンド画面の画像は元の画面を日本語に描き直したものです）はファンによる非公式の翻訳で、MIT ライセンスの対象ではありません。権利者から要請があった場合は公開を取りやめます。
