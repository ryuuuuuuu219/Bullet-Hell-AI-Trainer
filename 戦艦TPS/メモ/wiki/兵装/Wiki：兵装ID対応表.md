# Wiki：兵装ID対応表

Project AYBS / 2026-12-01

## 目的

ロードマップの「wiki構築（仕様メモ単位）」の先行作業。工程19c・19dの前提として、現行実装の兵装識別体系を整理する。現行IDを維持し、将来候補と説明文を追記する。未確定のIDは採番しない。

## MVP兵装一覧

| LocalId | 正式名称（コード） | Family | Family ID | CatalogId |
|---:|---|---|---:|---:|
| 0 | 10.3cm実体弾砲 | ProjectileCannon | 0 | 0 |
| 1 | 57cm実体弾砲 | ProjectileCannon | 0 | 8 |
| 2 | ASM-Block1 | AntiShipMissile | 2 | 0 |
| 3 | 7.7mm機関砲 | Autocannon | 1 | 0 |
| 4 | 1.5GWビーム砲 | Beam | 3 | 0 |
| 5 | 1.5GWビーム砲(パルス) | PulseBeam | 4 | 0 |
| 6 | B24恒星系小惑星弾構成ハル | CollisionBody | 5 | 0 |

`-1` は艦設計データの未指定値。カタログIDではなく、対応する搭載数は0とする。

## 系列ID

0	ProjectileCannon	実体弾砲	実体砲弾種選択
1	Autocannon	機関砲・CIWS	実体砲弾種選択
2	AntiShipMissile	対艦ミサイル	ミサイル弾種選択・AI照準対象
3	Beam	ビーム砲・パルスビーム砲	ビーム弾種選択
4	CollisionBody	衝突体	着弾効果変更不可
5	Aircraft	艦載機	着弾効果変更不可・AI照準対象
6	TrajectoryLink	補助装備（弾道干渉）	紐づけ兵装スロット指定
7	TrajectoryInterference	補助装備（ビーム干渉）	対Family 3・無効化・コピー・再発射
8	SpecialProjectile	特殊飛翔体	着弾効果変更不可

public enum WeaponCatalogFamily
{
    ProjectileCannon       = 0,
    Autocannon             = 1,
    AntiMissile        = 2,
    Beam                   = 3,
    CollisionBody          = 4,
    Aircraft               = 5,
    TrajectoryLink         = 6,
    TrajectoryInterference = 7,
    SpecialProjectile      = 8
}

## IDの用途と対応

- LocalId：現行艦設計・生成の識別子。MvpWeaponCatalog.Get(localId) で定義を取得する。コードコメント上は旧建造保存との互換キーであり、最終的な報酬カタログIDではない。
- Family / CatalogId：所持・報酬で使用する複合識別子。CatalogId単独では兵装を特定できない。
- OwnedItem.kind：Weapon=0、Equipment=1、Tactics=2。兵装の所持品では kind=Weapon と family、catalogId を使用し、quantity で数量を管理する。
- ShipBuildData.weaponIDs[i]：配列のi番目に指定したLocalId。weaponCounts[i]：対応する搭載数。配列添字そのものは兵装IDではない。
- cannonModes：現行の砲方式配列はLocalIdに対応し、0・1・3で装薬砲/レールガンを選ぶ現行建造UI。2はPowder固定。CannonModeはPowder=0、Railgun=1。4以降はGetCannonModeでPowderを返す。兵装IDや弾種IDとは別。
- スロットID：工程19cで実装した操作単位（0〜4、表示1〜5）。各スロットは兵装1種類と数量を持つ。兵装カタログのIDとは別。`ShipWeaponSlot.weaponId`は今回、既存LocalIdで接続し、複合IDへの移行は別工程。

## 具体例

57cm実体弾砲を艦設計のある配列位置に2基指定する場合、weaponIDs[i]=1、weaponCounts[i]=2。所持品では kind=Weapon、family=0、catalogId=8 として識別する。

```csharp
var definition = MvpWeaponCatalog.Get(1);
// definition.LocalId == 1
// (int)definition.Family == 0
// definition.CatalogId == 8
```

工程19bの所持数参照はFamilyとCatalogIdの組み合わせを使う。工程19cでは同じ兵装を複数スロットに選択可能。所持数制限は全スロット合計へ適用する（2026-12-04実装）。

## 根拠・更新方法

対象リポジトリ：ryuuuuuuu219/Bullet-Hell-AI-Trainer / main（2026-12-01取得）。

- `戦艦TPS/新しいフォルダー/sennkannTPS/Assets/Script/module/MvpWeaponCatalog.cs`：兵装定義、系列enum、LocalId。
- 同ディレクトリ `RewardCatalog.cs`：OwnedItem、兵装の所持品への変換。
- 同ディレクトリ `ShipBuildData.cs`：艦設計配列、未指定値、砲方式。
- 同ディレクトリ `TilingTestScene.Construction.cs`：砲方式の建造UI（直前の取得結果）。
- `戦艦TPS/メモ/企画・開発/ロードマップ：1113.txt`：wiki構築（仕様メモ単位）、工程19系列。

現行コードと添付メモの索引。未登録兵装や欠番の意味を推測して確定しない。ソース変更・Unity実行検証は未実施。メモのリポジトリ内配置先は未指定。


## 説明文フィールド（追加設計）

兵装定義に `string Description` を追加する。名称・ID・性能とは独立したゲーム内表示用の説明文とし、建造UI・結果画面・将来のWikiで共有する。所持品には複製せずカタログから取得する。以下の説明文は添付メモに基づく草案で、設定上の製造元や性能を新規確定しない。

| LocalId | 説明文案 |
|---:|---|
| 0 | 10.3cm口径の実体弾砲。装薬砲とレールガンの方式を選択できる。 |
| 1 | 57cm口径の実体弾砲。装薬砲とレールガンの方式を選択できる。 |
| 2 | 対艦ミサイル系列のBlock1。 |
| 3 | 7.7mm口径の機関砲。 |
| 4 | 1.5GW級のビーム砲。 |
| 5 | 1.5GW級のパルスビーム砲。 |
| 6 | B24恒星系の小惑星弾を構成する衝突体。 |

## 将来の兵装系列・候補

兵装カタログ全体表
Family ID	系列・区分	名称・展開候補	CatalogId	説明文案
0	実体弾砲	10.3cm実体弾砲	0	初期兵装。
0	実体弾砲	15.4cm実体弾砲	1	未定
0	実体弾砲	21.3cm実体弾砲	2	未定
0	実体弾砲	25.6cm実体弾砲	3	未定
0	実体弾砲	30.6cm実体弾砲	4	未定
0	実体弾砲	37cm実体弾砲	5	未定
0	実体弾砲	40.6cm実体弾砲	6	未定
0	実体弾砲	47cm実体弾砲	7	未定
0	実体弾砲	57cm実体弾砲	8	初期兵装。
0	実体弾砲	66cm実体弾砲	9	未定
0	実体弾砲	80cm実体弾砲	10	未定
0	実体弾砲	88cm実体弾砲	11	未定
0	実体弾砲	106cm実体弾砲	12	未定
0	実体弾砲	120cm実体弾砲	13	未定
1	機関砲	7.7mm機関砲	0	初期兵装。
1	機関砲	12.7mm機関砲	1	未定
1	機関砲	20mm機関砲	2	未定
1	機関砲	23mm機関砲	3	未定
1	機関砲	25mm機関砲	4	未定
1	機関砲	30mm機関砲	5	未定
1	機関砲	37mm機関砲	6	未定
1	機関砲	40mm機関砲	7	未定
1	CIWS	CIWS-Block1	8	固定式迎撃用砲塔。
1	CIWS	CIWS-Block10	9	固定式迎撃用砲塔。
1	CIWS	CIWS-Block15	10	固定式迎撃用砲塔。
1	CIWS	CIWS-Block20	11	固定式迎撃用砲塔。
1	CIWS	CIWS-Block23	12	固定式迎撃用砲塔。
2	対艦ミサイル	ASM-Block1	0	初期兵装。
2	対艦ミサイル	ASM-Block2	1	Block別の対艦ミサイル。
2	対艦ミサイル	ASM-Block3	2	Block別の対艦ミサイル。
2	対艦ミサイル	QASM-Block1	10	高機動型。
2	対艦ミサイル	VASM-Block1	20	高初速型。
2	対艦ミサイル	PASM-Block1	30	高威力型。
2	対艦ミサイル	SP-SM-Block1	40	拡散型。
2	対艦ミサイル	ASMTB-Block1	50	3点バースト型。
2	対空ミサイル	AIM-Block1	100	初期兵装。
2	対空ミサイル	AIM-Block2	101	対空ミサイル。
2	対空ミサイル	AIM-Block3	102	対空ミサイル。
3	ビーム砲	1.5GWビーム砲	0	初期兵装。
3	ビーム砲	5GWビーム砲	1	出力別のビーム砲。
3	ビーム砲	10GWビーム砲	2	出力別のビーム砲。
3	ビーム砲	50GWビーム砲	3	出力別のビーム砲。
3	ビーム砲	100GWビーム砲	4	出力別のビーム砲。
3	ビーム砲	1TWビーム砲	5	出力別のビーム砲。
3	ビーム砲	10TWビーム砲	6	出力別のビーム砲。
3	ビーム砲	100TWビーム砲	7	出力別のビーム砲。
3	ビーム砲	200TWビーム砲	8	出力別のビーム砲。
3	ビーム砲	へにょへにょレーザー	9	曲線状のレーザー。
3	ビーム砲	へにょりレーザー	10	曲線状のレーザー。
3	ビーム砲	へにょーんレーザー	11	曲線状のレーザー。
3	ビーム砲	うにょうにょレーザー	12	曲線状のレーザー。
3	ビーム砲	うにょりレーザー	13	曲線状のレーザー。
3	ビーム砲	うにょーんレーザー	14	曲線状のレーザー。
3	パルスビーム砲	1.5GWビーム砲(パルス)	15	初期兵装。
3	パルスビーム砲	5GWビーム砲(パルス)	16	出力別のパルスビーム砲。
3	パルスビーム砲	10GWビーム砲(パルス)	17	出力別のパルスビーム砲。
3	パルスビーム砲	50GWビーム砲(パルス)	18	出力別のパルスビーム砲。
3	パルスビーム砲	100GWビーム砲(パルス)	19	出力別のパルスビーム砲。
3	パルスビーム砲	1TWビーム砲(パルス)	20	出力別のパルスビーム砲。
3	パルスビーム砲	10TWビーム砲(パルス)	21	出力別のパルスビーム砲。
3	パルスビーム砲	100TWビーム砲(パルス)	22	出力別のパルスビーム砲。
3	パルスビーム砲	200TWビーム砲(パルス)	23	出力別のパルスビーム砲。
4	衝突体	B24恒星系小惑星弾構成ハル	0	衝突体を構成するハル。
5	艦載機	阻塞フィールド	0	固定座標に展開する狭範囲の迎撃フィールド。
5	防空プラットフォーム	CCQ-3	1	CIWS搭載型。
5	防空プラットフォーム	CCQ-Xa	2	光子ビーム搭載型。
5	スウォームドローン	SDCS-12a/Type Array	5	縦列編隊形成タイプ。
5	スウォームドローン	SDCS-15/Type System	6	群集形成タイプ。
5	スウォームドローン	SDCS-15b/Type ChaosSystem	7	呼び戻しの改善を想定した群集形成タイプ。
5	スウォームドローン	SDCS-16/Type LightWave	8	波状攻撃タイプ。
5	艦載機	（仮）	999	既存の仮データ。
6	補助装備	誘導レーザー	0	紐づけられた兵装と連携する誘導用レーザー。
6	補助装備	IOG誘導レーザー	1	紐づけられた兵装と連携する誘導用レーザー。照射が中断しても紐づいた兵装は慣性誘導で飛翔する機能が追加される
6	補助装備	マーカードローン	2	長距離攻撃との連携用ドローン。
7	補助装備	氷塊	0	ビーム砲に対する弾道干渉。
7	補助装備	ソーラーセイル反射鏡区画	1	ビーム砲に対する弾道干渉。
8	特殊飛翔体	火炎放射器	0	投影面の表面区画を対象とする兵装。
8	特殊飛翔体	酸化剤配合火炎放射器	1	投影面の表面区画を対象とする兵装。威力改良型。
8	特殊飛翔体	ナパーム弾放射器	2	投影面の表面区画を対象とする兵装。スリップダメージ付与型。
8	特殊飛翔体	FAE-BRAVE火炎放射器	3	投影面の表面区画を対象とする兵装。燃料気化拡散型


## マップ部隊・設備（兵装カタログとは別）

アクティブレーダー誘導・対艦ミサイル群、小惑星弾、埋伏艦、短距離跳躍艦は恒星系マップ上の非プレイアブル接敵部隊候補。戦闘内の小惑星弾構成ハルとは区別する。短距離跳躍装置・光学迷彩は設備候補であり兵装IDを割り当てない。

## 実装時の注意

現行 `MvpWeaponDefinition` に `Description` を追加し、既存7件に説明文を設定する。将来候補は性能未定のまま稼働中の `MvpWeaponCatalog.Entries` へ追加しない。現行GetはLocalIdを配列添字として扱い、建造UIも7枠固定のため、候補の追加には別途互換設計が必要。説明文は保存形式変更を必要としない。コード適用・実行検証は未実施。

## 照準対象の定義
既存の WeaponTargetCategory はFlags enumとして定義されています。
[Flags]
public enum WeaponTargetCategory
{
    None     = 0,
    Ship     = 1,
    Aircraft = 2,
    Missile  = 4
}


CSVでは整数値として保存可能です。
値	照準可能対象
0	なし
1	対艦
2	対艦載機
3	対艦・対艦載機
4	対ミサイル
5	対艦・対ミサイル
6	対艦載機・対ミサイル
7	全対象

これは兵装自体が照準可能な対象を表す項目であり、Family IDによって決まる被照準対象としての分類とは別です。