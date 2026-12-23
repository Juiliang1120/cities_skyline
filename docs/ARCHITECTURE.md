# 系統架構

## Phase 01 · 世界基礎

- `Metropolis.Core` 不依賴 Unity。SimulationClock 將微秒差乘以 30 和倍率，用整數餘數累積。每幀最多 12 步，餘額保留。暫停凍結餘數與積欠。TickScheduler 按步數發送 30、10、5、1、0.2 Hz 事件。RenderSeconds 在相鄰步間插值，僅供顯示。
- RegionMap 的 385 × 385 高度陣列以公尺為單位，X 向東、Z 向北。每格 8 公尺，每塊 64 × 64 格。Landscape 合併每塊的頂點、林木與陰影，共 36 個網格，同用一份材質。水面高度為零。外圈向海延伸，勘查區限制在中心正負 1,024 公尺。
- `Metropolis.Runtime` 由 WorldSession 管理場景資源、單調時間取樣、相機與 [HUD](UI_ARCHITECTURE.md)。退出時解除訂閱、還原幀率設定並銷毀動態網格、材質、縮圖與 PanelSettings。相機依實際時間移動，模擬暫停仍能觀察世界。
- WorldSetup 只在 Editor 開啟場景及建置。兩個場景共用入口，以序列化欄位控制是否先展示字體。獨立版先載入青嶼灣。

## Phase 00 · 基準架構

Metropolis.Benchmarks 的 Core 只使用 .NET Standard 2.1 能力。Scenario 產生固定輸入，Kernel 透過泛型 struct 讀取資料，Oracle 獨立產生期望值。Measurement 驅動 ITrial，將初始化、首次執行、暖機、取樣和驗證分開。tools/Bench 直接編譯相同原始碼供 Linux 執行。

UnityTrial 管理原生緩衝與隔離 World，作業每次完成後才讀取結果。A 至 D 共用唯讀 NativeArray<Sample>，每筆輸出具有單一寫入者。E 用 Entry.Index 對應唯讀資料，依 chunk 更新 Entry.Result，不假設查詢順序。所有權限由 World、query 及 NativeArray 各自管理，建構失敗和正常結束皆走 Dispose。B、D、E 在實際計算中透過 BurstDiscard 偵測 managed fallback，遇到 fallback 產生 NaN 使校驗失敗。

MonitorPanel 於場景啟動時讀取 UI Toolkit 文件，切換情境時才更新內容。BenchmarkSetup 僅在 Editor 執行。測量期間會同步阻塞 UI，避免混入逐幀更新。這個執行器不負責遊戲時鐘或渲染效能測試。

## Phase 02 · 道路資料與渲染

- RoadPath 共用中心線和累積長度表，直線與二次貝茲曲線每段最長約 2 m。RoadNetwork 依寬度、地形、相交、預算驗證草稿。成功時複製路徑，依交點排序分割為 RoadEdge，同高端點共用 RoadNode。分段拆除、替換沿原本取樣點切割。每筆編輯保存索引、前後路徑和實收費用。成功的新編輯才會清除重做堆疊。
- RoadTool 處理世界座標點選、吸附、取消及建造。RoadGeometry 產生地形取樣的鋪面、標線、人行道、植栽與輔助幾何。完工網格以繪製起點歸入 256 m 區塊，預覽網格獨立。RoadNetwork 快取交點里程，編輯前後沿二度節點追蹤受影響的連續路段，避免遺漏遠端起點。節點依公尺網格索引，鄰接仍依路徑順序重組。
- RegionMap 保留天然高程供合法性檢查，由目前的路段重算局部地基及路肩。Landscape 僅更新相交的 512 m 地塊與樹木。路口收邊依各出口切線銜接，鋪面裁至接合線，三岔以上才繪斑馬線。
- RoadRibbon 沿同高、同類且只接兩段路的節點串接繪製截面。以端點方向決定正反取樣，封閉環路另接首尾。標線與植栽跨段排列，真正的路口仍分開繪製。原始 RoadPath、路網、費用和復原紀錄不受繪製順序影響。
- RoadReview 僅在指定啟動參數後使用獨立場景的工具，逐幀驗證路網狀態並儲存本機 PNG。測試期間暫停時鐘與一般建造指令。離開場景釋放網格、材質與畫面紋理。

## Phase 03 · 交通模擬

- TrafficRoutes 在 RoadNetwork.Revision 改變時以每段兩條有向邊建立索引。Dijkstra 使用路段長度除以速限作為通行時間，重用二元堆與前驅陣列。每個連通分量只允許位於 X 或 Z = ±1024 m 的單邊節點作為入口。輪流選擇有可達目的地的路網和入口，多入口時前往另一個邊界路端，單入口時前往可達的市內路端。沒有入口或目的地時停發。無法到達或沒有車距時不派車。
- TrafficSimulation 訂閱 TickScheduler.EveryTick。車輛使用固定槽位與連續路徑緩衝區，依路段串接前後車，車心沿路保留 6 m 間隔。同型、近共線且只接兩段的節點不預留路口空間，沿行程前視煞車距離內的連續路段，越過接縫保留當步剩餘位移。真正路口先比較可進入下一段的請求，等待最久者先行，同步抵達時依槽位順序決定。以三次貝茲曲線銜接進出口。極短路段的停等區受路長限制。
- VehicleModels 在第一次使用時快取九組配色的中遠景網格。距離小於 145 m 切入中景，回到 170 m 以上才切回遠景。小於 90 m 使用 BlenderFleet，回到 105 m 以上才切回中景。車型由模擬槽位決定，不改變派車、車距或路口規則。
- BlenderFleet 載入四款車的靜態網格，依車色和煞車狀態分組，於 LateUpdate 提交實例。不支援實例化時逐車提交。TrafficMesh 將中遠景與所有貼地陰影合併成單一動態網格，依時鐘餘數插值，使用已整地的地面高度與道路相對高度。退出時解除事件並銷毀網格與材質。編輯後重建資料並清空在途車，暫停時也會同步。
