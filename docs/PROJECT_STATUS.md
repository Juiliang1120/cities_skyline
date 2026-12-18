# 專案狀態

|項目|現況|
|---|---|
|Current Phase|00 Environment & Benchmark，BLOCKED|
|Approved Phases|僅授權執行 00，尚無通過驗收的階段|
|Completed Tasks|環境盤點、Unity 初始檔案、C# 核心、CLI、雲端數值測試、M4 Editor 與 Player 各 85 筆、原有 Edit Mode 五項、三種 Burst Inspector 編譯輸出|
|In-progress Tasks|M4 Editor 釋放檢查完成 100/100，兩輪 Player 900 秒完成，複測後半段 RSS 僅增加 0.11 MiB|
|Blockers|首輪 Editor 未錄到 Worker 重疊時段，待 M4 [Edit Mode 十項測試](PHASE00_CHECKS.md#edit-mode)的 XML 確認三項診斷及兩項重疊檢查|
|Known Issues|參閱 [已知限制](KNOWN_ISSUES.md)|
|Latest Benchmark|[一般](../results/baseline.json) 與 [壓力](../results/stress/baseline.json) 均為 Linux A-CLR。M4 基準及待驗證項目見[階段報告](phases/00.md)|
|Latest Git Checkpoint|原始標籤 phase00-cloud。診斷工具版本以 git log -1 -- Assets/Editor/BenchmarkDiagnostics.cs 確認|
|Next Allowed Actions|補齊 Phase 00 驗證、修復缺陷、更新報告，等待明確批准|
