# MeiSceneClipper（音声マーカー＆カットツール・仮）

長時間の音声を聞きながらマークを付け、必要な区間を無劣化で切り出して保存する、Windows用の無料ソフト。
**開発中（M1: 再生・移動・ジャンプ用マーク・作業の記録と再開）。** 機能は順次追加する。

## 使い方（利用者向け）

1. GitHub の Actions タブから最新の成果物（ZIP）をダウンロードして展開する。
2. `MeiSceneClipper.exe` を起動する。インストールは不要（ポータブル）。
3. 設定・記録・ログは、exeと同じ場所の `data` フォルダに集約される。

動作環境: Windows 10/11 64bit。

## ライセンス

商用利用禁止・再配布禁止。詳細は [LICENSE](LICENSE)。第三者の部品は各ライセンスに従う。

## 開発者向け

- 仕様と進捗: [PROJECT.md](PROJECT.md)
- 構成: `src/MeiSceneClipper.Core`（純粋ロジック）/ `src/MeiSceneClipper`（WPF）/ `tests/MeiSceneClipper.SelfTest`（Core自己テスト）
- ビルドはGitHub Actionsのみ。Core自己テスト: `dotnet run --project tests/MeiSceneClipper.SelfTest`
