using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ClaudeUsageWidget
{
    internal partial class UsageScanner
    {
        private void ScanGeminiCliDirs(DateTime cutoffUtc)
        {
            List<string> roots = null;
            try { if (GeminiCliRoots != null) roots = GeminiCliRoots(); } catch (Exception ex) { Log.Write("gemcli.roots", ex); }
            if (roots == null) return;
            foreach (string root in roots)
            {
                try
                {
                    if (!Directory.Exists(root)) continue;
                    foreach (string f in SafeEnumerateFiles(root, "session-*.json"))
                        ScanWholeJsonFile(f, cutoffUtc, IngestGeminiCliJson);
                }
                catch (Exception ex) { Log.Write("gemcli.enum", ex); }
            }
        }

        private void ScanOpenCodeDirs(DateTime cutoffUtc)
        {
            List<string> dirs = null;
            try { if (OpenCodeDirs != null) dirs = OpenCodeDirs(); } catch (Exception ex) { Log.Write("opencode.dirs", ex); }
            if (dirs == null) return;
            foreach (string dir in dirs)
            {
                try
                {
                    if (!Directory.Exists(dir)) continue;
                    string msgDir = Path.Combine(dir, Path.Combine("storage", "message"));
                    if (Directory.Exists(msgDir))
                    {
                        foreach (string f in SafeEnumerateFiles(msgDir, "*.json"))
                            ScanWholeJsonFile(f, cutoffUtc, IngestOpenCodeJson);
                    }
                    string dbPath = Path.Combine(dir, "opencode.db");
                    if (File.Exists(dbPath))
                        ScanOpenCodeSqlite(dbPath, cutoffUtc);
                }
                catch (Exception ex) { Log.Write("opencode.enum", ex); }
            }
        }

        private static bool TryParseTimestampFlexible(Dictionary<string, object> obj, DateTime fallbackLocal, out DateTime local)
        {
            bool dummy;
            return TryParseTimestampFlexible(obj, fallbackLocal, out local, out dummy);
        }

        private static bool TryParseTimestampFlexible(Dictionary<string, object> obj, DateTime fallbackLocal, out DateTime local, out bool fromObj)
        {
            local = fallbackLocal;
            fromObj = false;
            if (obj == null) return fallbackLocal != DateTime.MinValue;
            string[] sk = { "timestamp", "created_at", "creationDate", "time" };
            for (int i = 0; i < sk.Length; i++)
            {
                string raw = J.Str(obj, sk[i]);
                DateTime dt;
                if (!string.IsNullOrEmpty(raw) && DateTime.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out dt))
                {
                    local = DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime();
                    fromObj = true;
                    return true;
                }
            }
            string[] nk = { "ts", "timestamp", "creationDate", "created" };
            for (int i = 0; i < nk.Length; i++)
            {
                double num = J.Num(obj, nk[i]);
                if (!double.IsNaN(num) && num > 1000000000)
                {
                    local = Fmt.FromUnix(num > 1e11 ? num / 1000.0 : num);
                    fromObj = true;
                    return true;
                }
            }
            return fallbackLocal != DateTime.MinValue;
        }

        private void ScanClineDirs(DateTime cutoffUtc)
        {
            List<string> roots = null;
            try { if (ClineRoots != null) roots = ClineRoots(); } catch (Exception ex) { Log.Write("cline.roots", ex); }
            if (roots == null) return;
            foreach (string root in roots)
            {
                try
                {
                    if (!Directory.Exists(root)) continue;
                    foreach (string f in SafeEnumerateFiles(root, "ui_messages.json"))
                        ScanWholeJsonFile(f, cutoffUtc, IngestClineUiMessagesJson);
                }
                catch (Exception ex) { Log.Write("cline.enum", ex); }
            }
        }

        private void IngestClineUiMessagesJson(string json, string filePath)
        {
            System.Collections.IList arr = null;
            try { arr = J.Ser.DeserializeObject(json) as System.Collections.IList; } catch { _skipped++; return; }
            if (arr == null || arr.Count == 0) return;

            string taskId = Path.GetFileName(Path.GetDirectoryName(filePath)) ?? Path.GetFileNameWithoutExtension(filePath);
            string label = filePath.IndexOf("roo-cline", StringComparison.OrdinalIgnoreCase) >= 0 ? "Roo Code" : "Cline";
            DateTime minDate = DateTime.Today.AddDays(-(KeepDays - 1));
            DateTime fileLocal = DateTime.Now;
            try { fileLocal = File.GetLastWriteTime(filePath); } catch { }

            for (int i = 0; i < arr.Count; i++)
            {
                Dictionary<string, object> m = arr[i] as Dictionary<string, object>;
                if (m == null) continue;
                if (!string.Equals(J.Str(m, "say"), "api_req_started", StringComparison.OrdinalIgnoreCase)) continue;
                string rawText = J.Str(m, "text");
                if (string.IsNullOrWhiteSpace(rawText)) continue;
                Dictionary<string, object> meta = null;
                try { meta = J.Parse(rawText); } catch { }
                if (meta == null) continue;

                long inTok = J.Long(meta, "tokensIn");
                long outTok = J.Long(meta, "tokensOut");
                long cWrite = J.Long(meta, "cacheWrites");
                long cRead = J.Long(meta, "cacheReads");
                if (inTok <= 0 && outTok <= 0 && cWrite <= 0 && cRead <= 0) continue;

                DateTime local;
                if (!TryParseTimestampFlexible(m, fileLocal, out local)) continue;
                if (local.Date < minDate) continue;

                string model = J.Str(meta, "model") ?? J.Str(meta, "apiModelId") ?? "claude-sonnet-4-5";
                double explicitCost = J.Num(meta, "cost");
                string dedupKey = "cline|" + taskId + "|" + i;
                Tally cur = BuildUsageTally(inTok, outTok, cRead, cWrite, explicitCost, model);
                Tally emit = null;
                Tally prev;
                if (_mutableTallies.TryGetValue(dedupKey, out prev))
                {
                    long dIn = Math.Max(0, cur.Input - prev.Input);
                    long dOut = Math.Max(0, cur.Output - prev.Output);
                    long dCw5 = Math.Max(0, cur.CacheWrite5m - prev.CacheWrite5m);
                    long dCr = Math.Max(0, cur.CacheRead - prev.CacheRead);
                    double dCost = Math.Max(0, cur.Cost - prev.Cost);
                    double dSav = Math.Max(0, cur.Saved - prev.Saved);
                    if (dIn == 0 && dOut == 0 && dCw5 == 0 && dCr == 0 && dCost == 0) continue;
                    emit = new Tally { Input = dIn, Output = dOut, CacheWrite5m = dCw5, CacheRead = dCr, Cost = dCost, Saved = dSav };
                    _mutableTallies[dedupKey] = cur;
                }
                else
                {
                    if (_seen.ContainsKey(dedupKey)) continue;
                    MarkSeen(dedupKey, local);
                    _mutableTallies[dedupKey] = cur;
                    emit = cur;
                }

                RecordUsage("Cline", _daysCline, _projCline, local, model, label, null, emit, "cline:" + taskId, false);
                RecordRecentToken(local, emit.Total, false);
            }
        }

        private void ScanCopilotDirs(DateTime cutoffUtc)
        {
            List<string> dirs = null;
            try { if (CopilotDirs != null) dirs = CopilotDirs(); } catch (Exception ex) { Log.Write("copilot.dirs", ex); }
            if (dirs == null) return;
            foreach (string dir in dirs)
            {
                try
                {
                    if (!Directory.Exists(dir)) continue;
                    string leaf = Path.GetFileName(dir.TrimEnd('\\', '/'));
                    if (string.Equals(leaf, ".copilot", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (string f in SafeEnumerateFiles(dir, "*.jsonl")) ScanWholeJsonFile(f, cutoffUtc, IngestCopilotFile);
                        foreach (string f in SafeEnumerateFiles(dir, "*.json")) ScanWholeJsonFile(f, cutoffUtc, IngestCopilotFile);
                    }
                    else
                    {
                        foreach (string ws in Directory.GetDirectories(dir))
                        {
                            string csDir = Path.Combine(ws, "chatSessions");
                            if (!Directory.Exists(csDir)) continue;
                            foreach (string f in SafeEnumerateFiles(csDir, "*.json"))
                                ScanWholeJsonFile(f, cutoffUtc, IngestCopilotFile);
                        }
                    }
                }
                catch (Exception ex) { Log.Write("copilot.enum", ex); }
            }
        }

        private static string TryReadVsCodeWorkspaceFolder(string sessionJsonPath)
        {
            try
            {
                string chatDir = Path.GetDirectoryName(sessionJsonPath);
                string wsDir = !string.IsNullOrEmpty(chatDir) ? Path.GetDirectoryName(chatDir) : null;
                if (string.IsNullOrEmpty(wsDir)) return null;
                string wsFile = Path.Combine(wsDir, "workspace.json");
                if (!File.Exists(wsFile)) return null;
                Dictionary<string, object> o = J.Parse(Paths.ReadAllTextShared(wsFile));
                string folderUri = J.Str(o, "folder");
                Uri u;
                if (!string.IsNullOrEmpty(folderUri) && Uri.TryCreate(folderUri, UriKind.Absolute, out u) && u.IsFile)
                    return u.LocalPath;
            }
            catch { }
            return null;
        }

        private void IngestCopilotFile(string content, string filePath)
        {
            if (string.IsNullOrWhiteSpace(content)) return;
            DateTime fileLocal = DateTime.Now;
            try { fileLocal = File.GetLastWriteTime(filePath); } catch { }
            DateTime minDate = DateTime.Today.AddDays(-(KeepDays - 1));
            string trimmed = content.TrimStart();
            if (trimmed.StartsWith("{", StringComparison.Ordinal))
            {
                Dictionary<string, object> root = null;
                try { root = J.Parse(content); } catch { root = null; }
                if (root != null && J.Arr(root, "requests") != null)
                {
                    string sessId = J.Str(root, "sessionId") ?? Path.GetFileNameWithoutExtension(filePath);
                    string cwd = J.Str(root, "cwd") ?? TryReadVsCodeWorkspaceFolder(filePath);
                    string proj = !string.IsNullOrEmpty(cwd) ? ProjectName(cwd) : "GitHub Copilot";
                    System.Collections.IList reqs = J.Arr(root, "requests");
                    DateTime rootDt = fileLocal;
                    TryParseTimestampFlexible(root, fileLocal, out rootDt);
                    for (int i = 0; i < reqs.Count; i++)
                    {
                        Dictionary<string, object> req = reqs[i] as Dictionary<string, object>;
                        if (req == null) continue;
                        Dictionary<string, object> res = J.Obj(req, "result");
                        Dictionary<string, object> u = J.Obj(res, "usage") ?? J.Obj(req, "usage");
                        if (u == null) continue;
                        IngestCopilotUsageDict(u, req, rootDt, minDate, sessId + "|" + (J.Str(req, "requestId") ?? i.ToString(System.Globalization.CultureInfo.InvariantCulture)), proj, cwd, "cp:" + sessId);
                    }
                    return;
                }
            }
            string sidFallback = Path.GetFileNameWithoutExtension(filePath);
            string[] lines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                Dictionary<string, object> d = null;
                try { d = J.Parse(lines[i]); } catch { continue; }
                if (d == null) continue;
                Dictionary<string, object> u = J.Obj(d, "usage") ?? J.Obj(d, "tokens");
                if (u == null) continue;
                string cwd = J.Str(d, "cwd");
                string proj = !string.IsNullOrEmpty(cwd) ? ProjectName(cwd) : "Copilot CLI";
                IngestCopilotUsageDict(u, d, fileLocal, minDate, sidFallback + "|" + i, proj, cwd, "cp:" + sidFallback);
            }
        }

        private void IngestCopilotUsageDict(Dictionary<string, object> u, Dictionary<string, object> meta, DateTime fallbackDt, DateTime minDate, string itemKey, string proj, string cwd, string sessKey)
        {
            long inTok = FirstPositive(u, "promptTokens", "prompt_tokens", "input_tokens", "input");
            long outTok = FirstPositive(u, "completionTokens", "completion_tokens", "output_tokens", "output");
            long cRead = FirstPositive(u, "cachedTokens", "cached_tokens", "cache_read_input_tokens", "cache_read");
            if (inTok <= 0 && outTok <= 0 && cRead <= 0) return;

            DateTime local;
            bool hasOwnTs;
            if (!TryParseTimestampFlexible(meta, fallbackDt, out local, out hasOwnTs)) return;
            if (local.Date < minDate) return;

            string model = J.Str(meta, "modelId") ?? J.Str(meta, "model") ?? "gpt-4.1";
            double cost = J.Num(meta, "cost");
            string dedupKey = hasOwnTs
                ? ("copilot|" + itemKey + "|" + local.Ticks + "|" + inTok + "|" + outTok)
                : ("copilot|" + itemKey + "|" + inTok + "|" + outTok);
            if (_seen.ContainsKey(dedupKey)) return;
            MarkSeen(dedupKey, local);

            long netIn = (cRead > 0 && inTok >= cRead) ? inTok - cRead : inTok;
            Tally t = BuildUsageTally(netIn, outTok, cRead, 0, cost, model);
            RecordUsage("Copilot", _daysCopilot, _projCopilot, local, model, proj, cwd, t, sessKey, false);
            RecordRecentToken(local, t.Total, false);
        }

        private static long FirstPositive(Dictionary<string, object> d, params string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                long v = J.Long(d, keys[i]);
                if (v > 0) return v;
            }
            return 0;
        }

        private void ScanCustomJsonlDirs(DateTime cutoffUtc)
        {
            List<string> dirs = null;
            try { if (CustomJsonlRoots != null) dirs = CustomJsonlRoots(); } catch (Exception ex) { Log.Write("customjsonl.roots", ex); }
            if (dirs == null) return;
            foreach (string dir in dirs)
            {
                try
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (string f in SafeEnumerateFiles(dir, "*.jsonl"))
                        ScanWholeJsonFile(f, cutoffUtc, IngestCustomJsonlFile);
                }
                catch (Exception ex) { Log.Write("customjsonl.enum", ex); }
            }
        }

        private void IngestCustomJsonlFile(string content, string filePath)
        {
            if (string.IsNullOrWhiteSpace(content)) return;
            DateTime fileLocal = DateTime.Now;
            try { fileLocal = File.GetLastWriteTime(filePath); } catch { }
            DateTime minDate = DateTime.Today.AddDays(-(KeepDays - 1));
            string stem = Path.GetFileNameWithoutExtension(filePath);
            string[] lines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                Dictionary<string, object> d = null;
                try { d = J.Parse(lines[i]); } catch { _skipped++; continue; }
                if (d == null) continue;
                Dictionary<string, object> u = J.Obj(d, "usage") ?? J.Obj(d, "tokens") ?? d;
                long inTok = FirstPositive(u, "input_tokens", "prompt_tokens", "input", "tokensIn");
                long outTok = FirstPositive(u, "output_tokens", "completion_tokens", "output", "tokensOut");
                long cRead = FirstPositive(u, "cache_read_input_tokens", "cached_tokens", "cached_input_tokens", "cache_read", "cacheReads");
                long cWrite = FirstPositive(u, "cache_creation_input_tokens", "cache_write", "cacheWrites");
                if (inTok <= 0 && outTok <= 0 && cRead <= 0 && cWrite <= 0) continue;

                DateTime local;
                bool hasOwnTs;
                if (!TryParseTimestampFlexible(d, fileLocal, out local, out hasOwnTs)) continue;
                if (local.Date < minDate) continue;

                string rawProv = J.Str(d, "provider");
                string prov = "Custom";
                if (string.Equals(rawProv, "Claude", StringComparison.OrdinalIgnoreCase)) prov = "Claude";
                else if (string.Equals(rawProv, "Antigravity", StringComparison.OrdinalIgnoreCase)) prov = "Antigravity";
                else if (string.Equals(rawProv, "Codex", StringComparison.OrdinalIgnoreCase)) prov = "Codex";
                else if (string.Equals(rawProv, "Gemini CLI", StringComparison.OrdinalIgnoreCase)) prov = "Gemini CLI";
                else if (string.Equals(rawProv, "OpenCode", StringComparison.OrdinalIgnoreCase)) prov = "OpenCode";
                else if (string.Equals(rawProv, "Cline", StringComparison.OrdinalIgnoreCase)) prov = "Cline";
                else if (string.Equals(rawProv, "Copilot", StringComparison.OrdinalIgnoreCase)) prov = "Copilot";

                string model = J.Str(d, "model") ?? J.Str(d, "modelId") ?? "custom";
                string cwd = J.Str(d, "cwd");
                string proj = J.Str(d, "project") ?? (!string.IsNullOrEmpty(cwd) ? ProjectName(cwd) : stem);
                double cost = J.Num(d, "cost");
                if (double.IsNaN(cost)) cost = J.Num(d, "cost_usd");
                string pathKey = string.IsNullOrEmpty(filePath) ? stem : filePath.Replace('/', '\\').ToLowerInvariant();
                string dedupKey = hasOwnTs
                    ? ("custom|" + pathKey + "|" + i + "|" + local.Ticks + "|" + inTok + "|" + outTok)
                    : ("custom|" + pathKey + "|" + i + "|" + inTok + "|" + outTok);
                if (_seen.ContainsKey(dedupKey)) continue;
                MarkSeen(dedupKey, local);

                Tally t = BuildUsageTally(inTok, outTok, cRead, cWrite, cost, model);
                RecordUsage(prov, DaysMapForProvider(prov), ProjMapForProvider(prov), local, model, proj, cwd, t, "custom:" + pathKey, false);
                RecordRecentToken(local, t.Total, false);
            }
        }

        private void ScanWholeJsonFile(string f, DateTime cutoffUtc, Action<string, string> parser)
        {
            try
            {
                FileInfo fi = new FileInfo(f);
                if (!fi.Exists || fi.LastWriteTimeUtc < cutoffUtc) return;
                CachedFileEntry ce;
                bool hasCached = _diskCache.TryGetValue(f, out ce);
                bool alreadyLoaded = _loadedFiles.Contains(f);
                if (hasCached && ce.Length == fi.Length && ce.LastWriteUtcTicks == fi.LastWriteTimeUtc.Ticks)
                {
                    if (!alreadyLoaded)
                    {
                        ReplayCacheEntry(f, ce);
                        _loadedFiles.Add(f);
                        CacheHitFiles++;
                    }
                    return;
                }
                if (!alreadyLoaded || ce == null)
                {
                    ce = new CachedFileEntry();
                    _diskCache[f] = ce;
                }
                _activeCache = ce;
                try
                {
                    DiskReadFiles++;
                    string content = Paths.ReadAllTextShared(f);
                    parser(content, f);
                }
                finally
                {
                    _activeCache = null;
                }
                _loadedFiles.Add(f);
                ce.Length = fi.Length;
                ce.LastWriteUtcTicks = fi.LastWriteTimeUtc.Ticks;
                _cacheDirty = true;
            }
            catch (Exception ex) { Log.Write("scan.jsonfile", ex); }
        }

        private void IngestGeminiCliJson(string json, string filePath)
        {
            Dictionary<string, object> root = null;
            try { root = J.Parse(json); } catch { _skipped++; return; }
            if (root == null) return;
            System.Collections.IList msgs = J.Arr(root, "messages");
            if (msgs == null || msgs.Count == 0) return;

            string sessId = J.Str(root, "sessionId") ?? Path.GetFileNameWithoutExtension(filePath);
            string rootCwd = J.Str(root, "cwd") ?? J.Str(root, "workspace");
            string defaultProj = !string.IsNullOrEmpty(rootCwd) ? ProjectName(rootCwd) : "Gemini CLI";
            DateTime minDate = DateTime.Today.AddDays(-(KeepDays - 1));

            for (int i = 0; i < msgs.Count; i++)
            {
                Dictionary<string, object> m = msgs[i] as Dictionary<string, object>;
                if (m == null) continue;
                string mType = J.Str(m, "type");
                if (!string.Equals(mType, "gemini", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(mType, "model", StringComparison.OrdinalIgnoreCase)) continue;
                Dictionary<string, object> tok = J.Obj(m, "tokens");
                if (tok == null) continue;

                string model = J.Str(m, "model") ?? J.Str(root, "model") ?? "gemini-2.5-flash";
                string tsRaw = J.Str(m, "timestamp") ?? J.Str(root, "lastUpdated") ?? J.Str(root, "startTime");
                DateTime ts;
                if (tsRaw == null || !DateTime.TryParse(tsRaw, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out ts))
                    continue;
                DateTime local = DateTime.SpecifyKind(ts, DateTimeKind.Utc).ToLocalTime();
                if (local.Date < minDate) continue;

                long rawIn = J.Long(tok, "input");
                long cached = J.Long(tok, "cached");
                long outputTok = J.Long(tok, "output") + J.Long(tok, "thoughts");
                long totalTok = J.Long(tok, "total");
                if (rawIn <= 0 && outputTok <= 0 && cached <= 0) continue;
                long inTok = (totalTok > 0 && rawIn + cached + outputTok > totalTok + 10) ? Math.Max(0, rawIn - cached) : rawIn;

                string msgId = J.Str(m, "id");
                string dedupKey = "gemcli|" + sessId + "|" + (msgId ?? (i + "|" + tsRaw + "|" + outputTok));
                if (_seen.ContainsKey(dedupKey)) continue;
                MarkSeen(dedupKey, local);

                Tally t = new Tally();
                t.Requests = 1;
                t.Input = inTok;
                t.CacheRead = cached;
                t.Output = outputTok;

                Price pr = _pricing.Find(model);
                if (pr == null) t.UnpricedRequests = 1;
                else
                {
                    t.Cost = (t.Input * pr.Input + t.Output * pr.Output + t.CacheRead * pr.CacheRead) / 1e6;
                    t.Saved = (t.CacheRead * (pr.Input - pr.CacheRead)) / 1e6;
                }

                RecordUsage("Gemini CLI", _daysGeminiCli, _projGeminiCli, local, model, defaultProj, rootCwd, t, "gemcli:" + sessId, false);
                UpdateContext(inTok + cached, model, local, rootCwd);
                RecordRecentToken(local, t.Total, false);
            }
        }

        private void IngestOpenCodeJson(string json, string filePath)
        {
            Dictionary<string, object> d = null;
            try { d = J.Parse(json); } catch { _skipped++; return; }
            IngestOpenCodeMessageDict(d, filePath, 0);
        }

        private void IngestOpenCodeMessageDict(Dictionary<string, object> d, string sourceKey, long fallbackEpochMs)
        {
            if (d == null) return;
            string role = J.Str(d, "role");
            if (!string.IsNullOrEmpty(role) && !string.Equals(role, "assistant", StringComparison.OrdinalIgnoreCase)) return;

            Dictionary<string, object> tok = J.Obj(d, "tokens");
            if (tok == null) return;

            long inTok = J.Long(tok, "input");
            long outTok = J.Long(tok, "output") + J.Long(tok, "reasoning");
            Dictionary<string, object> cacheObj = J.Obj(tok, "cache");
            long cacheRead = cacheObj != null ? J.Long(cacheObj, "read") : 0;
            long cacheWrite = cacheObj != null ? J.Long(cacheObj, "write") : 0;
            if (inTok <= 0 && outTok <= 0 && cacheRead <= 0 && cacheWrite <= 0) return;

            double epochVal = double.NaN;
            Dictionary<string, object> time = J.Obj(d, "time");
            if (time != null)
            {
                epochVal = J.Num(time, "completed");
                if (double.IsNaN(epochVal)) epochVal = J.Num(time, "created");
            }
            if (double.IsNaN(epochVal) && fallbackEpochMs > 0) epochVal = fallbackEpochMs;
            if (double.IsNaN(epochVal)) return;
            double epochSecs = epochVal > 1e11 ? epochVal / 1000.0 : epochVal;
            DateTime local = Fmt.FromUnix(epochSecs);
            if (local.Date < DateTime.Today.AddDays(-(KeepDays - 1))) return;

            string sessId = J.Str(d, "sessionID") ?? J.Str(d, "session_id") ?? Path.GetFileNameWithoutExtension(sourceKey);
            string msgId = J.Str(d, "id");
            string dedupKey = "opencode|" + sessId + "|" + (msgId ?? (local.Ticks + "|" + inTok + "|" + outTok));
            if (_seen.ContainsKey(dedupKey)) return;
            MarkSeen(dedupKey, local);

            string model = J.Str(d, "modelID") ?? J.Str(J.Obj(d, "model"), "id") ?? J.Str(d, "model") ?? "opencode";
            Dictionary<string, object> pathObj = J.Obj(d, "path");
            string cwd = J.Str(pathObj, "cwd") ?? J.Str(d, "cwd");
            string proj = string.IsNullOrEmpty(cwd) ? "OpenCode" : ProjectName(cwd);

            double explicitCost = J.Num(d, "cost");
            Tally t = BuildUsageTally(inTok, outTok, cacheRead, cacheWrite, explicitCost, model);

            RecordUsage("OpenCode", _daysOpenCode, _projOpenCode, local, model, proj, cwd, t, "oc:" + sessId, false);
            UpdateContext(inTok + cacheRead + cacheWrite, model, local, cwd);
            RecordRecentToken(local, t.Total, false);
        }

        private void ScanOpenCodeSqlite(string dbPath, DateTime cutoffUtc)
        {
            if (string.IsNullOrWhiteSpace(dbPath) || dbPath.IndexOfAny(new[] { '"', '\r', '\n', '\0' }) >= 0)
                return;
            string fullDb;
            try { fullDb = Path.GetFullPath(dbPath); } catch { return; }
            if (fullDb.StartsWith("-", StringComparison.Ordinal) ||
                (!fullDb.EndsWith(".db", StringComparison.OrdinalIgnoreCase) &&
                 !fullDb.EndsWith(".sqlite", StringComparison.OrdinalIgnoreCase) &&
                 !fullDb.EndsWith(".sqlite3", StringComparison.OrdinalIgnoreCase)))
                return;

            string sqlite = ProcessHelper.FindExecutableOnPath("sqlite3.exe");
            if (string.IsNullOrEmpty(sqlite))
            {
                _openCodeSqliteMissingCli = true;
                return;
            }
            _openCodeSqliteMissingCli = false;
            try
            {
                DateTime stamp = File.GetLastWriteTimeUtc(fullDb);
                string wal = fullDb + "-wal";
                if (File.Exists(wal))
                {
                    DateTime w = File.GetLastWriteTimeUtc(wal);
                    if (w > stamp) stamp = w;
                }
                if (stamp <= _openCodeDbStamp) return;

                long cutoffMs = (long)(cutoffUtc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
                string sql = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "SELECT id, session_id, time_created, data FROM message WHERE time_created >= {0} ORDER BY time_created DESC LIMIT 5000;",
                    cutoffMs);
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(
                    sqlite, "-readonly -json \"" + fullDb + "\" \"" + sql + "\"");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi))
                {
                    System.Threading.Tasks.Task<string> readTask = System.Threading.Tasks.Task.Run(delegate
                    {
                        try { return p.StandardOutput.ReadToEnd(); } catch { return ""; }
                    });
                    if (!p.WaitForExit(5000)) { try { p.Kill(); } catch { } readTask.Wait(200); return; }
                    string jsonOut = readTask.Wait(1000) ? readTask.Result : "";
                    if (p.ExitCode != 0) return;
                    if (string.IsNullOrWhiteSpace(jsonOut)) { _openCodeDbStamp = stamp; return; }
                    System.Collections.IList rows = J.Ser.DeserializeObject(jsonOut) as System.Collections.IList;
                    if (rows == null) return;
                    _openCodeDbStamp = stamp;
                    foreach (object o in rows)
                    {
                        Dictionary<string, object> r = o as Dictionary<string, object>;
                        string rawData = J.Str(r, "data");
                        if (string.IsNullOrEmpty(rawData)) continue;
                        Dictionary<string, object> msg = null;
                        try { msg = J.Parse(rawData); } catch { }
                        if (msg == null) continue;
                        if (!msg.ContainsKey("id") && J.Has(r, "id")) msg["id"] = J.Str(r, "id");
                        if (!msg.ContainsKey("sessionID") && J.Has(r, "session_id")) msg["sessionID"] = J.Str(r, "session_id");
                        IngestOpenCodeMessageDict(msg, dbPath, J.Long(r, "time_created"));
                    }
                }
            }
            catch (Exception ex) { Log.Write("opencode.sqlite", ex); }
        }
    }
}
