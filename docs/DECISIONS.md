# 架構決策

1. Linux 缺少 Unity 與 Apple Silicon。保留 Unity 技術棧並讓 .NET CLI 共用 C# 核心，取得可重現的數值測試。避免以其他引擎或 Task.Run 代替 Burst 與 Jobs。代價是 CLR 數據不能當作 Unity 基準。
2. 相同 NativeArray 讓 A–D 的輸入布局一致。E 保留輸入陣列並把索引、輸出存入 ECS，便於校驗實體映射。代價是無法由 E 推論完整 ECS 城市的資料布局收益。
3. 固定直接套件版本。Unity Hub 對原版 6000.0.62f1 提示套件簽章誤判風險，因此改用同系列的 [6000.0.85f2](https://github.com/Unity-Technologies/UnityCsReference/tree/6000.0.85f2)，保留簽章驗證。仍需在 Mac 上確認套件可正常匯入。[Graphics 6000.0 分支](https://github.com/Unity-Technologies/Graphics/blob/6000.0/staging/Packages/com.unity.render-pipelines.universal/package.json) 宣告 URP 17.0.4。[Entities 1.3.15](https://github.com/needle-mirror/com.unity.entities/blob/1.3.15/package.json) 與 [Collections 2.5.7](https://github.com/needle-mirror/com.unity.collections/blob/2.5.7/package.json) 鏡像宣告 Burst 1.8.19、Mathematics 1.3.2，Collections 宣告 Test Framework 1.4.6。僅比對中繼資料，實際相容性仍待 UPM 解析。保留首次正式解析產生 lockfile 的步驟。
4. 字體取自 Google Fonts 的 [Overpass](https://github.com/google/fonts/tree/main/ofl/overpass)、[Overpass Mono](https://github.com/google/fonts/tree/main/ofl/overpassmono) 與 [Noto Sans TC](https://github.com/google/fonts/tree/main/ofl/notosanstc)。以 fontTools 將可變字體固定在 wght 500，隨附各自 SIL OFL 1.1 原文於 Assets/Resources/Fonts。避免執行期依賴 CDN。待 Unity 核對字形與 fallback。

5. Phase 01 使用 Input System 1.11.2，沿用原專案 Player 設定。啟用新後端時讀取 Keyboard.current，尚未切換的環境仍可用舊鍵盤後端。指標事件統一由 UI Toolkit 分派。
6. 地形全圖常駐，使用 CPU 一次生成與分塊剔除。保留可重建的高度陣列，網格上傳後釋放 CPU 網格副本。本階段未測大地圖串流或動態地形成本。
