# 已知限制

- 雲端為 Debian 13 x64，無 Unity Hub、Editor、授權、Mac Build Support、Apple 工具鏈或 M4 實機。官方 packages.unity.com 兩次查詢皆遭 403。草稿加入該站與 download.packages.unity.com，尚未套用。無法據此確認下載或相容性。
- Unity 資產與場景需首次匯入及執行 Prepare。未確認 API 編譯、ARM64 參數、URP 資源、字型匯入、UI 樣式、Profiler 數值或原生容器生命週期。需實機排查安全檢查、資料競爭、洩漏及 IL2CPP 對 Process 指標的支援。
- 3 秒測試不足以說明無風扇 M4 的熱穩定性。Job 排程、工作執行時間與編譯成本仍須由 Profiler 釐清。同步量測期間 Unity 面板會暫停刷新。CLI 的零配置觀察不涵蓋暖機、報表、其他執行緒或 Native Memory。
- 初始遠端沒有任何 ref。未推送前，僅從遠端重新 clone 無法取得本機 checkpoint。發佈雲端環境與 Git 推送為不同操作。
