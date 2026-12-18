# UI Toolkit 架構

WorldSession 在啟用時建立 PanelSettings、套用 Runtime.tss 並掛載 UIDocument。AtlasHud 複製 World.uxml、載入 Theme.uss、快取按鈕與標籤。字體按名稱延遲載入，展示頁首次開啟時建立樣本。

按鈕名稱對應指令。AtlasHud 接收 UI Toolkit 指標事件，WorldSession 接收時間、選取、視角與面板指令。只有最底層 surface 接受地圖拖曳與點選。指標捕捉在放開、失焦或開啟對話框時取消。小地圖使用正北朝上的歸一化座標，反轉介面的 Y 軸對應世界 Z。

畫面尺寸改變時依 960 × 620 邏輯範圍限制面板比例。寬度不足 1152 時收起下方提示。效能文字最多每秒刷新四次。新增控制項時同時更新雙語文字、命令路由與 WorldAssetsTests。
