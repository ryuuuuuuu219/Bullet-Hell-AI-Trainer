# 爆発半径CSV接続

## 変更

- WeaponExplosionCatalog.cs：同梱CSVのLegacyLocalId→ExplosionRadiusを読む。実装済み行の欠損・非数・負数・重複を拒否。未実装行のNAは未定義のまま扱う。
- WeaponExplosionCatalogSync.cs：メモの原典をResources/WeaponCatalog.csvへ同期する。Editor起動時、ビルド前、メニュー「AYBS/Sync weapon explosion radii」で実行。既存7兵装の半径が揃うことを検証する。
- MvpWeaponCatalog：半径のみCSV参照。現行の威力・速度・射程等は変更しない。CSVのFamilyId体系は現行enumと一致しないため、既存対応用LegacyLocalIdを使用する。
- MainBattle.Ammo、DuelSandbox.Settings、ビーム弾種変更：旧威力×1.5の再計算を廃止し、定義の半径を維持。
- BattleshipProjectile：定義の半径を実弾・ミサイル・衝突体へ渡す。ProtectionTestProjectileも渡された半径を保持し、ビームを含む試験経路で上書きしない。
- 半径0ではAoEなし。半径0のHE/Plasmaは直接命中処理へ進む。初回接続では半径が正のAP等も消滅時にAoEを発生させていたが、現在は後述の弾種分類判定で制限する。

| 現行兵装 | 半径U |
|---|---:|
| 10.3cm実体弾砲 | 100 |
| 57cm実体弾砲 | 9500 |
| ASM-Block1 | 10000 |
| 7.7mm機関砲 | 0 |
| 1.5GWビーム砲 | 6000 |
| 1.5GWビーム砲(パルス) | 160 |
| B24恒星系小惑星弾構成ハル | 500 |

## 初回接続時の検証

隔離QAのWeaponExplosionCSVFinal.logで **WEAPON_EXPLOSION_CSV_PLAYMODE_PASS**。

- 全7兵装の半径がCSVと一致し、現行Powerは不変。
- 初回接続時はビーム4弾種への切替後も0（後述の追加指定で半径を変更）。
- 実際の発射経路で6兵装（ビームはPlasma）へ半径が伝達される。
- 試験飛翔体の半径0ではAoEなし、正の半径ではAPでもAoEを1回だけ発生。
- 発射時の爆風威力保持、CSVの引用符・カンマ、未実装NAの維持、実装済みNAの拒否。
- 原典CSVと同梱CSVのバイト一致、git diff --checkを確認。

既存のUnityEditor.Search.SearchDatabase起動時例外はログに残る。機能テストのPASSとEditor全体の無例外は区別する。配布ビルドの実行検証は未実施。

## 範囲

未実装のCIWS・火炎放射器等はCSVの半径0を同梱するが、兵装自体を実装・出現させてはいない。兵装性能全体の移行・調整は引き続き保留。旧テスト補助のProjectileEffects.ExplosionRadius関数は互換用に残るが、通常発射・弾種変更・試験飛翔体の半径決定には使わない。

## ビーム爆発半径の追加指定（2026-12-08）

- ビーム砲・パルスビーム砲の24行をCSV Power×4 Uへ変更。上表も変更後の値。その他の兵装は変更しない。
- 原典とResources CSVを同期。実行時の威力等、半径以外の性能は変更しない。通常ビームのCSV Powerは1500、現行コードのPowerは200のままであり、半径はCSV基準の6000 U。
- BeamExplosionRadius4.logでWEAPON_EXPLOSION_CSV_PLAYMODE_PASS。全7兵装のCSV読込、ビーム4弾種への切替、発射経路への半径伝達、半径0/正のAoE条件、発射時爆風威力の保持を検証。
- ビーム24行のPower×4と原典・同梱CSVのバイト一致を確認。既存SearchDatabase起動時例外は継続。手動プレイと配布ビルド検証は未実施。

## 弾種分類によるAoE判定（2026-12-08）

兵装と発射済み飛翔体に弾種選択管理分類 `enum_effect` を持たせる。値は `ballistic`・`Beam`・`other`。実体弾砲とミサイルはballistic、ビーム砲・パルスビーム砲はBeam、それ以外はotherとする。

| 分類 | 弾種 | AoE |
|---|---|---|
| ballistic | HE・HEAT・HESH | あり |
| ballistic | AP・APC・APCR | 無効 |
| Beam | Plasma | あり |
| Beam | F.Beam・E.Beam・N.Beam | 無効 |
| other | 弾種によらない | あり |

すべて爆発半径が0より大きいことを必要条件とする。分類に属さない弾種・不正な分類はAoEを発生させない。無効化しても半径の設定値は保持する。
分類・弾種・半径を発射時にコピーし、発射後の選択変更は既発射弾に反映しない。消滅時とHE/Plasmaの即時爆発経路は同じ判定を使用する。HEAT/HESHの直接命中処理は維持し、消滅時にこの表で判定する。爆風威力は発射時の値を保持し、重複爆発させない。

実装は `AmmoExplosionRules.Allows`、MvpWeaponDefinition/RuntimeのEffectGroup、ProjectileFlightのCanExplodeへ接続。通常発射・光子/中性子の試験飛翔体経路・衝突体へ分類を渡す。単独の試験飛翔体は明示分類がなければ選択弾種からballistic/Beamを決める。

### 弾種分類の検証結果

- 隔離QAのAmmoExplosionGroupsBundled.log：WEAPON_EXPLOSION_CSV_PLAYMODE_PASS、終了コード0。
- 3分類×10弾種×半径0/正の60組合せで実際の消滅時AoE生成数と二重生成防止を確認。通常発射の分類伝達、発射後のRuntime分類・弾種変更が既発射弾に影響しないこと、既存のCSV半径・発射時爆風威力保持も確認。
- 原典同期付きの実行はWeaponCatalog.csvの共有違反でテスト開始前に失敗。RunBundledInPlayModeで既存の同梱CSVを使用して検証した。原典CSVは作業中の確認で以前の同梱版との差異があり、上書き・再同期していない。現行原典の再同期確認は未完了。
- 手動プレイ・配布ビルドの検証は未実施。
