# 已知限制

- 雲端為 Debian 13 x64，無 Unity Hub、Editor、授權、Mac Build Support、Apple 工具鏈或 M4 實機。官方 packages.unity.com 兩次查詢皆遭 403。草稿加入該站與 download.packages.unity.com，尚未套用。無法據此確認下載或相容性。
- 一般 Benchmark 在 M4 成功編譯及執行。首輪 Editor 診斷未錄到工作標記，獨立 Edit Mode 重疊檢查已通過。Player 長測的 RSS 增量複測時降至 15.41 MiB。Profiler 標記名稱和執行緒名稱可能隨版本或設定不同。獨立檢查只確認加入記錄的批次，無法重建原始 Profiler 時段。釋放檢查限於本次測試及觀測期間。
- 3 秒測試不足以說明無風扇 M4 的熱穩定性。Job 排程、工作執行時間與編譯成本仍須由 Profiler 釐清。同步量測期間 Unity 面板會暫停刷新。CLI 的零配置觀察不涵蓋暖機、報表、其他執行緒或 Native Memory。
- Mac 已有不同的 Editor 及 Player 輸出路徑。請見[驗收指引](PHASE00_CHECKS.md)。
- Phase 01 已收到獨立版、編輯器中英畫面及觸控板體驗回饋，Retina 與介面比例仍待分項確認。部分第三方驅動若只回報一般滾輪事件，會被識別為縮放。介面縮放以完整顯示面板為上限，狹小視窗可能達不到要求的百分比。設定限本次執行。島嶼外圍是背景，僅中央區域可定位。海岸交界處網格頂點會抬至水面，數值顯示採原始地形高度。
- 2026-12-19，測試後進入播放時出現 Persistent 配置提示，共 13 筆。未提供配置堆疊，尚不清楚來源及是否持續增長。另有 PanelSettings 的主題警告，已改用預先指定主題的範本，待 Mac 驗證。[複驗流程](phases/01.md#複驗流程)
