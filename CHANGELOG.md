# 變更紀錄

## Phase 02 · 道路建造（開發中）

- 新增 Roads 場景、直線與貝茲曲線、同高路口、費用與復原，保留原有世界場景。
- 新增雙排 HUD、原創縮圖、道路剖面、一秒懸停說明及 Sprite 替換欄位。
- 新增道路測試、[Mac 自動截圖及驗收程序](docs/phases/02.md)，啟用 Unity 內建截圖及圖像轉換模組。

## Phase 01 · 有條件通過

- 2026-12-19，M4 Edit Mode 通過 28/28。更新[最終驗收報告](docs/phases/Phase01-acceptance.pdf)與 13 筆 Persistent 配置的追查方式。
- 改用已綁定主題的 WorldPanel 範本，擴充既有 HUD 測試，檢查主題參照、縮放模式與副本是否獨立。使用者確認更新後主題警告與 Leak Detected 提示均已消失，長時間記憶體趨勢仍列入追蹤。
- Mac 觸控板改為雙指滑動平移、張開放大與捏合縮小，保留滑鼠滾輪與拖曳。同步更新繁英操作提示和測試。
- 新增青嶼灣與字體展示場景、Mac 建置選單、30 Hz 固定時鐘、分頻與不規則輸入測試。
- 新增地形、森林、水面、等高線、相機與地點檢視。加入 Input System 1.11.2，保留舊版輸入相容性。
- 加入繁英 HUD、字重、調整介面與效能面板，文件見 [Phase 01](docs/phases/01.md)。

## Phase 00 · 有條件通過

- M4 技術驗收 10/10，雙語及 Retina 視覺審查待補。[最終報告](docs/phases/Phase00-acceptance.pdf)

- 建立 Unity 6 專案初始設定、五種測試模式、UI Toolkit 監控與 Editor 場景生成工具。
- 加入共用 C# 工作負載、獨立數值參考、雲端 CLI、CSV、JSON 與可切換的離線結果比較。
- 記錄首次雲端量測及選配壓力測試，保留 Unity 和 Apple Silicon 驗收缺口。
