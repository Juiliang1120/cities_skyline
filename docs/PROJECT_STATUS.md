# 專案狀態

|項目|現況|
|---|---|
|Current Phase|01 Core Architecture & World Foundation，開發中，待 M4 驗收|
|Approved Phases|00 有條件通過，已核准 01，未授權 02|
|Phase 01|[青嶼灣與字體展示](phases/01.md)、固定時鐘、分頻、相機、Mac 觸控板手勢、地形取樣、雙語 HUD、效能監控。雲端核心測試 16/16，Unity 專屬資源測試 2 項待執行|
|Phase 00|環境盤點、Unity 初始檔案、C# 核心、CLI、雲端數值測試、M4 Editor 與 Player 各 85 筆、Edit Mode 10/10（兩種模式各四批 Worker 重疊峰值均為 9）、三種 Burst Inspector 編譯輸出|
|M4 Diagnostics|M4 Editor 釋放檢查完成 100/100，兩輪 Player 900 秒完成，複測後半段 RSS 僅增加 0.11 MiB|
|Blockers|已檢視青嶼灣繁中畫面。待更新後的 Unity 6 匯入、EditMode、M4 Player、觸控板操作及[視覺審查](VISUAL_REVIEW.md)。Phase 00 雙語與 Retina 尚待補件|
|Known Issues|參閱 [已知限制](KNOWN_ISSUES.md)|
|Latest Benchmark|[一般](../results/baseline.json) 與 [壓力](../results/stress/baseline.json) 均為 Linux A-CLR。M4 基準及待驗證項目見[階段報告](phases/00.md)|
|Latest Git Checkpoint|以 `git log -1 -- Assets/Metropolis` 查詢 Phase 01 版本|
|Next Allowed Actions|進行 Phase 01 實機測試、修正、視覺審查與報告。保留 Phase 00 待補項目|
