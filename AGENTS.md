# AGENTS.md

- 変更管理は Jujutsu（jj）を使用。Git は状態確認と互換性対応に使用。
- jj は mise.toml のバージョンを使い、操作は mise exec -- jj --no-pager 経由で実行。操作前に対象の作業フォルダと change を確認。日常操作は jujutsu-skill を参照。
- .codex-local/ は Git の info/exclude で除外。既存 TODO を参照するときは作業内容、change、bookmark を照合する。
- ゲーム本体のインストール先は .codex-local/game-source.json の sourcePath を参照。
