# PX「インテグラルプローブ第一障害班」ステージデータ統合版

更新：2026-11-30
状態：**2026-12-01にUnityアセット登録・独立主戦闘のPlay Mode検証を実施。マップ追従・攻略保存は未接続。**

> 本書はPXの最終決定事項を実装向けにまとめた設計資料。既存の共通仕様（戦闘、艦体生成、ドロップ、操艦AI）を置き換えるものではない。内部識別子について、使用を提案したものと正式に採用が宣言されたものは区別する。

## 1. 概要

- 対象：**第X惑星（PX）**に配置された固定拠点「インテグラルプローブ第一障害班」。
- 恒星系マップ上の拠点位置は**第X惑星の現在の公転位置 `PX(t)` と一致**し、恒星系の絶対座標には固定しない。
- 主戦闘シーンには**惑星を登場させない**（`planets=[]`）。
- 敵編成は**高速砲艦1隻**で、その艦を**旗艦**とする。
- 勝利条件は**旗艦撃破**。敵撤退は**なし**。
- 第X惑星は添付の「定義：天体軌道データ(1).md」における暫定天体ID8、「第X惑星・彗星（仮称）」に対応する。天体の質量値は未確定。

## 2. 識別子とアセット案

| 用途 | 識別子 | 状態 |
|---|---|---|
| 天体・ステージ略符号 | `PX` | 第X惑星の識別子として確定 |
| `StageData.stageId` | `PX` | 実装向け提案。既存ステージとの識別規則を最終確認 |
| 拠点ID | `PX_Base` | 実装向け提案 |
| `EnemyFormationData.formationId` | `PX_Formation` | 実装向け提案 |
| 旗艦 `EnemyShipData.instanceId` | `PX_Ship_001` | 実装向け提案 |
| `ShipType` | `PXFastGunboat = 20` | **確定** |
| `ShipPresetData` アセット名 | `PXFastGunboat.asset` | 実装向け提案 |
| `EnemyFormationData` アセット名 | `PX_Formation.asset` | 実装向け提案 |
| `StageData` アセット名 | `PX.asset` | 実装向け提案 |

`ShipType` の永続IDは既存0～17を維持し、以下を追加する方針で確定。

```csharp
AsteroidProjectile = 18,
P7ControlCore = 19,
PXFastGunboat = 20
```

※現行リポジトリで追加済みであることを意味しない。数値の再利用や既存値の並べ替えは行わない。

## 3. 第X惑星の恒星系マップ軌道

「定義：天体軌道データ(1).md」記載値を使用。単位はAU・日・度。

| パラメータ | 値 |
|---|---:|
| 天体ID（暫定） | 8 |
| 軌道長半径 `semiMajorAxis` | 40 AU |
| 離心率 `eccentricity` | 0.95 |
| 近点方向 `periapsisDeg` | 20° |
| 周期 `periodDays` | 92403.37 日 |
| 初期平均近点角 `initialMeanAnomalyDeg` | 20° |
| 質量 | 未確定（資料中に複数候補あり） |

マップ拠点位置：

```
PX_Base.PositionAt(t) = PX.PositionAt(t)
```

拠点自身に別個の直線航行速度・円軌道パラメータを割り当てない。高離心率軌道のため、惑星位置の解法と更新間隔に注意する。

## 4. 主戦闘ステージデータ（StageData）

| フィールド・項目 | 値 | 状態 |
|---|---|---|
| ステージ表示名 | インテグラルプローブ第一障害班 | 確定 |
| `stageId` | `PX` | ID案 |
| `formation` | `PX_Formation` | ID案 |
| `playerPosition` | `(0,-25000)` U | 確定 |
| `playerHeading` | `90°` | 確定 |
| `halfExtent` | `30000` U（60,000 × 60,000 U） | 共通仕様 |
| `planets` | `[]` | **確定** |
| 惑星引力 | なし | 惑星配列が空のため |
| `retreatHpRatio` | `0` | 確定 |
| `retreatFlagshipCount` | `0` | 確定 |
| `retreatDirectionSpecified` | `false` | 確定 |
| `retreatDirection` | `(0,0)`（未使用値） | 実装表現 |
| `victoryTargetIds` | `["PX_Ship_001"]` | 勝利条件確定・個体IDは案 |
| `protectionTargetIds` | `[]` | 単艦撃破ステージの設定 |
| 難易度 `difficulty` | `6`（整数） | **確定**。StageData.difficultyと報酬接続は実装済み |
| `dropweight` | `[1,1,0,0,0,0,0]` | **確定** |

初期艦速は共通仕様に従い0 U/s、マップ上の接近方向によって主戦闘の初期配置を回転させない。

## 5. 敵編成（EnemyFormationData）

| 項目 | 値 |
|---|---|
| `formationId` | `PX_Formation`（案） |
| `origin` | `(0,0)` U |
| `shipTypes` | `[PXFastGunboat]` |
| `presets` | `[PXFastGunboat.asset]`（参照案） |
| `ships.Length` | 1 |
| `ships[0].instanceId` | `PX_Ship_001`（案） |
| `ships[0].position` | `(0,0)` U |
| `ships[0].rotationDeg` | `270` |
| `ships[0].isFlagship` | `true` |
| `ships[0].steeringSpecified` | `true` |
| `ships[0].major` | `AIType.TOr` |
| `ships[0].fallback` | `AIType.C1` |
| `ships[0].attackTargetId` | `player` |
| `ships[0].fallbackTargetId` | `player`（現行バリデータが要求） |
| `ships[0].orbitRadius` | `3000` U |

`TOr` は丁字砲撃軌道型。攻撃対象 `player` の**現在位置**を中心として3,000 Uの周回を目指し、前進全速で操艦する。距離帯は2,760 U未満／2,760～3,240 U／3,240 U超。代替AI `C1` は突撃軌道1型。主AIと代替AIの目標IDを混同しない。

## 6. 高速砲艦プリセット（ShipPresetData / ShipBuildData）

### コア・船体生成

| 項目 | 確定値 |
|---|---:|
| `ShipType` | `PXFastGunboat=20` |
| 生成シード `seed` | **233**（以前の1801を破棄） |
| `triangleStart` | `true` |
| コア形状 | 三角形 |
| コア形状回転 `startAngle` | **270°** |
| 艦全体の初期方向 `rotationDeg` | **270°**（上記とは別項目） |
| `coreHPSettingID` | 2 |
| コアHP | 2000 |
| 砲塔HP | 400（コアHPの20%） |
| `referenceSections` | **36**（コアを含まない） |

### 兵装

| 兵装 | 正式名称 | 系列 | 系列内カタログID | 建造用ローカルID | 基数 |
|---|---|---|---:|---:|---:|
| 大口径砲 | 57cm実体弾砲 | 実体弾砲 | 8 | 1 | 4 |
| 機関砲 | 7.7mm機関砲 | 機関砲 | 0 | 3 | 6 |
| 小口径砲・対艦ミサイル・その他の通常枠 | — | — | — | — | 0 |

現行の建造配列（ローカルID順）：

```csharp
weaponIDs = new[] { 0, 1, 2, 3, 4, 5, -1 };
weaponCounts = new[] { 0, 4, 0, 6, 0, 0, 0 };
```

正式カタログIDと建造用ローカルIDは同一ではない。砲方式の個別指定は行っておらず、既存のデフォルト `Powder` を使う場合はその実装既定値であることを区別する。

### 装甲

| 種別 | 区画数 | `hpSettingID` | `defenseThicknessSettingID` | 1区画HP | 迎撃力 | 厚さ |
|---|---:|---:|---:|---:|---:|---:|
| Basic | 16 | 2 | 2 | 100 | 0.15 | 100 |
| ERA | 5 | 2 | 2 | 100 | 0.15 | 100 |
| AEM | 5 | 2 | 2 | 100 | 0.15 | 100 |
| **合計** | **26** | | | | | |

兵装10＋装甲26＝**36区画**。砲塔HPは自動計算400と一致。

### 設備性能【確定】

| 設備・フィールド | 値 |
|---|---:|
| `baseSpeed`（スラスター） | 600 U/s |
| `baseTurnSpeed`（バウスラスター） | 50 deg/s |
| `generatorSpeed` | 1.0 |
| `generatorTurn` | 1.0 |
| `radarCorrection` | 1 |
| `spreadReduction`（発砲遅延） | 0 |
| `reloadReduction`（装填） | 0 |
| `heatGainReduction` | 0 |
| `emGainReduction` | 0 |
| `heatCapOffset` | 0 |
| `emCapOffset` | 0 |
| `aircraftCapacity` | 0 |
| `launchInterval` | 2秒 |
| `barrierRefraction` | 0.9 |
| `barrierReduction` | 0 |

設備は全種類を標準搭載し、プレイヤーの所持設備個体を参照しない。機動性能は建造計算の結果で決まり、`baseSpeed=600` が実戦最大速力600 U/sを直接意味するわけではない。

### 建造値のコード例

```csharp
var build = new ShipBuildData
{
    seed = 233,
    triangleStart = true,
    startAngle = 270,
    coreHPSettingID = 2,
    referenceSections = 36,
    weaponIDs = new[] { 0, 1, 2, 3, 4, 5, -1 },
    weaponCounts = new[] { 0, 4, 0, 6, 0, 0, 0 },
    armor = new[]
    {
        new ShipArmorSettings { count = 16, hpSettingID = 2, defenseThicknessSettingID = 2 },
        new ShipArmorSettings { count =  5, hpSettingID = 2, defenseThicknessSettingID = 2 },
        new ShipArmorSettings { count =  5, hpSettingID = 2, defenseThicknessSettingID = 2 }
    },
    baseSpeed = 600f,
    baseTurnSpeed = 50f,
    generatorSpeed = 1f,
    generatorTurn = 1f,
    radarCorrection = 1f,
    spreadReduction = 0f,
    reloadReduction = 0f,
    heatGainReduction = 0f,
    emGainReduction = 0f,
    heatCapOffset = 0f,
    emCapOffset = 0f,
    aircraftCapacity = 0,
    launchInterval = 2f,
    barrierRefraction = 0.9f,
    barrierReduction = 0f
};
```

例は決定値を対応付けたものであり、これ単独でUnityアセットが作成・検証済みになるわけではない。

## 7. 報酬【確定】

| 項目 | 値 |
|---|---|
| 難易度 | 6 |
| 敵撃破時ドロップ | 5% |
| 上記成立後の兵装／設備選択 | 各50% |
| ステージクリア時の戦術ドロップ | 1% |
| 戦術ドロップ重み `dropweight` | `[1,1,0,0,0,0,0]` |
| 戦術ID0「十字砲火」 | 戦術ドロップ成立後50% |
| 戦術ID1「座標攻撃指示」 | 戦術ドロップ成立後50% |

難易度による抽選偏差補正は共通式 `k=(1+0.00021*difficulty)^0.8` に従う。P7など他ステージの固有重みは流用しない。

## 8. PX攻略時の扱い

- 旗艦撃破で主戦闘勝利、PX拠点攻略済みを保存する共通戦役ルールへ接続する。
- PX旗艦は撤退しない（`retreatHpRatio=0`, `retreatFlagshipCount=0`, `retreatDirectionSpecified=false`）。
- マップ拠点の現在座標は常に `PX(t)` を基準に取得する。
- PX所属の追加防衛・攻撃部隊は今回定義されていない。存在しないと決めつけて将来の拡張を禁止するものではない。
- 拠点再戦、ソーティー終了時の一時状態リセットなどは共通仕様に従う。PX固有の例外は追加していない。

## 9. Unity実装の残作業・検証事項

1. `ShipPresetData.cs` の `ShipType` に `AsteroidProjectile=18`・`P7ControlCore=19`・`PXFastGunboat=20` を追加し、既存0～17はそのまま保持。
2. `PXFastGunboat.asset` を作り、上記の `ShipBuildData` を設定。`ShipPresetData.Resolve()` と `ShipBuildData.Validate()` を実行。
3. `seed=233`・三角コア270°で実際に艦体・兵装・装甲が生成されることを検証。`referenceSections=36` の一致を確認。
4. `PX_Formation.asset` を作成。`EnemyShipData` の主AI `TOr`、代替AI `C1`、双方の対象 `player`、半径3000 Uを設定。
5. `PX.asset` を作成。`planets=[]`、撤退なし、勝利対象ID、戦術重み、初期座標を設定して `StageData.Validate()` を確認。
6. `StageData.difficulty`の保存・範囲検査・報酬接続は実装済み。PXには6を登録。
7. 恒星系マップのPX拠点位置を第X惑星の `PositionAt(t)` へ接続。現行 `EnemyFleet.Stationary` の固定 `centerX/Y` のみでは天体追従を表せない。
8. PX拠点到着→主戦闘→勝利→攻略状態保存までの通し検証。

### 注意：実装状態

- 本文の決定値は**仕様確定**であり、すべてが実装済みという意味ではない。
- 現行 `ShipBuildData` に三角形コア指定 `triangleStart` と回転 `startAngle` は存在し、三角形270°はバリデータ上有効。
- 現行 `EnemyFormationData` と `StageData` に座標・AI・勝利対象・惑星配列・撤退条件の入力先が存在する。
- `ShipType` の18・19とPX追従拠点のマップ接続は別途実装。20はPXとして登録、21は長距離砲艇、22はミサイル駆逐艦。ステージ難易度は実装済み。

## 10. 参照資料

- 添付「定義：天体軌道データ(1).md」：PXの公転軌道。
- `定義：敵艦の兵装・装甲.md`：PX高速砲艦の基本兵装・装甲数。
- `定義：MVP兵装カタログ.md`：57cm実体弾砲と7.7mm機関砲の系列内・ローカルID。
- `仕様メモ：戦闘AI仕様メモ.txt`：TOr(3000)とC1の操艦規則。
- `仕様：ドロップ・報酬確定.md`：撃破時5%、戦術1%、難易度の補正規則。
- Unityコード：`ShipBuildData.cs`、`ShipPresetData.cs`、`EnemyFormationData.cs`、`StageData.cs`、`EnemyFleet.cs`。


## 11. 工程14b資産化（2026-12-01）

PX.asset、PX_Formation.asset、PXFastGunboat.assetを登録。候補のstageId=PX／formationId=PX_Formation／instanceId=PX_Ship_001を実装用に採用した。三角コア270°・seed233、兵装・装甲・設備・TOr/C1・難易度6を入力し、生成・低HP時撤退なし・撃破勝利をPlay Mode検証済み。砲方式は本書のとおり既存Powder既定値を使用。上記残作業一覧は資産化前の記録で、現在の残件はマップ追従・攻略保存・通し受入。詳細は[実装記録](../../../企画・開発/資料管理/実装記録：工程14b_PX.md)。
