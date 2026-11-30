# 工程14b：IP遊弋174部隊のZIP取込

更新：2026-12-01。編成・軌道カタログの取り込みと生成検証を実施。正式な道中ステージとマップへの登録完了とは区別する。

## 原本と確定事項

- データ本体フォルダーの既存IP艦隊ZIP内 `IP_全艦隊.json` をそのまま `Assets/Data/B24/ip_fleet_definitions.json` に保存。SHA256 `49bf0c51fae395336f41b19efc314ae761a9ef4250688776c34f36e06bbc363a`。
- 174部隊、1,766隻。ZIP内の全艦配置CSVと全艦のID・プリセット・座標・向きを照合。軌道CSVも174部隊全項目をJSONと照合し一致。
- 座標は最初から半径2,500 U以内。1/12縮小なし。座標・向き・軌道・周期を再抽選せず維持。
- ユーザー承認により全艦C1/C1、対象player、全艦旗艦。撤退HP75%以下かつ残存旗艦数floor(2N/3)以下。原本の部隊別撤退方向候補を正式採用。
- コアオブジェクト座標の完全一致だけを重複として拒否。艦体・区画・Colliderの重なりを許容し、最小離隔距離を追加しない。

## 追加したファイル

以下は `新しいフォルダー/sennkannTPS/Assets` 基準。

- `Data/B24/ip_fleet_definitions.json`：ZIP原本。原本の未指定・候補の記載は来歴として保持。
- `Data/B24/IPFormations/IP000_Formation.asset` ～ `IP173_Formation.asset`：174編成とmeta。原本の艦種名で既存15種プリセットへ接続。
- `Data/B24/IPFleets.asset`：編成参照、原本ハッシュ、軌道、承認済み撤退閾値・方向のカタログ。
- `Script/module/IPFleetCatalog.cs`：件数・ID・数値・周期式・撤退条件の検査と、既存EnemyFleetへ軌道を設定するアダプター。
- `Editor/IPFormationImporter.cs`：原本を検査して不足アセットを作成する取り込み処理。既存編成が相違する場合は上書きせず拒否。
- `Editor/IPFormationChecks.cs`：隔離QA用のPlay Mode検証。

仕様メモ、メモ一覧、ロードマップ、工程14b-a確認記録も更新した。

## 検証結果

Unity 6000.4.6f1、隔離プロジェクト `ValidationWork/PenetrationV2QA`。
実行 `IPFormationChecks.RunInPlayMode`、ログ `ValidationWork/Phase14bIPImport.log`。

- 初回 `IP_IMPORT_PASS: 174 created`、再取込 `0 created`。再取込で配置値は変化しない。
- `IP_174_FLEETS_1766_SHIPS_PASS`：全艦生成、コアTransform座標・向き・ID・艦種・旗艦数・生存、C1/C1のplayer実体参照、承認済み撤退パラメータが一致。
- 174軌道を既存EnemyFleetへ設定し、負時刻・複数周期を含む8時点で有限座標、楕円上の位置、1周期後の一致、有限の速度上限を確認。
- 既存StageDataのValidateも通過。`IP_FORMATIONS_PLAYMODE_PASS`、コンパイルエラーなし。
- 本体へコピーした175アセット（174編成＋カタログ）のGUID参照を全件確認。
- UnityEditor.Search.SearchDatabaseの既存ArgumentOutOfRangeExceptionは別件として残る。

生成テスト用StageDataの勝利対象・報酬・惑星なし設定は一時オブジェクトに限定し、正式アセットには保存していない。全艦を生成直後に検査したもので、自然戦闘や撤退条件成立・境界到達の統合検証ではない。

## 残件

正式道中StageDataの勝利対象・報酬／難易度・惑星設定・接敵対応、恒星系マップへの174部隊登録、結果保存との接続は工程15/17で扱う。今回の承認済み設定は再確認不要。恒星・他天体への接近安全性や実戦バランスは未検証。工程14b全体は完了にしない。
