# Phase 00 · 排程、資源釋放與長時間穩定性

<a id="edit-mode"></a>
## M4 最後兩項檢查 · Edit Mode

兩輪長測完成後，只需在 Unity 6.0（6000.0.85f2）的 Test Runner 執行一次。無需開啟 Profiler、建立新場景或再跑 15 分鐘。

1. 在 GitHub Desktop 同步 main。確認 Unity 開啟同一份專案，停止播放，等待編譯完成，保持 Burst Compilation 開啟。
2. 進入 Window → General → Test Runner → EditMode，清除搜尋和篩選。確認 Metropolis.Tests 下有 10 項，按 Run All。若只看到 5 或 8 項，先核對專案路徑、更新狀態與 Console。
3. 完成後按 Export Results，保留完整 XML。即使有失敗或 Inconclusive 也請匯出。若無法編譯，保留第一條紅色錯誤及檔名、行號。

|測試|項數|通過條件|
|---|---:|---|
|MatchesReferenceTwice|5|五種模式各自對照參考輸出兩次|
|TracksEveryItemOnce|2|BurstJobs、EcsChunks 的分工合計各 10,001 筆，輸出正確|
|ReleasesResourcesAfterValidationFailure|1|五種模式都在預定的網格項目觸發驗證錯誤，釋放後可安全再次 Dispose|
|WorkerExecutionsOverlap|2|每種模式四個獨立批次都通過輸出驗證，且各模式至少一批觀察到兩條以上 Worker 的執行區間重疊|

目標為 Metropolis.Tests 的 10 項全部 Passed，沒有失敗、跳過或未定。先前只有 5 項的 XML 無法替代這次結果。

**重疊證據**　每個批次使用 10 萬筆網格。Editor 測試在原本的 ParallelBurst 或 Chunks 運算前後，各向同一個原子計數器取一次序號。每筆或每個 chunk 都有獨立的紀錄位置。完成後以事件先後還原區間，排除主執行緒索引 0，同一 Worker 的重疊區間只算一次。每批獨立計算峰值，Console 的 `worker peaks per dispatch` 會列出四個數字。四批都缺乏重疊證據時會回報 Inconclusive。

此測試無需讀取 Profiler 標記。它只能證明加入記錄的工作呼叫在時間上重疊，無法推斷實體核心位置、原始未記錄批次的重疊時間或加速比。原子操作會影響排程，因此只在獨立驗收批次使用，未加入 Player 或一般基準的計時迴圈。

## 其他診斷工具

下列兩項檢查從 Unity 頂端 Metropolis 選單執行。先停止播放並等待編譯完成。若 Profiler 有想保留的舊錄製，先用儲存圖示存檔。新錄製會占用 Profiler 的循環緩衝區。請分開跑這兩項，長測時可關閉 Profiler。

## 1. Run Editor Checks

在編輯模式直接點選，不用按 Play。進度視窗可取消。完成後 Finder 會選取 `editor-checks.json`，請保留檔案和 Console 中的任何錯誤。執行期間避免切換播放模式、匯入或改動腳本。

- 以 10 萬筆固定網格資料執行 BurstJobs 與 EcsChunks，各量 4 組，每組 32 次並比對參考值。暫時啟用 Editor CPU Profiler，在自訂標記內讀取與工作名稱相符的 Worker 時段，最後還原錄製、目標及 CPU 設定。
- `frames` 列出工作名稱、幀號及各 Worker 忙碌毫秒數。同一執行緒的巢狀標記只算一次。只有時段實際重疊才計入峰值。`jobsPeak` 與 `chunksPeak` 都至少為 2，表示兩種工作都觀察到至少兩條 Worker 同時處理。未錄到標記或峰值不足時列為待確認。此指標無法判斷實體核心位置或負載是否最佳。
- `dispatches` 每組另做一次帶計數的工作，以 Unity 的 job thread index 分開統計負責的筆數。每組 `itemsByJobThreadIndex` 加總應為 100,000。索引可含主執行緒協作，與 Timeline 顯示的 Worker 編號無直接對應。這次計數不計入上述 32 次。`scheduleMs` 和 `completeMs` 是每 Tick 的平均，後者包含工作、主執行緒協作及等待。
- 接著暫時開啟 Native Leak Detection 的 EnabledWithStackTrace，五種模式各建立、驗證、釋放 20 次，檢查 NativeArray、查詢持有狀態及 ECS World，並記錄釋放後的 Unity 全域記憶體快照。結束時還原偵測設定。檢查 `releaseCycles` 為 20、`trialsReleased` 為 100，並查看 `messages`（最多十條錯誤或疑似配置及洩漏警告）、`jobDebugger` 和 `nativeLeakMode`。
- `outcome` 為 Completed 僅表示流程結束。仍須檢視時間重疊、配置趨勢與錯誤訊息。這項檢查只涵蓋測試所持有的資源及觀測期間。若 Unity 在離開播放模式或網域重新載入才回報洩漏，也請保留 Console 訊息。沒有清除 Editor 中其他資源的追蹤紀錄。
- 若 `frames` 為空，單憑 `dispatches` 只能確認分工。上方的 Edit Mode 測試可獨立檢查 Worker 呼叫是否重疊。

## 2. Run Mac Soak (15 min)

Build Profiles 選擇 macOS、Apple Silicon。選單會在 `Builds/macOS/MetropolisSoak.app` 建置並啟動獨立測試，不覆寫原有的 `Metropolis.app`。若未自動啟動，可在 Finder 雙擊新程式。長測程式會顯示 900 秒進度，原本的 85 筆測試仍由 Build Mac Benchmark 建置。

接上電源，把 Mac 放在通風的硬質平面，保持測試視窗在前景、避免休眠及同時編譯。需要停止時按 Command + Q。若單次運算片段或兩次運算間的停頓超過 5 秒，程式會停止並記錄異常。如果出現明顯過熱或系統不穩定，請立即停止。程式讀得到 macOS 熱狀態時，達到 serious 或 critical 會停止。未取得數值時仍應注意散熱。

- 使用同一組 10 萬筆網格，每段建構新的試驗、比對參考結果、暖機 16 次，交替 45 段 BurstJobs 及 45 段 EcsChunks。每段累計 10 秒運算，以約 100 毫秒為單位讓出畫面更新，結束時再次比對並釋放。900 秒不含建置、畫面更新、暖機、驗證和寫檔，實際時間會稍長。
- 每完成一段便更新 `player-soak.json`。正常結束或測試回報錯誤時嘗試用 Finder 選取它。未完成檔案標為 Interrupted 或 Stopped，保留已完成段落。Completed 需有 90 段和至少 900 秒實測，不能用不完整的長測判定通過。
- `benchmark.rows` 與原始基準沿用相同時間單位，setupMs、coldMs 未量測填 −1。分模式比較前後各 5 段的平均、P95、P99、吞吐量及 CPU，檢查是否出現持續劣化。RSS 及 Unity 全域已配置記憶體為每段釋放後的快照，零呼叫執行緒配置不代表沒有原生記憶體洩漏。
- `thermalPeakByWindow` 為各段觀測到的最高系統熱狀態。−1 無讀值、0 正常、1 輕度、2 嚴重、3 危急。此值為系統狀態，無攝氏溫度或功耗。熱保護中止時注意看 error。

### macOS 程序 CPU 計時修正與複測

M4 已完成複測。新版使用 Mono 與 macOS 程序 CPU 時鐘，90 段各包含 100 個運算片段。RSS 首尾增量由 564.97 降至 15.41 MiB，後半段由 281.52 降至 0.11 MiB。兩輪均完成 900 秒，最高系統熱狀態為輕度。首輪未記錄後端，仍無法確定原因或排除其他情境的洩漏。下列步驟供日後重現使用。

首輪 M4 獨立版完成 90 段，累計運算 900.01 秒。釋放後的程序常駐記憶體（RSS）從 352.91 增至 917.88 MiB，89 次相鄰比較全數上升，每次增量中位數為 6.25 MiB。Unity 全域已配置量僅從 104.13 增至 106.45 MiB。兩者涵蓋的記憶體範圍不同，仍需釐清增長來源。

舊版在每個約 100 毫秒的片段前後讀取 `Process.TotalProcessorTime`。[Unity Mono 公開實作](https://github.com/Unity-Technologies/mono/blob/unity-main/mono/utils/mono-proclib.c#L394-L525)分別取用使用者與核心時間，macOS 路徑會列舉執行緒。假設每次列舉留下 16 KiB，約 100 個片段 × 2 次讀取 × 2 次列舉即為 6.25 MiB。首輪未記錄執行後端和片段數，這項推算只能作為待驗證的假設。

macOS Editor 和 Player 的 CPU 計時改用 [Apple 程序時鐘](https://github.com/apple-oss-distributions/Libc/blob/main/gen/clock_gettime.c#L94-L99)，以整個程序的使用者與核心 CPU 時間計算單核心百分比。Tick 和片段經過時間仍由 Stopwatch 量測，工作量和取樣頻率維持原設定。

1. 保留舊結果。在 GitHub Desktop 的 main 上 Fetch 並 Pull，等待 Unity 編譯完成。讓 Mac 恢復平常溫度，沿用首輪的供電、視窗與建置設定。
2. 停止播放，從 Metropolis → Run Mac Soak (15 min) 重新建置執行。直接開啟原有的 .app 會使用舊程式。
3. 保留最新的 `player-soak.json`。新版 `cpuClock` 應為 `clock_gettime_nsec_np(CLOCK_PROCESS_CPUTIME_ID)`，`backend` 記錄編譯後端，`slicesByWindow` 記錄每段片段數。完整結果應有 90 個正數片段計數、90 個熱狀態和 90 列量測。若中途停止，保留 error 與已完成的資料。
4. 比對兩輪的相鄰 RSS 增量中位數、後半段趨勢、Unity 已配置量，以及各模式前後 5 段的效能與熱狀態。若仍持續增加，另用 Instruments 的 VM Tracker 或 Allocations 追查增長類型。即使增長消失，也只能支持計時路徑影響量測的假設。

## 找不到檔案時

在 Finder 按 Command + Shift + G，依本機記錄開啟下列路徑，選取最新資料夾。若變更過產品識別名稱，以畫面或 Console 顯示的路徑為準。

|環境|Finder 路徑|資料夾開頭|
|---|---|---|
|Editor|`~/Library/Application Support/DefaultCompany/cities_skyline/Benchmarks/`|Checks-|
|Player|`~/Library/Application Support/com.DefaultCompany.cities-skyline/Benchmarks/`|Soak-|

## Linux 共用核心交叉檢查

使用 .NET 8，在專案根目錄執行下列命令。輸出位置需為新檔。

```bash
mkdir -p runs
DOTNET_TieredCompilation=0 dotnet run --project tools/Soak -c Release -- 900 runs/phase00-clr-soak.csv
```

上限四路 Parallel.For，每批最多 64 筆，每 Tick 重設輸出為 NaN，平行處理 10 萬筆網格，逐筆對照獨立參考值。每約 10 秒輸出一次，重新建立輸出陣列。此處 900 秒採牆鐘，包含正確性檢查和取樣。meanTickMs 只含平行運算。cpuPercentOfOneCore 是整個程序的 CPU 時間相對於視窗時間。每段結束後強制 GC 並記錄受控堆及 RSS。共用主機負載可波動。這份結果不能驗證 Unity 排程、原生容器或 M4 散熱。
