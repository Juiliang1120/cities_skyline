# Phase 03 車輛原始模型

用 Blender 4.3.2 開啟 [Fleet.blend](Fleet.blend)。四組原創模型共用同一個棚拍場景。各車的集合與根物件分別為 Sedan、Hatch、Crossover、Taxi。車頭朝區域 +Y，Z 朝上，單位為公尺。車身、燈具、輪胎、車窗及車頂配件可分別調整。這一版以外觀為主，沒有內裝、車門動畫或獨立車輪轉動。

- 編輯時保留四個根物件，新增零件須掛在對應車款下。車隊匯出時排除攝影機、棚燈與地板。車長上限 4.2 m，含後視鏡的半寬上限 1.1 m。
- 選用既有材質，顏色取自 Principled BSDF 的 Base Color。材質自訂屬性 surface 的 0 至 5 依序代表一般表面、車漆、玻璃、金屬、煞車燈及頭燈。Unity 依模擬槽位替換車漆，依速度切換煞車燈。棚拍光源和材質節點不會匯入遊戲。
- 儲存修改後，在專案根目錄執行下列指令匯出。遊戲讀取已匯出的網格，執行遊戲無須安裝 Blender。

~~~sh
/Applications/Blender.app/Contents/MacOS/Blender -b ArtSource/Fleet.blend --python-exit-code 1 -P tools/export_fleet.py
~~~

輸出至 Assets/Resources/Atlas/Fleet.bytes。檔頭 FLT1，依上列四車順序記錄頂點數及索引數（各 32 位元），接著是位置、法線（各三個 float32）、RGBA 四個位元組與 16 位元三角形索引，皆採小端序。A 為表面代碼。每車最多 65,535 個頂點。重新匯入 Unity 後執行 BlenderBodiesFitTheReservedTrafficEnvelope。

[建模腳本](../tools/build_fleet.py) 僅供從零生成初版。**它會覆寫 Fleet.blend**，手動調整後只需使用匯出腳本。
