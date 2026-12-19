# UI Toolkit 架構

WorldSession 在啟用時複製已連結 Runtime.tss 的 Atlas/WorldPanel，再掛載 UIDocument。Unity 會在 PanelSettings.OnEnable 檢查主題，因此在載入前就要序列化主題參照。每次執行只調整場景副本的比例，退出時銷毀副本。AtlasHud 複製 World.uxml、載入 Theme.uss、快取按鈕與標籤。字體按名稱延遲載入，展示頁首次開啟時建立樣本。

按鈕名稱對應指令。AtlasHud 接收 UI Toolkit 指標事件，WorldSession 接收時間、選取、視角與面板指令。只有最底層 surface 接受地圖拖曳與點選。指標捕捉在放開、失焦或開啟對話框時取消。小地圖使用正北朝上的歸一化座標，反轉介面的 Y 軸對應世界 Z。

畫面尺寸改變時依 960 × 620 邏輯範圍限制面板比例。寬度不足 1152 時收起下方提示。效能文字最多每秒刷新四次。新增控制項時同時更新雙語文字、命令路由與 WorldAssetsTests。

## macOS 手勢

MacGestures 在場景啟用時透過 C# 呼叫 AppKit 的 NSEvent 本機監看 API，僅觀察目前程式的 ScrollWheel 與 Magnify。原事件照常傳遞。只在停用監看時使用 UI Toolkit 的滾輪縮放，以免套用兩次。退出場景或 Editor 刷新組件前移除監看。無需另外安裝套件。

MapGestures 匯總每幀輸入。精細且帶手勢階段或慣性階段的捲動轉為雙軸平移，無階段的滾輪用於縮放。放大手勢優先於同幀的慣性。AtlasHud 每幀取出並清空輸入，確認視窗焦點與面板命中，再交由 SurveyCamera 依目前方向、俯角和視距換算位移。縮放以視距變化量調整中心，避免抵達視距上下限後繼續漂移。

## Phase 02 · 道路工具

Roads 場景透過 WorldSession 的 construction 欄位啟用 RoadTool。AtlasHud 保留既有地圖表面與設定，在註冊事件前替換底座，載入 [RoadDock.uxml](../Assets/Resources/Atlas/RoadDock.uxml) 和 RoadTheme。按鈕指令傳給 RoadTool，網路版本改變時刷新餘額和總長。滑入道路縮圖後依真實時間等待一秒顯示剖面，滑出、切換工具、開啟設定或視窗失焦時收起。

在 Roads 根物件的 World Session → Road Art 可指派 Sprite。road0 至 road3 依序對應巷道、雙向二車道、四車道、林蔭大道，section0 至 section3 對應橫剖面。空欄由 Resources/RoadIcons 的原創圖示或按鈕文字補足。
