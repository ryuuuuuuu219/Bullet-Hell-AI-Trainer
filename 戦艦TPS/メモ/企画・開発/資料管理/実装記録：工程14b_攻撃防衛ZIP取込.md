# 工程14b：攻撃・防衛41部隊のZIP生データ取込

2026-12-01。攻撃21部隊・防衛20部隊、計572隻の固定編成を既存ZIPから取り込み。工程14b全体／工程15の道中戦闘起動／工程17のマップ接続の完了ではない。

## 原本と移行規則

原本：メモ/システム仕様/データ定義/データ本体/B24_%E6%94%BB%E6%92%83%E9%98%B2%E8%A1%9B%E9%83%A8%E9%9A%8A_%E7%94%9F%E6%88%90%E7%B5%90%E6%9E%9C.zip。

先の資料確認では生成済みZIPを見落とし、乱数生成が残っていると扱っていた。ユーザー指摘後に確認し、生成済みのJSON/CSVを優先するよう訂正した。ZIP内のgenerate.pyおよび旧インポーターは実行せず、現行形式用のインポーターを実装した。

- fleet_definitions.json：41部隊の位置・初期向き・撤退方向・艦種・IDを採用。all_ships.csvの全572行と照合し一致。
- 原本JSONのSHA-256：`84f455378f4a59603d2a1bbcae41fa2d50441260c815f0369645574568025588`。
- 座標は縮小前のため、2026-11-30の指示に従い各成分を一度だけ12で除算。P7の固定配置も同じ規則。元データをdoubleで読み、除算後にUnityのfloatへ変換し、余分な桁丸めは加えない。
- 向き・撤退方向・艦種・隻数・個体IDはそのまま。乱数再抽選なし。再実行も生データから比較し、既存アセットと不一致なら拒否する。縮小済みアセットを再度縮小しない。
- 全572コアは±2500 U内、最大半径2497.64993633 U。部隊内のコア同一座標0件、原点のプレイヤーと同一座標0件。船体・区画外形の干渉は許容。
- 所属拠点・fleetId・編成参照・保存済み撤退値をカタログに保持。ZIP内のstageIdはproposedStageIdとして保持し、未確定の惑星・報酬・勝利対象や提案中のマップ軌道を確定しない。

## 追加・変更したファイル

- `Assets/Data/B24/fleet_definitions.json`と`engagement_stage_links.json`：ZIPからバイト列を保持して配置。後者には旧半領域30000やnullがあるが、未加工の参照案であり実行用StageDataではない。
- `Assets/Data/B24/Formations/*_Formation.asset`：EnemyFormationDataを41件追加。原点(0,0)、C1/C1、両操艦対象player、全艦旗艦。
- `Assets/Data/B24/EncounterFleets.asset`：B24EncounterFleetCatalog。41部隊の所属・ID・編成・撤退HP0.75・残存数floor(2N/3)・固定撤退方向と原本ハッシュを保存。
- `Assets/Script/module/B24EncounterFleetCatalog.cs`：編成／撤退レコードの検査。StageDataやEnemyFleetの代替ではない。
- `Assets/Editor/B24FormationImporter.cs`：全データ・プリセットを事前検査し、不足・曖昧参照・不正値・既存編成との差異を拒否。不足アセットだけ作成。生データの再生成は行わない。
- `Assets/Editor/B24FormationChecks.cs`：分離QAでの全572隻生成、生データ一致、再取込、コア座標判定を検証。
- `StageData.cs`／`MainBattle.cs`：惑星内部の初期座標検査をStageData.Validateへ集約し、主戦闘／編成生成の両方でコア座標だけを検査。船体・コア区画の面積・描画中心・区画重心を使わない。
- `P7StageChecks.cs`：船体頂点の惑星内外は参考ログに限定し、合否の条件から除外。P7の座標・半径・引力は変更なし。

## 検証

Unity6000.4.6f1、製品名AYBSPhase16Validationの隔離QA。`B24FormationChecks.RunInPlayMode`、ログ`ValidationWork/Phase14bB24Import.log`。

- `B24_IMPORT_PASS`：初回41件作成。2回目は0件作成で全41件一致し、二重縮小なし。
- `B24_41_FLEETS_572_SHIPS_PASS`：全41部隊572隻を既存プリセットから生成。コアTransform座標・向き・ID・艦種・旗艦数・C1/C1の生きたplayer参照が一致。保存された撤退方向・閾値も一致。
- `CORE_ONLY_PLACEMENT_PASS`：コア座標が1 U離れた重なる船体を生成できる。敵同士・プレイヤーとのコア座標完全一致は拒否。非ゼロ編成原点込みで惑星内部を拒否、惑星表面・戦闘領域境界は許可、領域外は拒否。P7は確定座標のまま検査通過。
- `B24_FORMATIONS_PLAYMODE_PASS`。42アセット（41編成＋カタログ）のGUID参照を全件検査。コンパイルエラーなし。
- UnityEditor.Search.SearchDatabase由来の既存ArgumentOutOfRangeExceptionは引き続き別件として記録。

生成検証では一時StageDataにテスト専用の惑星なし・報酬・全敵勝利対象を設定した。これらはアセット化せず、道中戦闘の正式仕様として採用していない。41編成の自然戦闘／撤退境界到達／報酬・マップ状態の連携は未実施。

## 解消した残件と次工程

固定位置・初期向き・撤退方向の生成待ちは解消。最低艦間距離・船体外形干渉の解消も今回のコア座標限定指定により不要。道中プレイヤー原点・右向きは共通仕様に既存の確定値がある。

次は未確定の道中StageData項目（惑星配列・難易度・戦術重み・勝利対象）の整理と工程15/17の起動・状態接続。マップパラメータの提案を自動採用しない。IP174部隊の生データZIPも同じフォルダーに存在することを確認したが、今回は未取込。

追補：続けてIP174部隊も取り込み・Play Mode検証済み。[[実装記録：工程14b_IP遊弋ZIP取込.md|IP実装記録]]参照。
