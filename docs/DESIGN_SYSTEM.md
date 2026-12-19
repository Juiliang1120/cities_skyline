# Phase 01 介面設計

以 [Theme.uss](../Assets/Resources/Atlas/Theme.uss) 的 `#world` 為作用域。深色面板讓地形保持可見。主文字 #F2F5F7，說明 #B7C6D1，選中 #8ACAE4 配深色文字。警告 #E6B96A、錯誤 #E47777，狀態同時用文字說明。

`.panel` 提供背景、1 px 邊框及 6 px 圓角，`.row` 與 `.grow` 管理方向和剩餘空間。間隔 4、8、16 px。一般按鈕高 36 px，圖示鍵寬 40 px。懸停、按下、選中與停用分別改變色彩或透明度。減少動態效果會取消 100 ms 過渡。圖標和暫停鍵共用 32 × 24 的線段座標及 3 px 筆畫。

介面內容見 [UXML](../Assets/Resources/Atlas/World.uxml)。擴充元件時沿用樣式和[字體分級](TYPOGRAPHY.md)，在兩種語言及最低可用尺寸核對文字。

## Phase 02 · 道路工作列

[RoadTheme.uss](../Assets/Resources/Atlas/RoadTheme.uss) 限定道路場景的樣式。1080p 下，上排城鎮與工具高 40 px，下排狀態高 30 px。底色使用 RGB 14、20、28，兩排不透明度分別為 54% 與 63%。道路啟用時加上 56 px 子選單。選取狀態只增加 19% 白色背景，無底線或徽章。窄視窗收起分類文字和季節。

按鈕文字 11 至 13 px。一般英文字體 Overpass，變動數字 Overpass Mono，繁中使用完整的 Noto Sans TC 500。辦公區色標為紫色。游標顯示長度和錯誤文字，控制點、輔助線與無效紅色鋪面均由世界網格呈現。
