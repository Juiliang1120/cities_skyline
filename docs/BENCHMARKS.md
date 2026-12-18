# Phase 00 量測契約

## 分組

|模式|執行方式|狀態|
|---|---|---|
|A-CLR|.NET 8 單執行緒、managed 陣列|雲端已執行|
|A|Unity managed 主執行緒、NativeArray|M4 初始 85 筆已涵蓋|
|B|Burst IJob.Run 同步單執行緒|M4 初始 85 筆已涵蓋|
|C|無 Burst 的 IJobParallelFor，batch 64|M4 初始 85 筆已涵蓋|
|D|Burst IJobParallelFor，batch 64|M4 初始 85 筆已涵蓋|
|E|Burst IJobChunk，獨立 ECS World|M4 初始 85 筆已涵蓋|

僅在相同 Unity 執行檔與條件下取平均時間比值。A/B 含同步 job 包裝成本，C/D 比較平行工作是否編譯，A/C 及 B/D 包括排程與同步成本。E 單列。切勿混入 CLR、不同機器、Editor 或不同 Player 結果。

## 固定輸入與驗證

每個情境使用 System.Random(4103) 建立唯讀樣本，單次執行內各模式共用資料，跨 runtime 請先核對序列。每 tick 重播同一輸入，不累積狀態。數量 1,000、10,000、100,000，另有 CLI 選配 1,000,000。位置和速度使用 1/30 秒步長，速度下限 0，參考值以 double 計算再轉 float。容許誤差 max(1e-6, |expected| × 1.2e-7)，其餘結果精確比較，NaN、無限值皆拒絕。

- 跟車距離以相鄰里程扣除車長 4，尾車記為 -1。
- 網格每格一筆，寬 256，單位半徑查詢周圍八格，排除自身與越界。以座標字典交叉檢查，不計建索引成本。
- 尋路測量單向道路 DAG 的最短成本，前進一或兩節點，邊權重分別為 1+j%5、2+j%7，j 為終點索引。以完整距離表向前鬆弛校驗滾動計算。256、4,096 節點各配 32、256 個請求。未測一般有環道路、路徑重建或交通行為。

## 指標

先驗證首次 tick，暖機 16 次，再記錄 128 次，最後再驗證。10 萬筆網格另連跑至少 3 秒或達 20 萬次上限。平均由個別 tick 時間計算，中位數取中央值，P95/P99 取 nearest rank。吞吐量為每秒處理筆數或請求數。setupMs 含 trial 建立和緩衝初始化，排除輸入和參考答案生成。coldMs 為每個窗口第一次執行，可能已暖機，無法單獨代表編譯時間。

scheduleMs 為排程呼叫附近的時間，joinMs 含 Complete 等待與主執行緒協作，兩者都在總時間內，不能直接相減求核心耗時。無排程記 0。Unity Profiler 實測編譯及純工作時間待補。threadAllocatedBytes 僅統計計時迴圈的呼叫執行緒。workingSetBytes 為程序 RSS 快照，nativeBytes 在 CLI 為 -1，Unity 使用 Profiler 全域已配置記憶體，無法單獨代表容器。CPU 為程序 CPU 時間除以牆鐘時間，100% 表示一核心，短測受時鐘粒度影響可為零或超過 100%。

第一輪 results/baseline.* 共 17 筆，第二輪 results/stress/baseline.* 共 21 筆。每份 JSON 包含機器時鐘 UTC、CPU、OS、runtime、種子及計時頻率。使用 Release、TieredCompilation=0、SDK 8.0.428、單執行緒。KVM 共用主機未綁核，未控制其他租戶、頻率和功耗。短時資料只供定位，決策前應以 M4 獨立 Player 多次長測。

## Phase 01 · 核心量測

Linux x64、.NET 8 Release，DOTNET_TieredCompilation=0。依 README 執行 tools/Foundation。10,000 次不規則更新後，連續 1,000,000 次 Advance(16667) 含回呼，兩次觀察為 9.065、15.674 ms，呼叫執行緒皆為 0 B 受控配置。首次建立 RegionMap 高度陣列分別為 57.743、80.788 ms。兩次數值僅供觀察波動，不含 Unity 網格、植被、UI、GPU、Mac 或城市負載。實機量測流程見 [UI 效能](UI_PERFORMANCE.md)。
