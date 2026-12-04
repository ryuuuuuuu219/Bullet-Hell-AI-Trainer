# 工程17d：デブリーフィング正式UI

2026-12-04。仕様根拠：[[定義：デブリーフィングシーン.md]]、[[設計：デブリーフィングデータ受渡し.md]]。

## 実装

- DebriefScene.cs：結果確定後のスナップショット取得。表示再試行では成功済み確定処理を繰り返さない。反映失敗時は戻るを無効化し明示再試行。
- MainBattleTransition.cs：非アクティブ化された呼出元のCampaignFleetRegistry.LastDebriefから同じbattleIdの累積データを受け取る。単体戦闘・検証用にレジストリがない場合は当該戦闘の台帳を表示し、出撃先は未設定と明示する。
- DebriefScene.UI.cs：Canvas、TMP、ScrollRect、入力モジュールを結果シーン内に生成。正式な結果文言と4識別項目、航行距離2桁、累積撃破・撤退・無力化数を表示。
- ドロップは既存DisplayDropsを使用。保存性能が完全一致する重複のみ除外し、兵装→設備→戦術、種類内は入手順。数量集約表示なし。0件でも見出し・スクロール領域を維持。
- 名称・説明・性能を分離。性能専用TMPは1項目1行。設備の説明は[[定義：施設一覧.md]]の役割、戦術は既存の正式説明、兵装の説明は[[WeaponCatalog.csv]]の既存LocalId対応行から転記。兵装性能は現行MvpWeaponCatalogの値を表示し、CSV数値の移行はしていない。
- Unity同梱TMP Essential Resourcesを追加。日本語フォントはOSのYu Gothic、Meiryo、Noto Sans CJK JPの順で検索して動的生成。日本語フォントを同梱した他環境向けビルド検証は未実施。

## 検証

隔離QAプロジェクトのUnity Play Modeで実施。

- DebriefUITransitionRetry.log：DEBRIEF_TRANSITION_PLAYMODE_PASS。報酬保存失敗、確定コールバック失敗、明示再試行、戻るロック、二重反映防止、同じ呼出元への復帰、マップ時間77固定を確認。
- DebriefUIFinal.log：DEBRIEF_UI_PLAYMODE_PASS。累積値と2桁丸め、表示用スナップショット保持、重複除外と性能違いの別表示、カテゴリ順、性能1項目1行、日本語グリフ、スクロール領域超過、0件時の表示、表示再試行で確定処理を再実行しないことを確認。
- ValidationWorkのDebriefUI-top.png／DebriefUI-bottom.png／DebriefUI-empty.pngを生成。1280×900と960×720で確認。
- 両ログには従来からのUnityEditor.Search.SearchDatabase起動時例外が残る。機能検証PASSとEditor全体の無例外は区別する。

## 残件

- 実際のマウス・キーボード操作による受入、各種アスペクト比の網羅。
- 中断保存・再開を含めた最終通しプレイ。
- 日本語フォントを持たないOSを含む配布ビルドのフォント方針。
