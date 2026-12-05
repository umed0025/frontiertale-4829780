# MOD のビルドと公開

ここには、MOD をビルドする人と、Steam ワークショップに公開する人向けの手順を書きます。使い方は [リポジトリの README](../README.md) にあります。

MOD の形式（`manifest.json` の項目、同梱できるファイル、公開の流れ）は、開発元が公開している [FrontierTale-Modding](https://github.com/aholic11122/FrontierTale-Modding) に従っています。項目の意味や制限は、そちらの README と `Reference/代码模组与SDK.md` を参照してください。

## 構成

| 場所 | 内容 |
| --- | --- |
| `manifest.json` | MOD の情報。`files` に、DLL と一緒に配るファイルを書く |
| `preview.png` | Workshop とゲームの MOD 画面に出す表紙 |
| `Fonts/` | Noto Sans JP（`NotoSansJP-Regular.otf`）とライセンス文（`OFL.txt`） |
| `Source/JapaneseMod.cs` | 入口。言語が日本語の時だけ、訳文とフォントを差し替える |
| `Source/TextOverrides.cs` | ゲームが読み込んだ日本語の辞書のうち、改訳したキーの値を書き換える |
| `Source/HardcodedTexts.cs` | 言語ファイルにキーが無く、画面に簡体字中国語のまま出る文字を、表示中に日本語へ書き換える |
| `Source/FontReplacer.cs` | Microsoft YaHei のフォント資産から日本語の文字を外し、Noto Sans JP で表示させる |
| `Source/FontCoverage.cs` | フォントに入っている文字の一覧を読む |
| `Release/`（生成物） | ビルドで作る、Workshop に上げる形のフォルダ。Git では管理しない |

訳文の元は `translation/` にあり、ビルドの時に次の名前で `Release` にコピーします。

- `ja-JP.overrides.json` → `ja_JP.overrides.json`: 言語ファイルのキーごとの訳文。
- `ja-JP.hardcoded.json` → `ja_JP.hardcoded.json`: 言語ファイルにキーが無い文字の、原文（簡体字中国語）と訳文の組。

ゲームの MOD に同梱できるのは、DLL と、拡張子が `cfg`・`json`・`bundle`・`png`・`atlas` のファイルだけです（ゲームの `ModLoader` の検査による）。そのため、次のようにしています。

- **フォント:** DLL に埋め込み、起動時に `%USERPROFILE%\AppData\LocalLow\APOPHIS\FrontierTale\ModData\umed0025.frontiertale-japanese` へ書き出す。書き出したフォントの隣には、ライセンス文の `OFL.txt` も書き出す。
- **フォントのライセンス文:** `OFL-NotoSansJP.cfg` という名前で同梱する。中身は `Fonts/OFL.txt` と同じテキスト。

## ビルド

.NET SDK と、ゲームがインストールされた環境が要ります。ゲームの DLL を参照するため、`GameDir` に `FrontierTale.exe` のあるフォルダを指定します。

```powershell
dotnet build mod/Source/FrontierTaleJapanese.csproj -c Release "-p:GameDir=D:/SteamLibrary/steamapps/common/FrontierTale"
```

`mod/Release/frontiertale-japanese` に、DLL、`manifest.json`、`preview.png`、`ja_JP.overrides.json`、`ja_JP.hardcoded.json`、`OFL-NotoSansJP.cfg` ができます。

訳文を変えた時は、ビルドの前に `translation/Build-JapanesePatch.ps1` で用語の統一を検査してください（[translation/README.md](../translation/README.md)）。

## ゲームで確かめる

1. ゲームのタイトル画面で「MOD」→「ローカルMOD」→「パスをコピー」を選び、表示されたフォルダを開く（通常は `FrontierTale_Data\Mods`）。
2. `mod/Release/frontiertale-japanese` をフォルダごとコピーする。`Mods\frontiertale-japanese\manifest.json` の位置になればよい。
3. 「ローカルMOD」で MOD にチェックを入れ、ゲームを完全に終了してから起動し直す。Workshop からサブスクライブした同じ ID の MOD がある場合は、そちらのチェックを外す。
4. `%USERPROFILE%\AppData\LocalLow\APOPHIS\FrontierTale\Player.log` で、`[FrontierTaleJapanese]` で始まる行を確かめる。
   - `訳文を差し替えました（N キー、ゲームに無いキー M）`: 訳文が当たった。N は `ja-JP.overrides.json` の件数と同じになり、M は 0 になる。M が 0 でない時は、ゲームの更新で無くなったキーがある。
   - `… 文字を日本語フォントに回しました`: フォントが当たった。
   - `画面の文字を置き換えました: 原文 → 訳文`: キーの無い文字を置き換えた。その画面を開いた時に出る。
   - エラーの時は `… できませんでした` の行が出る。

## Workshop に公開する

公開の操作はゲームの中で行います。公開した Steam アカウントと PC が、その後の更新にも必要です（ゲームは、投稿の関連付けを PC ごと・アカウントごとに保存するため）。

1. 「ゲームで確かめる」の手順で、`Release` の中身を `Mods\frontiertale-japanese` に置き、動きを確かめる。
2. タイトル画面の「MOD」→「ローカルMOD」で MOD を選び、「ワークショップに公開」を押す。
3. タイトル、説明、タグ、公開範囲、表紙を確かめる。
   - 説明には、非公式であること、開発元・販売元と関係がないこと、改訳に生成 AI（Claude Code）を使ったこと、フォントのライセンス、このリポジトリへのリンクを書く。
   - 初めて公開する時は、公開範囲を「非公開」にして自分で確かめてから公開に切り替えると安全。
   - Workshop のページに出る言語は、公開した時のゲームの言語になる。日本語で公開する。
4. 「アップロード確認」を押す。初めての時は、作品ページで Steam ワークショップの規約に同意する。
5. 作品ページで作者と作品の番号を確かめる。リポジトリの README の「導入方法」に、作品ページへのリンクを足す。

### 更新する

1. `manifest.json` と `Source/FrontierTaleJapanese.csproj` の `version` を上げる（`id` は変えない）。
2. ビルドし、`Mods\frontiertale-japanese` を新しい `Release` の中身で置き換え、動きを確かめる。
3. 最初に公開したアカウントと PC で、「ワークショップに公開」をもう一度押す。同じ作品が更新される。
