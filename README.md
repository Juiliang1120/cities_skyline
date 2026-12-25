# Project Metropolis

原創城市模擬專案。Phase 02 道路建造有條件通過，目前開發 Phase 03 交通模擬。請先讀[開發規範](AGENTS.md)與[專案狀態](docs/PROJECT_STATUS.md)。

## 各階段驗收報告

| 驗收報告 | 驗收日期 | 結果 | 詳細紀錄 |
|---|---|---|---|
| [Phase 00 最終驗收報告 PDF](docs/phases/Phase00-acceptance.pdf) | 2026-12-18 | 有條件通過，技術測試 10/10，視覺審查待補 | [環境與效能基準](docs/phases/00.md) |
| [Phase 01 最終驗收報告 PDF](docs/phases/Phase01-acceptance.pdf) | 2026-12-19 | 有條件通過。Edit Mode 28/28，複驗未再出現兩則訊息，持續追蹤記憶體 | [實機紀錄與複驗結果](docs/phases/01.md#複驗結果) |
| [Phase 02 最終驗收報告 PDF](docs/phases/Phase02-acceptance.pdf) | 2026-12-20 | 有條件通過。Edit Mode 77/77，Mac 版 11 張畫面與分段拆除流程已確認 | [道路驗收結果](docs/phases/02.md#驗收結果) |

## Phase 03 · 交通模擬（開發中）

**Metropolis → Phase 03 → Build Mac Traffic** 將青嶼灣、臺北・淡水河、臺北・基隆河大彎包在同一個 `Builds/macOS/MetropolisTraffic.app`。點左下角地名或「設定 → 切換地圖」，再選地形縮圖。切回時會接續本次遊戲的進度，退出 App 後會重置。[地圖操作、2025 年圖資與淡水河離線預覽](docs/TAIPEI.md)

**[自動跨河橋與地景](docs/phases/03.md#自動跨河橋與地景)**　選任一道路，從陸地拉到對岸即可預覽橋長與總價。橋段按一般道路的 3 倍計價。[臺北離線預覽](docs/screenshots/phase03-bridge-river.jpg) · [青嶼灣離線預覽](docs/screenshots/phase03-bridge-jade.jpg)

[Blender 車款預覽](docs/screenshots/phase03-blender.png) · [跨段停等預覽](docs/screenshots/phase03-queue-seam.png) · [可編輯原檔與匯出說明](ArtSource/README.md)。兩張預覽均為 Blender 離線渲染。

1. 在 Unity 停止播放，選 **Metropolis → Phase 03 → Open Traffic**，按 Play。鏡頭從東側入口開始，按重設視角可回到市區路口。測試車只從連到地圖邊界的路端駛入。原本的 Roads 場景仍從空白路網開始。
2. 開啟「吸附」，從陸地垂直鋪到邊界虛線。點底部「交通」可切換測試車流，查看入口、在途車輛、均速、排隊和抵達數。「停發」會讓車輛跑完現有行程。成功編輯道路後會重新開始測試車流。
3. **Metropolis → Phase 03 → Build and Review Mac** 會建置並啟動獨立版，拍攝原有六張交通畫面，接著拍攝選單、淡水河、基隆河大彎和返回青嶼灣的畫面。詳見[試玩、量測與實機驗收](docs/phases/03.md)。

## Phase 02 · 青嶼灣道路建造

1. 用 Unity 6.0（6000.0.85f2）開啟專案，停止播放後選 **Metropolis → Phase 02 → Open Roads**，再按 **▶ Play**。場景為 `Assets/Metropolis/Scenes/Roads.unity`。
2. 點底部「道路」，在東岸空地試鋪直路，依序點起點和終點。曲線需在兩點間多點一次控制點。懸停縮圖一秒看詳細資料。預設從終點接續鋪路，按 Esc 結束接續。用「升級」替換單段，「拆除」移除單段。左下兩個彎箭頭依序為復原、重做。關閉工具後點道路查看該段資訊。
3. **Metropolis → Phase 02 → Build and Review Mac** 會建置並啟動 `Builds/macOS/MetropolisRoads.app`，拍攝十一張遊戲畫面。操作、輸出位置和 EditMode 測試見[道路驗收流程](docs/phases/02.md)。第八至十一張涵蓋四種道路接縫、路段詳情、升級預覽與完工結果，另可查看離線網格對照圖（[續接](docs/screenshots/phase02-seams.png)｜[轉角](docs/screenshots/phase02-turns.png)）。

## Phase 01 · 青嶼灣

1. 先儲存變更並關閉 Unity。GitHub Desktop 選 `cities_skyline` 的 `main`，按 **Fetch origin → Pull origin**。從同一個資料夾用 Unity 6.0（6000.0.85f2）開啟。首次解析 Input System 若要求啟用並重開 Editor，選 Yes。
2. 在 Mac 螢幕頂端選 **Metropolis → Phase 01 → Open World**，或雙擊 `Assets/Metropolis/Scenes/JadeInlet.unity`。確認左側是 JadeInlet，按 **▶ Play**，切到 **Game**。攝影機與地形在播放時才建立。不需再按 Prepare Benchmark。
3. 點一下 Game 取得焦點，游標放在地形上。Mac 觸控板**雙指滑動平移、張開放大、捏合縮小**，Option 拖曳旋轉。滑鼠可左鍵拖曳平移、滾輪縮放。點地面或水面再按 F 定位，空白鍵暫停，P 看效能，T 看字體，R 重設視角。切換場景前先停止播放。
4. **Window → General → Test Runner → EditMode** 可執行 **Run All**。用 **Export Results** 匯出 XML。Phase 01 驗收時共 28 項，Phase 02 本次通過 77/77 項。
5. 獨立版請選 **Metropolis → Phase 01 → Build Mac World**，輸出到 `Builds/macOS/MetropolisWorld.app`。詳見[完整操作、測試紀錄與追蹤項目](docs/phases/01.md)。

## Linux 雲端

在 /workspace/cities_skyline 執行下列命令。雲端設定使用工作區內的 .NET SDK 8.0.428，無需常駐服務。

```bash
DOTNET_TieredCompilation=0 /workspace/.dotnet/dotnet run -c Release --project tools/Foundation
bash tools/cloud.sh test
bash tools/cloud.sh run runs/verification
bash tools/cloud.sh test --stress
bash tools/cloud.sh run runs/stress --stress
```

其他已安裝 .NET 8 SDK 的電腦可從根目錄執行 `dotnet build tools/Bench -c Release`，再以 `dotnet tools/Bench/bin/Release/net8.0/Bench.dll test` 或 `run runs/local` 執行。比較時請設定 DOTNET_TieredCompilation=0。指定新輸出目錄避免覆蓋既有量測。

[離線報表](results/dashboard.html) 讀取內嵌結果並依相對路徑載入 Assets 字體。用一般瀏覽器從專案內開啟。若檔案網址受管理政策限制，請看 [桌面截圖](docs/screenshots/cloud-1280.png)。`python3 tools/report.py` 會驗證 results 與 results/stress 的 CSV 和 JSON 並重建 HTML。

## Phase 00 · M4 上的 Unity 驗收程序

已完成兩輪長測的 M4 只需執行一次 [Edit Mode 十項驗收](docs/PHASE00_CHECKS.md#edit-mode)，匯出 XML。

首次完成一般 85 筆測試後，可在停止播放時執行以下兩項。詳見[排程、資源釋放及長時間穩定性](docs/PHASE00_CHECKS.md)。

- Metropolis → Run Editor Checks 自動錄製 Worker 排程及反覆釋放測試，產生 `editor-checks.json`。
- Metropolis → Run Mac Soak (15 min) 建置並啟動 `Builds/macOS/MetropolisSoak.app`，產生 `player-soak.json`。

### 首次匯入與一般基準

1. 透過 [Unity Hub](https://unity.com/download) 與 [版本封存](https://unity.com/releases/editor/archive) 安裝 Apple Silicon 版 6000.0.85f2、對應 Mac Build Support（使用 IL2CPP 時包含其模組）並啟用合法授權。從 App Store 安裝 Xcode，啟動完成元件安裝，用 `xcodebuild -version`、`xcrun --find clang`、`uname -m` 確認工具及 arm64。Instruments 和 Metal Debugger 隨 Xcode 提供。
2. 用 Hub 開啟本專案根目錄。等待 Unity Package Manager 完成解析，檢查 Console、相依版本及產生的 Packages/packages-lock.json。若解析失敗保留錯誤，勿自行升版。確認 Burst Compilation 開啟，啟用 Jobs 安全檢查及 Native Leak Detection。
3. 在 Test Runner 執行 EditMode 的 Metropolis.Tests，五種模式的比對加上三項診斷與兩項 Worker 重疊測試，預期十項均通過。用 Burst Inspector 查 Serial、ParallelBurst、Chunks 的編譯輸出，並用 Profiler Timeline 檢查工作執行緒、同步、配置和編譯事件。另做關閉 Burst 的負向檢查，B、D、E 應回報失敗，再開回 Burst。
4. 在 Build Profiles 選擇 macOS、Apple Silicon。先停止播放（暫停仍屬播放模式），執行 Metropolis → Prepare Benchmark。若提示儲存 Untitled，請選擇尚未使用的檔名，例如 `Assets/Starter.unity`。取消存檔會中止準備或建置。此步驟會產生 Assets/Phase00 下的 URP、Panel 和 Benchmark.unity，設定 Metal。檢查 Graphics 與 Quality 的管線和實際架構。準備完成會回到原本的場景。請在 Project 雙擊 `Assets/Phase00/Benchmark.unity`，確認 Hierarchy 顯示 Benchmark 後再按 Play。每次執行均在畫面所示的 Application.persistentDataPath/Benchmarks 子目錄輸出兩個檔案。確認完成 85 筆且 Console 無錯誤。
5. 停止播放後，執行 Metropolis → Build Mac Benchmark。用 `file Builds/macOS/Metropolis.app/Contents/MacOS/*` 及 `lipo -archs` 檢查主執行檔為 arm64，再在 M4 原生啟動並確認 Metal、記憶體、功耗、長時間熱壓力及介面。分開保存 Editor 與非 Development Player 結果。對每一份完整匯出執行 `python3 tools/compare.py 路徑/baseline.json > comparison.csv`。完成後審查 Unity 產生的設定、鎖檔及 .meta，另建本機 checkpoint。

詳見 [測試定義](docs/BENCHMARKS.md)、[限制](docs/KNOWN_ISSUES.md) 和 [架構](docs/ARCHITECTURE.md)。
