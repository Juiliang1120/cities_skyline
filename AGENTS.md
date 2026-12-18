# Project Metropolis 開發規範

每次開始先讀本檔、docs/PROJECT_STATUS.md 和任務相關文件，接著檢查 git status。沿用現有專案及使用者變更。程式、識別名稱及 commit message 使用英文，說明與報告使用繁體中文。

原創大型 3D 城市模擬以正確性、可靠性、長時間穩定和可維護性為優先。首要平台為 16 GB Apple M4 MacBook Air，原生 macOS ARM64、Metal、Retina。使用 Unity 6、C#、Burst、Jobs、Entities、Collections、Mathematics、URP 和 UI Toolkit。版本見 Packages/manifest.json。SUMO 僅供交通研究。

- 固定步長模擬與渲染分離，採連續資料、批次作業、明確的 NativeContainer 生命週期。勿為每個實體建立 GameObject。UI 透過事件與指令溝通。
- 熱迴圈以零 managed allocation 為目標。先驗證輸出，再量測暖機後的分位數、排程、同步及記憶體。區分雲端、Editor、Player、CPU 和渲染，不虛構加速或幀率。
- 使用 UXML、USS、低飽和深色介面、4 或 8 px 間距及雙語適配。英文與數字 Overpass，繁體中文 Noto Sans TC，診斷資料 Overpass Mono。保留本機字體授權。實機截圖審查後再做視覺驗收。
- 雲端執行 bash tools/cloud.sh test 及 bash tools/cloud.sh run runs/verification。Unity 依 README 執行 Edit Mode Tests、獨立 Benchmark 與 Player 測試。保留錯誤和未驗證項目。
- 一次僅開發已批准階段。先檢查、設計、界定範圍與驗收，再開發、功能與回歸測試、效能量測、視覺審查、更新文件、建立本機 Git checkpoint、提交報告並等待明確批准。未通過者繼續本階段。
- 每個階段結束時，依 Phase 00 的格式製作繁體中文最終驗收報告，將 PDF 存入 `docs/phases/PhaseNN-acceptance.pdf`（NN 為兩位數階段編號）。在根目錄 `README.md` 的「各階段驗收報告」表格依序追加該階段的 PDF 相對連結、驗收日期、實際結果及詳細紀錄，保留歷次階段。提交前確認連結可開啟，將報告與索引一併納入版本控制。
- 禁止直接複製既有遊戲、使用授權不明素材、假資料、降低驗收門檻或跳過測試。重大架構或技術棧改動、系統安裝、付費、永久性操作、遠端推送與階段切換均需事前批准。保留 .meta，勿提交 Library、Temp 等產物。
- 交付給使用者的 Mac 執行檔一律集中在專案根目錄下的 `Builds/macOS/`。保留完整 .app 套件，勿拆出內部二進位檔。
