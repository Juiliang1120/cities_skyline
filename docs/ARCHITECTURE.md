# 基準架構

Metropolis.Benchmarks 的 Core 只使用 .NET Standard 2.1 能力。Scenario 產生固定輸入，Kernel 透過泛型 struct 讀取資料，Oracle 獨立產生期望值。Measurement 驅動 ITrial，將初始化、首次執行、暖機、取樣和驗證分開。tools/Bench 直接編譯相同原始碼供 Linux 執行。

UnityTrial 管理原生緩衝與隔離 World，作業每次完成後才讀取結果。A 至 D 共用唯讀 NativeArray<Sample>，每筆輸出具有單一寫入者。E 用 Entry.Index 對應唯讀資料，依 chunk 更新 Entry.Result，不假設查詢順序。所有權限由 World、query 及 NativeArray 各自管理，建構失敗和正常結束皆走 Dispose。B、D、E 在實際計算中透過 BurstDiscard 偵測 managed fallback，遇到 fallback 產生 NaN 使校驗失敗。

MonitorPanel 於場景啟動時讀取 UI Toolkit 文件，切換情境時才更新內容。BenchmarkSetup 僅在 Editor 執行。測量期間會同步阻塞 UI，避免混入逐幀更新。這個執行器不負責遊戲時鐘或渲染效能測試。
