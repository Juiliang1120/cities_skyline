# 專案狀態

|項目|現況|
|---|---|
|Current Phase|03 交通模擬，開發中，待 Unity 與 Mac 實機驗收|
|Approved Phases|00、01、02 均有條件通過。Phase 03 已核准開發|
|Phase 03|[交通模擬](phases/03.md)，可編輯示範路網、限速尋路、跟車、路口放行與雙語交通選單。初版 Unity Edit Mode 91/91。修正市內憑空發車後只從聯外道路入城，已修正同型直路的跨段排隊空隙。四款車型分三級細節，近景使用 Blender 網格。[斜接路口與折返彎](phases/03.md#斜接路口與折返彎)與[坡地人行道和游標吸附](phases/03.md#坡地人行道與游標吸附)已修正，新增[臺北基隆河地形與繁中數字對齊](TAIPEI.md)。四種路型新增[自動跨河橋與地景](phases/03.md#自動跨河橋與地景)，並加入[道路日照與行道樹](phases/03.md#道路日照與行道樹)。使用者已確認光影效果。單一 Mac 版整合[青嶼灣、臺北淡水河及基隆河大彎](phases/03.md#地圖切換)，遊戲內切換可保留各自進度至退出。新增[清晨與傍晚的金色餘暉](phases/03.md#清晨與傍晚的金色餘暉)。[最高速由 4× 提至 8×](phases/03.md#最高速驗證)。雲端核心測試 133/133，含 28 項交通與模型測試。[Mac 六張截圖](VISUAL_REVIEW.md#phase-03--mac-六張截圖複驗)確認跨段車距恢復、近景車模可見且停發後 121 趟全數抵達。待新版 Edit Mode 結果、動態操作與效能複驗。|
|Phase 02|[道路建造與實機驗收](phases/02.md)，連續鋪設、單段替換及拆除、復原與重做、資訊面板、路基與路口、局部網格更新。雲端核心測試 64/64，含 48 項道路測試。已審查 [Mac 版 11 張截圖](VISUAL_REVIEW.md#mac-獨立版複驗)，確認分段拆除、復原與重做。Unity Edit Mode 77/77。[最終驗收報告](phases/Phase02-acceptance.pdf)|
|Phase 01|[青嶼灣與字體展示](phases/01.md)、固定時鐘、分頻、相機、Mac 觸控板手勢、地形取樣、雙語 HUD、效能監控。M4 Edit Mode 18/18，含 16 項核心、2 項資源。Phase 00 回歸 10/10。[最終驗收報告](phases/Phase01-acceptance.pdf)|
|Phase 00|環境盤點、Unity 初始檔案、C# 核心、CLI、雲端數值測試、M4 Editor 與 Player 各 85 筆、Edit Mode 10/10（兩種模式各四批 Worker 重疊峰值均為 9）、三種 Burst Inspector 編譯輸出|
|M4 Diagnostics|M4 Editor 釋放檢查完成 100/100，兩輪 Player 900 秒完成，複測後半段 RSS 僅增加 0.11 MiB|
|Follow-up|使用者確認主題警告與 Leak Detected 均已消失。原 13 筆配置來源未明，追蹤持續運作記憶體、滑鼠分項及介面縮放，見[複驗結果](phases/01.md#複驗結果)。Phase 00 尚有獨立視覺項目|
|Known Issues|參閱 [已知限制](KNOWN_ISSUES.md)|
|Latest Benchmark|[一般](../results/baseline.json) 與 [壓力](../results/stress/baseline.json) 均為 Linux A-CLR。M4 基準及待驗證項目見[階段報告](phases/00.md)|
|Latest Git Checkpoint|以 `git log -1 -- Assets/Metropolis` 查詢目前版本|
|Next Allowed Actions|核對 Phase 03 的 Edit Mode 結果、跨河橋選取、日夜光影與行道樹渲染、路口停等距離與動態車模切換，量測幀時間和記憶體。持續追蹤 Phase 02 視覺和操作項目|
