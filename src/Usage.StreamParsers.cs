using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ClaudeUsageWidget
{
    internal partial class UsageScanner
    {
        private static string StripField(string line, string fieldName)
        {
            int c = line.IndexOf(fieldName, StringComparison.Ordinal);
            if (c < 0) return line;
            int v = c + fieldName.Length;
            while (v < line.Length && char.IsWhiteSpace(line[v])) v++;
            int end = SkipValue(line, v);
            if (end <= v) return line;
            return line.Substring(0, v) + "null" + line.Substring(end);
        }

        /// <summary>Buang nilai message.content (isi percakapan, bagian terbesar) sebelum parse JSON:
        /// lebih hemat memori/CPU dan isi percakapan tidak pernah dimuat sebagai objek.</summary>
        private static string StripContent(string line)
        {
            int m = line.IndexOf("\"message\":{", StringComparison.Ordinal);
            if (m < 0) return line;
            int c = line.IndexOf("\"content\":", m, StringComparison.Ordinal);
            if (c < 0) return line;
            int v = c + 10;
            while (v < line.Length && char.IsWhiteSpace(line[v])) v++;
            int end = SkipValue(line, v);
            if (end <= v) return line;
            return line.Substring(0, v) + "null" + line.Substring(end);
        }

        private static string StripAntigravity(string line)
        {
            line = StripField(line, "\"tool_calls\":");
            line = StripField(line, "\"content\":");
            line = StripField(line, "\"thinking\":");
            return line;
        }

        /// <summary>Indeks setelah satu nilai JSON yang dimulai di i (string/array/objek/primitif); -1 bila rusak.</summary>
        internal static int SkipValue(string s, int i)
        {
            if (i >= s.Length) return -1;
            char ch = s[i];
            if (ch == '"')
            {
                for (int k = i + 1; k < s.Length; k++)
                {
                    if (s[k] == '\\') { k++; continue; }
                    if (s[k] == '"') return k + 1;
                }
                return -1;
            }
            if (ch == '[' || ch == '{')
            {
                int depth = 0;
                for (int k = i; k < s.Length; k++)
                {
                    char x = s[k];
                    if (x == '"')
                    {
                        for (k = k + 1; k < s.Length; k++)
                        {
                            if (s[k] == '\\') { k++; continue; }
                            if (s[k] == '"') break;
                        }
                        continue;
                    }
                    if (x == '[' || x == '{') depth++;
                    else if (x == ']' || x == '}') { depth--; if (depth == 0) return k + 1; }
                }
                return -1;
            }
            int e = i;
            while (e < s.Length && s[e] != ',' && s[e] != '}' && s[e] != ']') e++;
            return e;
        }

        private static bool HasClaudeConfirmTool(string line)
        {
            if (string.IsNullOrEmpty(line)) return false;
            if (line.IndexOf("\"tool_use\"", StringComparison.Ordinal) < 0) return false;
            return line.IndexOf("\"AskUserQuestion\"", StringComparison.Ordinal) >= 0 ||
                   line.IndexOf("\"ExitPlanMode\"", StringComparison.Ordinal) >= 0;
        }

        private bool ProcessClaudeUserLine(string line, string filePath)
        {
            Dictionary<string, object> o = null;
            try { o = J.Parse(StripField(line, "\"content\":")); } catch { o = null; }
            if (o == null || J.Str(o, "type") != "user") return false;
            if (IsBackgroundHelperSession(filePath)) return true;
            DateTime ts;
            string tsRaw = J.Str(o, "timestamp");
            if (tsRaw == null || !DateTime.TryParse(tsRaw, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out ts))
                return true;
            DateTime local = DateTime.SpecifyKind(ts, DateTimeKind.Utc).ToLocalTime();
            if ((DateTime.Now - local).TotalMinutes <= 30)
                RecordSessionRunning(SessionKey(filePath), "Claude", ProjectName(J.Str(o, "cwd")), local, false);
            return true;
        }

        private bool ProcessAntigravityActivity(string line, string filePath)
        {
            Dictionary<string, object> o = null;
            try { o = J.Parse(StripAntigravity(line)); } catch { o = null; }
            if (o == null) return false;
            string t = J.Str(o, "type");
            if (t != "USER_INPUT" && t != "GENERIC") return false;
            if (IsBackgroundHelperSession(filePath)) return true;
            string source = J.Str(o, "source") ?? "";
            bool isUser = (t == "USER_INPUT") || source.StartsWith("USER", StringComparison.OrdinalIgnoreCase);
            string status = J.Str(o, "status") ?? "";
            if (!isUser && !string.Equals(status, "RUNNING", StringComparison.OrdinalIgnoreCase))
                return true;

            DateTime ts;
            string tsRaw = J.Str(o, "created_at");
            if (tsRaw != null && DateTime.TryParse(tsRaw, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out ts))
            {
                DateTime local = DateTime.SpecifyKind(ts, DateTimeKind.Utc).ToLocalTime();
                if ((DateTime.Now - local).TotalMinutes <= 30)
                {
                    string skey = SessionKey(filePath);
                    if (!isUser)
                    {
                        SessionActivity cur;
                        if (_sessions.TryGetValue(skey, out cur) && cur.NeedsConfirm && cur.ConfirmAt > cur.AckAt)
                            return true; // tool status GENERIC dari MODEL tidak boleh menghapus badge ?
                    }
                    RecordSessionRunning(skey, "Antigravity", "Antigravity", local, false);
                }
            }
            return true;
        }

        private static string ExtractFieldSlice(string line, string fieldName)
        {
            if (string.IsNullOrEmpty(line)) return null;
            int idx = line.IndexOf(fieldName, StringComparison.Ordinal);
            if (idx < 0) return null;
            int v = idx + fieldName.Length;
            while (v < line.Length && char.IsWhiteSpace(line[v])) v++;
            int end = SkipValue(line, v);
            if (end <= v) return null;
            return line.Substring(v, end - v);
        }

        private static bool ContainsToolName(string tcSlice, string toolName)
        {
            if (string.IsNullOrEmpty(tcSlice)) return false;
            return tcSlice.IndexOf("\"" + toolName + "\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   tcSlice.IndexOf(":" + toolName + "\"", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool ContainsJsonBoolTrue(string slice, string key)
        {
            if (string.IsNullOrEmpty(slice)) return false;
            int pos = 0;
            string bare = "\"" + key + "\"";
            string esc = "\\\"" + key + "\\\"";
            while (pos < slice.Length)
            {
                int i1 = slice.IndexOf(bare, pos, StringComparison.OrdinalIgnoreCase);
                int i2 = slice.IndexOf(esc, pos, StringComparison.OrdinalIgnoreCase);
                int idx = (i1 >= 0 && i2 >= 0) ? Math.Min(i1, i2) : (i1 >= 0 ? i1 : i2);
                if (idx < 0) return false;
                int v = idx + (idx == i2 ? esc.Length : bare.Length);
                while (v < slice.Length && char.IsWhiteSpace(slice[v])) v++;
                if (v < slice.Length && slice[v] == ':')
                {
                    v++;
                    while (v < slice.Length && char.IsWhiteSpace(slice[v])) v++;
                    if (v < slice.Length && slice[v] == '\\') v++;
                    if (v < slice.Length && slice[v] == '"') v++;
                    if (v + 4 <= slice.Length && string.Compare(slice, v, "true", 0, 4, StringComparison.OrdinalIgnoreCase) == 0)
                    {
                        int after = v + 4;
                        if (after >= slice.Length || (!char.IsLetterOrDigit(slice[after]) && slice[after] != '_'))
                            return true;
                    }
                }
                pos = idx + bare.Length;
            }
            return false;
        }

        private static string FindFullTranscriptStepLine(string compactPath, long stepIndex)
        {
            if (string.IsNullOrEmpty(compactPath) || stepIndex <= 0) return null;
            try
            {
                string fullPath = Path.Combine(Path.GetDirectoryName(compactPath), "transcript_full.jsonl");
                if (!File.Exists(fullPath)) return null;
                string stepDigits = stepIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
                string needleCompact = "\"step_index\":" + stepDigits;
                string needleSpaced = "\"step_index\": " + stepDigits;
                FileInfo fi = new FileInfo(fullPath);
                long start = Math.Max(0, fi.Length - (2L << 20)); // periksa maks 2 MB terakhir
                using (FileStream fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (start > 0) fs.Seek(start, SeekOrigin.Begin);
                    using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        if (start > 0) sr.ReadLine(); // lewati baris terpotong
                        string match = null;
                        string l;
                        while ((l = sr.ReadLine()) != null)
                        {
                            if (l.IndexOf(needleCompact, StringComparison.Ordinal) >= 0 ||
                                l.IndexOf(needleSpaced, StringComparison.Ordinal) >= 0)
                                match = l;
                        }
                        return match;
                    }
                }
            }
            catch { return null; }
        }

        private bool ProcessAntigravityLine(string line, string filePath)
        {
            if (line.IndexOf("\"model\"", StringComparison.Ordinal) < 0) return false;

            Dictionary<string, object> o = null;
            try { o = J.Parse(StripAntigravity(line)); }
            catch
            {
                try { o = J.Parse(line); } catch { o = null; }
            }
            if (o == null) { _skipped++; return false; }
            if (J.Str(o, "type") != "PLANNER_RESPONSE") return false;

            string model = J.Str(o, "model");
            if (string.IsNullOrEmpty(model) || model == "<synthetic>") return true;

            DateTime ts;
            string tsRaw = J.Str(o, "created_at");
            if (tsRaw == null || !DateTime.TryParse(tsRaw, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out ts))
            { _skipped++; return true; }
            DateTime local = DateTime.SpecifyKind(ts, DateTimeKind.Utc).ToLocalTime();
            if (local.Date < DateTime.Today.AddDays(-(KeepDays - 1))) return true;

            long stepIndex = J.Long(o, "step_index");
            string key = "ag|" + (tsRaw ?? "") + "|" + stepIndex + "|" + model;
            if (_seen.ContainsKey(key)) return true;
            MarkSeen(key, local);

            Tally t = new Tally();
            t.Requests = 1;
            t.Input = J.Long(o, "input_tokens");
            t.Output = J.Long(o, "output_tokens");
            t.CacheRead = J.Long(o, "cache_read_tokens");

            Price p = _pricing.Find(model);
            if (p == null) t.UnpricedRequests = 1;
            else
            {
                t.Cost = (t.Input * p.Input + t.Output * p.Output + t.CacheRead * p.CacheRead) / 1e6;
                t.Saved = (t.CacheRead * (p.Input - p.CacheRead)) / 1e6;
            }

            string agSkey = SessionKey(filePath);
            RecordUsage("Antigravity", _daysAg, _projAg, local, model, "Antigravity", null, t, agSkey, false);
            UpdateContext(t.Input + t.CacheRead, model, local, null);
            RecordRecentToken(local, t.Total, true);
            string tcSlice = ExtractFieldSlice(line, "\"tool_calls\":");
            bool hasToolCalls = !string.IsNullOrEmpty(tcSlice) && HasNonEmptyArrayField(line, "\"tool_calls\":");
            if (!hasToolCalls && line.IndexOf("\"truncated_fields\"", StringComparison.Ordinal) >= 0 &&
                line.IndexOf("\"tool_calls\"", StringComparison.Ordinal) >= 0)
            {
                string fullLine = FindFullTranscriptStepLine(filePath, stepIndex);
                if (fullLine != null)
                {
                    tcSlice = ExtractFieldSlice(fullLine, "\"tool_calls\":");
                    hasToolCalls = !string.IsNullOrEmpty(tcSlice) && HasNonEmptyArrayField(fullLine, "\"tool_calls\":");
                }
            }
            if (hasToolCalls)
            {
                List<string> agTools = ExtractAntigravityToolNames(tcSlice);
                if (agTools.Count > 0) RecordTurnTools("Antigravity", agTools, t.Total, t.Cost, false);
            }
            if ((DateTime.Now - local).TotalMinutes <= 30 && !IsBackgroundHelperSession(filePath))
            {
                bool asksConfirm = hasToolCalls && (
                    ContainsToolName(tcSlice, "ask_question") ||
                    ContainsToolName(tcSlice, "request_user_input") ||
                    (ContainsToolName(tcSlice, "notify_user") && ContainsJsonBoolTrue(tcSlice, "BlockedOnUser")));

                if (asksConfirm)
                    RecordSessionConfirm(agSkey, "Antigravity", "Antigravity", local, false, Paths.AntigravityDir);
                else if (hasToolCalls)
                    RecordSessionRunning(agSkey, "Antigravity", "Antigravity", local, false, Paths.AntigravityDir);
                else
                    RecordSessionDone(agSkey, "Antigravity", "Antigravity", local, false, Paths.AntigravityDir);
            }
            return true;
        }

        private bool ProcessCodexLine(string line, string filePath)
        {
            Dictionary<string, object> o;
            try { o = J.Parse(line); }
            catch { return false; }
            if (o == null) return false;

            string type = J.Str(o, "type");
            if (type == "session_meta" || type == "turn_context")
            {
                Dictionary<string, object> p = J.Obj(o, "payload");
                string m = J.Str(p, "model") ?? J.Str(o, "model");
                string c = J.Str(p, "cwd") ?? J.Str(o, "cwd");
                if (!string.IsNullOrEmpty(filePath))
                {
                    if (!string.IsNullOrEmpty(m)) _codexFileModels[filePath] = m;
                    if (!string.IsNullOrEmpty(c)) _codexFileCwds[filePath] = c;
                }
                return true;
            }

            if (type != "event_msg") return false;
            Dictionary<string, object> payload = J.Obj(o, "payload");
            string ptype = J.Str(payload, "type");
            if (ptype == "user_message" || ptype == "agent_reasoning" || ptype == "task_complete" || ptype == "turn_aborted" || ptype == "agent_message" ||
                ptype == "exec_approval_request" || ptype == "apply_patch_approval_request" || ptype == "request_user_input")
            {
                DateTime evTs;
                string evTsRaw = J.Str(o, "timestamp");
                if (evTsRaw != null && DateTime.TryParse(evTsRaw, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out evTs))
                {
                    DateTime evLocal = DateTime.SpecifyKind(evTs, DateTimeKind.Utc).ToLocalTime();
                    if ((DateTime.Now - evLocal).TotalMinutes <= 30 && !IsBackgroundHelperSession(filePath))
                    {
                        string evCwd = null;
                        if (!string.IsNullOrEmpty(filePath)) _codexFileCwds.TryGetValue(filePath, out evCwd);
                        string evProj = string.IsNullOrEmpty(evCwd) ? "Codex CLI" : ProjectName(evCwd);
                        if (ptype == "exec_approval_request" || ptype == "apply_patch_approval_request" || ptype == "request_user_input")
                            RecordSessionConfirm(SessionKey(filePath), "Codex", evProj, evLocal, false, evCwd);
                        else if (ptype == "user_message" || ptype == "agent_reasoning")
                            RecordSessionRunning(SessionKey(filePath), "Codex", evProj, evLocal, false, evCwd);
                        else
                            RecordSessionDone(SessionKey(filePath), "Codex", evProj, evLocal, false, evCwd);
                    }
                }
                return true;
            }
            if (ptype != "token_count") return false;

            DateTime ts;
            string tsRaw = J.Str(o, "timestamp");
            if (tsRaw == null || !DateTime.TryParse(tsRaw, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out ts))
            { _skipped++; return true; }
            DateTime local = DateTime.SpecifyKind(ts, DateTimeKind.Utc).ToLocalTime();
            if (local.Date < DateTime.Today.AddDays(-(KeepDays - 1))) return true;

            Dictionary<string, object> info = J.Obj(payload, "info");

            Dictionary<string, object> rl = J.Obj(payload, "rate_limits") ?? J.Obj(info, "rate_limits");
            if (rl != null && local >= _codexLimitTime)
            {
                LimitWindow w5 = ParseCodexLimitWindow(J.Obj(rl, "primary"));
                LimitWindow w7 = ParseCodexLimitWindow(J.Obj(rl, "secondary"));
                if (w5.Available || w7.Available)
                {
                    _codexLimitTime = local;
                    if (w5.Available) _codex5h = w5;
                    if (w7.Available) _codex7d = w7;
                    if (_activeCache != null)
                    {
                        _activeCache.CodexLimitTicks = local.Ticks;
                        _activeCache.Codex5hAvail = _codex5h != null && _codex5h.Available;
                        if (_activeCache.Codex5hAvail)
                        {
                            _activeCache.Codex5hPct = _codex5h.UsedPercent;
                            _activeCache.Codex5hResetTicks = _codex5h.ResetsAt.Ticks;
                        }
                        _activeCache.Codex7dAvail = _codex7d != null && _codex7d.Available;
                        if (_activeCache.Codex7dAvail)
                        {
                            _activeCache.Codex7dPct = _codex7d.UsedPercent;
                            _activeCache.Codex7dResetTicks = _codex7d.ResetsAt.Ticks;
                        }
                    }
                }
            }

            Dictionary<string, object> last = J.Obj(info, "last_token_usage");
            if (last == null) return true;

            long rawInput = J.Long(last, "input_tokens");
            long cachedInput = J.Long(last, "cached_input_tokens");
            long outputTok = J.Long(last, "output_tokens");
            if (rawInput <= 0 && outputTok <= 0 && cachedInput <= 0) return true;

            string fKey = string.IsNullOrEmpty(filePath) ? "" : Path.GetFileName(filePath);
            string dedupKey = "codex|" + fKey + "|" + tsRaw + "|" + rawInput + "|" + outputTok + "|" + cachedInput;
            if (_seen.ContainsKey(dedupKey)) return true;
            MarkSeen(dedupKey, local);

            string model = null;
            if (!string.IsNullOrEmpty(filePath)) _codexFileModels.TryGetValue(filePath, out model);
            if (string.IsNullOrEmpty(model)) model = "gpt-5-codex";

            Tally t = new Tally();
            t.Requests = 1;
            t.Input = Math.Max(0, rawInput - cachedInput);
            t.CacheRead = cachedInput;
            t.Output = outputTok;

            Price pr = _pricing.Find(model);
            if (pr == null) t.UnpricedRequests = 1;
            else
            {
                t.Cost = (t.Input * pr.Input + t.Output * pr.Output + t.CacheRead * pr.CacheRead) / 1e6;
                t.Saved = (t.CacheRead * (pr.Input - pr.CacheRead)) / 1e6;
            }

            string rawCwd = null;
            if (!string.IsNullOrEmpty(filePath)) _codexFileCwds.TryGetValue(filePath, out rawCwd);
            string proj = string.IsNullOrEmpty(rawCwd) ? "Codex CLI" : ProjectName(rawCwd);
            string cxSkey = SessionKey(filePath);
            RecordUsage("Codex", _daysCodex, _projCodex, local, model, proj, rawCwd, t, cxSkey, false);
            UpdateContext(rawInput, model, local, rawCwd);
            RecordRecentToken(local, t.Total, false);
            return true;
        }

        private static LimitWindow ParseCodexLimitWindow(Dictionary<string, object> w)
        {
            LimitWindow r = new LimitWindow();
            if (w == null) return r;
            double used = J.Num(w, "used_percent");
            if (double.IsNaN(used)) used = J.Num(w, "used_percentage");
            if (double.IsNaN(used)) return r;
            r.Available = true;
            r.UsedPercent = Math.Max(0, Math.Min(100, used));
            double reset = J.Num(w, "resets_at");
            if (!double.IsNaN(reset))
            {
                r.ResetsAt = Fmt.FromUnix(reset);
            }
            else
            {
                string resetStr = J.Str(w, "resets_at");
                DateTime dt;
                if (!string.IsNullOrEmpty(resetStr) && DateTime.TryParse(resetStr, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out dt))
                {
                    r.ResetsAt = DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime();
                }
            }
            return r;
        }

        private static string ShortToolName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim();
            if (s.StartsWith("default_api:", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(12);
            if (s.StartsWith("mcp__", StringComparison.OrdinalIgnoreCase))
                s = "mcp:" + s.Substring(5).Replace("__", "/");
            if (s.Length > 48) s = s.Substring(0, 48);
            return s;
        }

        private static string ReadQuotedStringAfter(string text, int quoteStart)
        {
            if (string.IsNullOrEmpty(text) || quoteStart < 0 || quoteStart >= text.Length || text[quoteStart] != '"') return null;
            StringBuilder sb = new StringBuilder();
            for (int i = quoteStart + 1; i < text.Length && sb.Length < 100; i++)
            {
                char ch = text[i];
                if (ch == '\\' && i + 1 < text.Length) { i++; sb.Append(text[i]); continue; }
                if (ch == '"') return sb.ToString();
                sb.Append(ch);
            }
            return null;
        }

        private static List<string> ExtractClaudeToolNames(string line)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(line)) return list;
            int pos = 0;
            while (pos < line.Length && list.Count < 16)
            {
                int idx = line.IndexOf("\"tool_use\"", pos, StringComparison.Ordinal);
                if (idx < 0) break;
                int searchStart = Math.Max(0, idx - 60);
                int searchEnd = Math.Min(line.Length, idx + 280);
                int nIdx = line.IndexOf("\"name\"", idx, StringComparison.Ordinal);
                if (nIdx < 0 || nIdx >= searchEnd) nIdx = line.IndexOf("\"name\"", searchStart, idx - searchStart, StringComparison.Ordinal);
                if (nIdx >= 0 && nIdx < searchEnd)
                {
                    int colon = nIdx + 6;
                    while (colon < searchEnd && char.IsWhiteSpace(line[colon])) colon++;
                    if (colon < searchEnd && line[colon] == ':')
                    {
                        colon++;
                        while (colon < searchEnd && char.IsWhiteSpace(line[colon])) colon++;
                        string name = ShortToolName(ReadQuotedStringAfter(line, colon));
                        if (!string.IsNullOrEmpty(name)) list.Add(name);
                    }
                }
                pos = idx + 10;
            }
            return list;
        }

        private static List<string> ExtractAntigravityToolNames(string tcSlice)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(tcSlice)) return list;
            int pos = 0;
            while (pos < tcSlice.Length && list.Count < 16)
            {
                int nIdx = tcSlice.IndexOf("\"name\"", pos, StringComparison.Ordinal);
                if (nIdx < 0) break;
                int colon = nIdx + 6;
                while (colon < tcSlice.Length && char.IsWhiteSpace(tcSlice[colon])) colon++;
                if (colon < tcSlice.Length && tcSlice[colon] == ':')
                {
                    colon++;
                    while (colon < tcSlice.Length && char.IsWhiteSpace(tcSlice[colon])) colon++;
                    string name = ShortToolName(ReadQuotedStringAfter(tcSlice, colon));
                    if (!string.IsNullOrEmpty(name)) list.Add(name);
                }
                pos = nIdx + 6;
            }
            return list;
        }
    }
}
