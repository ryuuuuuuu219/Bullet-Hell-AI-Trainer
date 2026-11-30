# 工程14b：PX高速砲艦

2026-12-01。PX単艦主戦闘を資産化・検証。工程14b全体・工程17は未完了。

## 艦種ID衝突の訂正

前回の実装でミサイル駆逐艦へ割り当てた20は、PX定義でPXFastGunboat=20として確定済みだった。仕様確認漏れによる衝突を訂正し、PX=20を優先、LongRangeGunboat=21を維持、MissileDestroyerを22へ移行した。

P5L3/L4/L5の専用プリセット3件のshipTypeと編成3件の先頭shipTypesを20→22に変更。GUID・個体ID・兵装・配置は保持。全登録StageDataを検査し、P5の3ステージをPlay Mode再検証。今回移行したのはリポジトリ内の対象6資産。リポジトリ外の独自コピーの20を無条件に22へ読み替える処理は設けない。

## 資産と実装

Assets/Data/StagesにPX.asset、PX_Formation.asset、PXFastGunboat.assetを追加。PXStageSetup.CreateMissingAssetsは不足分のみを作成。PXStageChecks.RunInPlayModeを分離QA入口として追加。

実装用にstageId=PX、formationId=PX_Formation、instanceId=PX_Ship_001を採用。三角コア・startAngle270・seed233、コア2000、砲塔400、大口径砲4／機関砲6、Basic16／ERA5／AEM5、referenceSections36、baseSpeed600／baseTurnSpeed50。他設備は確定初期値。大口径砲の方式は明記されている既存Powder既定値。

プレイヤー(0,-25000)・90°、敵(0,0)・270°、TOr3000/C1・両対象player、惑星なし、敵撤退なし、難易度6、戦術重み[1,1,0,0,0,0,0]。PXの質量未確定は補完せず、主戦闘の惑星配列も空を維持。

## 検証

Unity6000.4.6f1、分離QAで実行。ValidationWork/Phase14bPX.log：P5_STAGE_PASS（L3/L4/L5）とPX_STAGE_PLAYMODE_PASS。

- 全登録StageDataの参照検査、20/21/22の識別、P5各37隻の生成・HP・AI・撃破／撤退勝利を再確認。
- PXの指定建造値で生成成功。位置・向き、コア2000・砲塔10基各400・装甲HP100を確認。
- TOrの生きたplayer参照、半径3000、C1代替対象、前進全速を確認。
- HP1でも敵撤退せず、旗艦撃破で勝利して報酬確定。
- 新規3資産の本体GUID参照を確認。コンパイルエラーなし。
- UnityEditor.Search.SearchDatabaseの既存ArgumentOutOfRangeExceptionは今回も検出し、ゲーム検証結果とは別に未解決として残す。

## 残件

PX(t)へのマップ追従、自動到達遷移・攻略保存は工程17。自然戦闘バランス・実効旋回性能の受入は今回対象外。P7専用兵装と未確定の主戦闘随伴向き、攻撃／防衛・IPデータの登録は工程14bに残る。
