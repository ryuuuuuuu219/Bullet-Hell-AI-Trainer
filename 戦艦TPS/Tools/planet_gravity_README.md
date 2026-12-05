# 惑星引力CSV検証

`planet_gravity.py` は標準ライブラリだけで動く読み取り専用プレビュー。既存のCSV編集／インポーターが未実装のため、下記の最小入出力を提供する。SOのフィールド追加、既存データ更新、インポート拒否は行わない。

惑星CSVは `stageId,center,radius,gravitySpeed`。centerセルはJSONの `{"x":123,"y":456}`（CSV上では引用符をエスケープ）。各惑星1行。既存の惑星フィールド以外に減衰係数などは追加しない。`compare_planet_gravity.py` の出力を入力例として使用できる。

コアCSVは `stageId,id,x,y`。自艦はidをplayerとし、敵艦は各IDを指定。x/yは絶対戦闘座標Uで、敵艦は編成originを加算済みとする。--half-extentは戦闘領域の半幅U。全惑星を使用し、領域外中心も除外しない。

```powershell
python Tools/planet_gravity.py ValidationWork/PlanetGravity/planets.csv --stage IP001 --half-extent 2500 --cores ValidationWork/PlanetGravity/cores.csv --grid 31 --output ValidationWork/PlanetGravity/IP001
python -m unittest discover -s Tools -p test_planet_gravity.py -v
```

SVGは赤が合成100 U/s以上、青が未満、矢印は方向。点へのホバーで位置・合成ベクトル・強度を表示。JSONには格子・コア判定、惑星とコアの接触、惑星同士の接触を独立に出力する。コア接触は形状の外縁を用いる艦体接触検査ではない。惑星表面のコアはinside=falseで配置許可、接触の注意対象となる。格子の未検出はあり得るため安全証明ではない。

Unity Editorを閉じて `-batchmode -nographics -quit -projectPath <Unityプロジェクト> -executeMethod PlanetGravityChecks.Execute -logFile <ログ>` で受入計算を実行すると、`ValidationWork/planet_gravity_unity.json` に既存全ステージの初期コアと21×21格子の実計算を出力する。その後：

```powershell
python Tools/compare_planet_gravity.py ValidationWork/planet_gravity_unity.json --output ValidationWork/PlanetGravity
```

比較許容誤差は成分ごとに絶対0.002 U/sまたは相対2e-5。UnityのVector2と逐次合算はfloat、Pythonはdoubleであるため。単独の解析解はUnity側で0.0001 U/s未満を確認する。report.jsonに既存設定の再調整候補を記録する。これは数値計算の検証で、Play Mode受入とは別。

## Play Modeでの適用・回帰検証

Assets・Packages・ProjectSettingsを検証専用プロジェクトへコピーし、そのコピーのproductNameを `AYBSPhase16Validation` に設定して実行する。初回のパッケージ解決が止まる場合は、元プロジェクトの `Library/PackageCache` と `Library/PackageManager` もコピーして再試行できる。ユーザーの実データを使う元プロジェクトで主戦闘回帰を実行しない。

- `-executeMethod PlanetGravityPlayModeChecks.RunInPlayMode`：カメラを含む最小シーンのPlay Modeで艦・砲弾の実コンポーネントを固定刻みで進め、速度合成・距離の再計算・相殺・領域外惑星・表面侵入防止と兵装別適用範囲を確認。
- `-executeMethod MainBattleChecks.RunInPlayMode`：主戦闘の既存回帰。検証コピーのシーンを接続し、勝敗・撤退・帰還・保存なども含む。
- いずれも `-batchmode -nographics` を使用し、`-quit` は付けない。終了はテスト側が制御する。PASSマーカーだけでなく例外と最終終了コードも確認する。

自動Play Modeテストと、画面を見ながら行う手動操作・ゲームバランス受入は別に扱う。
