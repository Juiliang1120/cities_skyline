# 介面效能驗證

P 面板的 FPS 與平均幀時間取自最近至少 250 ms 的 Update 間隔。P95 與 P99 使用最近最多 200 幀的最近秩。Clock 是同一區間內 Advance 含排程呼叫的累計經過時間除以實際步數，無步數時顯示雙橫線。Backlog 計完整待處理步數。Unity 記憶體使用 GetTotalAllocatedMemoryLong，不代表程序 RSS。此面板未量測 GPU 時間。

M4 測試請固定解析度、語言、倍率與視角，分開記錄 Editor 和 Player。暖機後分別觀察 H 隱藏、一般 HUD、P 診斷開啟及字體展示。用 Profiler 比對 UI Toolkit 更新、GC.Alloc、記憶體、CPU 與 GPU 時間。比較 1× 及 8× 時的積欠步數和恢復情形。記下 VSync 與是否連接 Profiler。字串更新可能有配置，時鐘的 0 B 量測只涵蓋核心。
