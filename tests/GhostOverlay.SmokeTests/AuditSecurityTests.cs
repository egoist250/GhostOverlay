using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using GhostOverlay.Models;
using GhostOverlay.Services;

namespace GhostOverlay.SmokeTests;

internal static partial class Program
{
    /// <summary>
    /// 审计安全回归（SEC-01/02/03/04/07、D-02）：
    /// 畸形 Atlas 不穿透启动、PathSafety 拒绝根内 junction、便携配置硬链接攻击不覆盖外部文件、
    /// SettingsValidator 空 Shortcuts 返回校验错误、AppLogger 保留完整异常与堆栈。
    /// </summary>
    private static void TestAuditSecurityRegressions()
    {
        TestAuditAtlasMalformedCatalog();
        TestAuditPathSafetyJunction();
        TestAuditPortableSettingsHardLink();
        TestAuditSettingsValidatorNull();
        TestAuditAppLoggerException();
    }

    // =====================================================================
    // SEC-01：畸形 Atlas / atlas-adjusted 结构不得抛出到启动路径
    // =====================================================================
    private static void TestAuditAtlasMalformedCatalog()
    {
        string temp = Path.Combine(Path.GetTempPath(), "GhostOverlayAuditAtlas-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string work = Path.Combine(temp, "work");
            CopyDirectory(Path.Combine(_projectRoot, "Data"), Path.Combine(work, "Data"));
            CopyDirectory(Path.Combine(_projectRoot, "Assets", "Atlas"), Path.Combine(work, "Assets", "Atlas"));
            string atlasPath = Path.Combine(work, "Assets", "Atlas", "atlas.json");
            string adjustedPath = Path.Combine(work, "Assets", "Atlas", "atlas-adjusted.json");
            string originalAtlas = File.ReadAllText(atlasPath, Encoding.UTF8);

            // 主 atlas.json 多例畸形结构：Load 不抛异常、保留可用基础数据并给出 issues/warnings。
            (string Name, Action<JsonNode> Mutate)[] canonicalCases =
            {
                ("legend=null", node => node["legend"] = null),
                ("maps=null", node => node["maps"] = null),
                ("maps[0]=null", node => node["maps"]!.AsArray()[0] = null),
                ("maps[0].aliases=null", node => node["maps"]![0]!["aliases"] = null),
                ("maps[0].sources=null", node => node["maps"]![0]!["sources"] = null),
                ("maps[0].floors=null", node => node["maps"]![0]!["floors"] = null),
                ("maps[0].spawns=null", node => node["maps"]![0]!["spawns"] = null),
                ("alternateLayouts=null", node =>
                {
                    JsonNode? withAlt = node["maps"]!.AsArray().FirstOrDefault(m =>
                        m?["alternateLayouts"] is JsonArray alt && alt.Count > 0);
                    Check.True(withAlt != null, "测试夹具应包含带 alternateLayouts 的地图");
                    withAlt!["alternateLayouts"] = null;
                }),
            };

            foreach ((string name, Action<JsonNode> mutate) in canonicalCases)
            {
                DeleteIfExists(adjustedPath);
                JsonNode node = JsonNode.Parse(originalAtlas)!;
                mutate(node);
                WriteUtf8(atlasPath, node.ToJsonString());

                GameDataRepository repo = LoadForAudit(work, name);
                Check.Equal(17, repo.Maps.Count, $"{name} 后仍保留 17 张基础地图");
                Check.Equal(30, repo.Ghosts.Count, $"{name} 后仍保留 30 只鬼魂");
                Check.True(repo.DataIssues.Count + repo.DataWarnings.Count > 0, $"{name} 应记录 issues/warnings 供诊断");
                if (name.Contains(".aliases=", StringComparison.Ordinal) ||
                    name.Contains(".sources=", StringComparison.Ordinal) ||
                    name.Contains("alternateLayouts=", StringComparison.Ordinal))
                {
                    Check.True(repo.DataWarnings.Any(w => w.Contains("为 null，已按空列表处理", StringComparison.Ordinal)),
                        $"{name} 应记录空集合降级警告");
                }
                else
                {
                    Check.True(repo.DataIssues.Count > 0, $"{name} 应记录数据错误");
                }
            }

            // 正常 atlas 基线仍应零错误零警告加载。
            File.WriteAllText(atlasPath, originalAtlas, new UTF8Encoding(false));
            DeleteIfExists(adjustedPath);
            GameDataRepository baseline = LoadForAudit(work, "baseline");
            Check.Equal(0, baseline.DataIssues.Count, "正常 atlas 不应有错误：" + string.Join("；", baseline.DataIssues));
            Check.Equal(0, baseline.DataWarnings.Count, "正常 atlas 不应有警告：" + string.Join("；", baseline.DataWarnings));
            Check.True(baseline.AtlasLoaded, "正常 atlas 应成功加载");
            Check.Equal(50, baseline.FloorCount, "正常 atlas 50 图层");
            Check.Equal(119, baseline.CursedPossessionCount, "正常 atlas 119 主点位");
            Check.Equal(14, baseline.AlternateCursedPossessionCount, "正常 atlas 14 备用点位");

            // 合法 atlas-adjusted.json 基线：兼容路径语义保持不变。
            JsonNode MakeAdjustedNode() => JsonNode.Parse(originalAtlas)!;
            WriteUtf8(adjustedPath, MakeAdjustedNode().ToJsonString());
            GameDataRepository adjustedBaseline = LoadForAudit(work, "adjusted-baseline");
            Check.Equal(0, adjustedBaseline.DataIssues.Count, "合法修订包不应有错误：" + string.Join("；", adjustedBaseline.DataIssues));
            Check.True(adjustedBaseline.DataWarnings.Any(w => w.Contains("已载入 Assets/Atlas/atlas-adjusted.json", StringComparison.Ordinal)),
                "合法修订包应记录核对通过");
            Check.True(adjustedBaseline.AtlasLoaded, "合法修订包应加载");

            // atlas-adjusted.json 多例畸形：核对返回 false 并回退主 atlas，Load 不抛异常。
            (string Name, Action<JsonNode> Mutate)[] adjustedCases =
            {
                ("adjusted maps[0]=null", node => node["maps"]!.AsArray()[0] = null),
                ("adjusted legend[0]=null", node => node["legend"]!.AsArray()[0] = null),
                ("adjusted alternateLayouts[0]=null", node =>
                {
                    JsonNode? withAlt = node["maps"]!.AsArray().FirstOrDefault(m =>
                        m?["alternateLayouts"] is JsonArray alt && alt.Count > 0);
                    Check.True(withAlt != null, "测试夹具应包含带 alternateLayouts 的地图");
                    withAlt!["alternateLayouts"]!.AsArray()[0] = null;
                }),
                ("adjusted spawns[0]=null", node =>
                {
                    JsonNode? withSpawns = node["maps"]!.AsArray().FirstOrDefault(m =>
                        m?["spawns"] is JsonArray spawns && spawns.Count > 0);
                    Check.True(withSpawns != null, "测试夹具应包含带 spawns 的地图");
                    withSpawns!["spawns"]!.AsArray()[0] = null;
                }),
            };

            foreach ((string name, Action<JsonNode> mutate) in adjustedCases)
            {
                File.WriteAllText(atlasPath, originalAtlas, new UTF8Encoding(false));
                JsonNode adjustedNode = MakeAdjustedNode();
                mutate(adjustedNode);
                WriteUtf8(adjustedPath, adjustedNode.ToJsonString());

                GameDataRepository repo = LoadForAudit(work, name);
                Check.Equal(17, repo.Maps.Count, $"{name} 回退主 atlas 后保留 17 张地图");
                Check.True(repo.AtlasLoaded, $"{name} 应回退并成功加载主 atlas");
                Check.True(repo.DataWarnings.Any(w => w.Contains("核对未通过", StringComparison.Ordinal) && w.Contains("已忽略", StringComparison.Ordinal)),
                    $"{name} 应记录核对未通过与回退警告");
                Check.Equal(0, repo.DataIssues.Count, $"{name} 回退主 atlas 不应产生数据错误：" + string.Join("；", repo.DataIssues));
            }

            // 主 atlas 畸形 + 存在 adjusted：Map key 重复、legend null、maps 元素 null 均不得穿透。
            (string Name, Action<JsonNode> MutateCanonical)[] canonicalWithAdjusted =
            {
                ("canonical duplicate key + adjusted", node =>
                {
                    JsonArray maps = node["maps"]!.AsArray();
                    maps[1]!["key"] = (string?)maps[0]!["key"];
                }),
                ("canonical legend[0]=null + adjusted", node => node["legend"]!.AsArray()[0] = null),
                ("canonical maps[0]=null + adjusted", node => node["maps"]!.AsArray()[0] = null),
            };

            foreach ((string name, Action<JsonNode> mutate) in canonicalWithAdjusted)
            {
                JsonNode canonicalNode = JsonNode.Parse(originalAtlas)!;
                mutate(canonicalNode);
                WriteUtf8(atlasPath, canonicalNode.ToJsonString());
                WriteUtf8(adjustedPath, MakeAdjustedNode().ToJsonString());

                GameDataRepository repo = LoadForAudit(work, name);
                Check.Equal(17, repo.Maps.Count, $"{name} 仍保留 17 张基础地图");
                Check.True(repo.AtlasLoaded, $"{name} 应回退到主 atlas 并加载");
                Check.True(repo.DataIssues.Count > 0, $"{name} 应记录主 atlas 数据错误");
                Check.True(repo.DataWarnings.Any(w => w.Contains("核对未通过", StringComparison.Ordinal) && w.Contains("已忽略", StringComparison.Ordinal)),
                    $"{name} 应记录 adjusted 核对未通过并回退");
            }

            // adjusted 引用 PNG 被独占占用：核对期 IO 异常被捕获并回退，Load 不抛异常。
            File.WriteAllText(atlasPath, originalAtlas, new UTF8Encoding(false));
            JsonNode lockedAdjusted = MakeAdjustedNode();
            WriteUtf8(adjustedPath, lockedAdjusted.ToJsonString());
            string imageRel = (string?)lockedAdjusted["maps"]![0]!["floors"]![0]!["image"] ?? string.Empty;
            string lockedPng = Path.Combine(work, "Assets", "Atlas", imageRel.Replace('/', Path.DirectorySeparatorChar));
            Check.True(File.Exists(lockedPng), "测试夹具应存在锁定用底图：" + imageRel);
            using (new FileStream(lockedPng, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                GameDataRepository repo = LoadForAudit(work, "adjusted locked png");
                Check.Equal(17, repo.Maps.Count, "锁定 PNG 后仍保留 17 张地图");
                Check.True(repo.AtlasLoaded, "锁定 PNG 后应回退并加载主 atlas");
                Check.True(repo.DataWarnings.Any(w => w.Contains("核对未通过", StringComparison.Ordinal)),
                    "锁定 PNG 应记录 adjusted 核对未通过");
                Check.True(repo.DataIssues.Any(i => i.Contains("无法读取底图", StringComparison.Ordinal)),
                    "主 atlas 读取锁定底图应记录可诊断 issue");
            }
        }
        finally
        {
            TryDeleteDirectory(temp);
        }
    }

    private static GameDataRepository LoadForAudit(string root, string label)
    {
        try
        {
            return GameDataRepository.Load(root, new AppLogger());
        }
        catch (Exception ex)
        {
            throw new Exception($"畸形 Atlas 用例“{label}”不应抛出异常：{ex.GetType().Name}: {ex.Message}");
        }
    }

    // =====================================================================
    // SEC-03：PathSafety 拒绝根内 junction 逃逸
    // =====================================================================
    private static void TestAuditPathSafetyJunction()
    {
        string temp = Path.Combine(Path.GetTempPath(), "GhostOverlayAuditPath-" + Guid.NewGuid().ToString("N"));
        string root = Path.Combine(temp, "root");
        string outside = Path.Combine(temp, "outside");
        string sub = Path.Combine(root, "sub");
        string junction = Path.Combine(sub, "link");
        string outsideSecret = Path.Combine(outside, "secret.txt");
        Directory.CreateDirectory(sub);
        Directory.CreateDirectory(outside);
        File.WriteAllText(outsideSecret, "OUTSIDE-SECRET", Encoding.UTF8);
        File.WriteAllText(Path.Combine(sub, "ok.txt"), "OK", Encoding.UTF8);
        try
        {
            (bool created, string detail) = CreateJunction(junction, outside);
            if (!created)
            {
                throw new Exception("无法创建测试用 junction（需要 cmd mklink /J 可用）：" + detail);
            }

            Check.False(PathSafety.TryResolveUnderRoot(root, "sub/link/secret.txt", out _),
                "根内 junction 指向根外时必须拒绝（正斜杠）");
            Check.False(PathSafety.TryResolveUnderRoot(root, "sub\\link\\secret.txt", out _),
                "根内 junction 指向根外时必须拒绝（反斜杠）");
            Check.False(PathSafety.TryResolveUnderRoot(root, "../outside/secret.txt", out _),
                ".. 逃逸必须拒绝");
            Check.False(PathSafety.TryResolveUnderRoot(root, outsideSecret, out _),
                "绝对路径必须拒绝");

            Check.True(PathSafety.TryResolveUnderRoot(root, "sub/ok.txt", out string normalFull),
                "根内正常已存在文件应允许");
            Check.Equal(Path.GetFullPath(Path.Combine(sub, "ok.txt")), normalFull, "正常路径解析结果不变");
            Check.True(PathSafety.TryResolveUnderRoot(root, "sub/new.png", out _),
                "根内不存在的尾段应允许");
            Check.True(PathSafety.TryResolveUnderRoot(root, "sub/../sub/ok.txt", out _),
                "仍在根内的 .. 归一化路径应允许");

            Directory.Delete(junction, recursive: false);
            Check.True(File.Exists(outsideSecret), "清理 junction 不应删除根外目标文件");
        }
        finally
        {
            try
            {
                if (Directory.Exists(junction))
                {
                    Directory.Delete(junction, recursive: false);
                }
            }
            catch
            {
            }

            TryDeleteDirectory(temp);
        }
    }

    private static (bool Created, string Detail) CreateJunction(string linkPath, string targetPath)
    {
        try
        {
            var startInfo = new ProcessStartInfo("cmd.exe")
            {
                Arguments = $"/c mklink /J \"{linkPath}\" \"{targetPath}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using Process? process = Process.Start(startInfo);
            if (process == null)
            {
                return (false, "无法启动 cmd.exe");
            }

            string stdout = process.StandardOutput.ReadToEnd();
            string stderr = process.StandardError.ReadToEnd();
            process.WaitForExit(10000);
            return process.HasExited && process.ExitCode == 0 && Directory.Exists(linkPath)
                ? (true, string.Empty)
                : (false, $"exit={process.ExitCode} stdout={stdout} stderr={stderr}");
        }
        catch (Exception ex)
        {
            return (false, ex.GetType().Name + ": " + ex.Message);
        }
    }

    // =====================================================================
    // SEC-04：便携配置唯一临时文件 + 原子替换；硬链接攻击不覆盖 victim
    // =====================================================================
    private static void TestAuditPortableSettingsHardLink()
    {
        string temp = Path.Combine(Path.GetTempPath(), "GhostOverlayAuditPortable-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string victim1 = Path.Combine(temp, "victim1.txt");
            const string victim1Content = "ORIGINAL-VICTIM-CONTENT-1";
            File.WriteAllText(victim1, victim1Content, new UTF8Encoding(false));
            string fixedTmp = Path.Combine(temp, PortableSettingsStore.FileName + ".tmp");
            Check.True(CreateHardLinkW(fixedTmp, victim1, IntPtr.Zero),
                "创建 .tmp 硬链接失败，Win32 错误码 " + Marshal.GetLastWin32Error());

            var settings = UserSettings.CreateDefault();
            settings.RememberSettings = true;
            settings.UiScalePercent = 0.65;
            PortableSettingsSaveResult saved = PortableSettingsStore.ApplyPersistence(settings, temp, new AppLogger());
            Check.True(saved.Persisted && saved.Warning == null, "预置 .tmp 硬链接时正常保存仍应成功：" + saved.Warning);
            Check.Equal(victim1Content, File.ReadAllText(victim1, Encoding.UTF8), "预置 .tmp 硬链接的 victim 内容不得被覆盖");
            string configPath = Path.Combine(temp, PortableSettingsStore.FileName);
            Check.True(File.Exists(configPath), "配置应写入程序旁 portable-settings.json");
            Check.Equal(0.65, PortableSettingsStore.LoadOrDefault(temp, new AppLogger()).UiScalePercent, "保存后可回读新配置");
            Check.Equal(0, Directory.GetFiles(temp, PortableSettingsStore.FileName + ".*.tmp").Length, "保存后不应残留唯一临时文件");
            Check.True(File.Exists(fixedTmp), "旧固定 .tmp 链接不应被当成临时文件写入或删除");

            // 目标本身是预先放置的硬链接：Move 替换目录项，不写穿 victim。
            string victim2 = Path.Combine(temp, "victim2.txt");
            const string victim2Content = "ORIGINAL-VICTIM-CONTENT-2";
            File.WriteAllText(victim2, victim2Content, new UTF8Encoding(false));
            File.Delete(configPath);
            Check.True(CreateHardLinkW(configPath, victim2, IntPtr.Zero),
                "创建目标硬链接失败，Win32 错误码 " + Marshal.GetLastWin32Error());

            var settings2 = UserSettings.CreateDefault();
            settings2.RememberSettings = true;
            settings2.UiScalePercent = 0.75;
            PortableSettingsSaveResult saved2 = PortableSettingsStore.ApplyPersistence(settings2, temp, new AppLogger());
            Check.True(saved2.Persisted && saved2.Warning == null, "目标为硬链接时正常保存仍应成功：" + saved2.Warning);
            Check.Equal(victim2Content, File.ReadAllText(victim2, Encoding.UTF8), "目标硬链接的 victim 内容不得被覆盖");
            Check.Equal(0.75, PortableSettingsStore.LoadOrDefault(temp, new AppLogger()).UiScalePercent, "目标硬链接被目录项替换后应读到新配置");
            Check.Equal(0, Directory.GetFiles(temp, PortableSettingsStore.FileName + ".*.tmp").Length, "替换后不应残留唯一临时文件");

            // Remember=false 仍删除正常配置文件且不写盘。
            settings2.RememberSettings = false;
            PortableSettingsSaveResult removed = PortableSettingsStore.ApplyPersistence(settings2, temp, new AppLogger());
            Check.False(removed.Persisted, "取消记住设置不写盘");
            Check.True(removed.Warning == null, "正常删除旧配置不应有警告");
            Check.False(File.Exists(configPath), "取消记住设置后应删除旧配置");
            Check.Equal(victim2Content, File.ReadAllText(victim2, Encoding.UTF8), "删除配置不影响 victim");
        }
        finally
        {
            TryDeleteDirectory(temp);
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLinkW(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);

    // =====================================================================
    // SEC-07：SettingsValidator 对空 Shortcuts 返回校验错误而非 NRE
    // =====================================================================
    private static void TestAuditSettingsValidatorNull()
    {
        SettingsValidationResult nullCandidate = SettingsValidator.Validate(null);
        Check.False(nullCandidate.IsValid, "null 设置对象应校验失败");
        Check.True(nullCandidate.Settings == null && nullCandidate.Errors.Count > 0, "null 设置对象应返回错误说明");

        SettingsValidationResult nullShortcuts;
        try
        {
            nullShortcuts = SettingsValidator.Validate(new UserSettings { Shortcuts = null! });
        }
        catch (Exception ex)
        {
            throw new Exception("Shortcuts=null 不应抛出异常：" + ex.GetType().Name + ": " + ex.Message);
        }

        Check.False(nullShortcuts.IsValid, "Shortcuts=null 应校验失败");
        Check.True(nullShortcuts.Settings == null, "Shortcuts=null 不应返回归一化设置");
        Check.True(nullShortcuts.Errors.Any(e => e.Contains("快捷键", StringComparison.Ordinal)), "Shortcuts=null 应返回快捷键校验错误");

        // 单个快捷键字段为 null 同样只返回错误、不抛异常。
        SettingsValidationResult nullHotkey = SettingsValidator.Validate(new UserSettings
        {
            Shortcuts = new ShortcutSettings { MapPanel = null!, GhostQuery = "Ctrl+F7" },
        });
        Check.False(nullHotkey.IsValid, "快捷键字段为 null 应校验失败");
        Check.True(nullHotkey.Errors.Count > 0, "快捷键字段为 null 应有错误说明");

        SettingsValidationResult valid = SettingsValidator.Validate(UserSettings.CreateDefault());
        Check.True(valid.IsValid && valid.Settings != null, "正常默认设置校验语义保持不变");
    }

    // =====================================================================
    // SEC-02：AppLogger 保留完整异常并格式化为多行文本
    // =====================================================================
    private static void TestAuditAppLoggerException()
    {
        var logger = new AppLogger();
        logger.Info("普通信息");
        logger.Warn("普通警告");
        Exception inner = CaptureException(() => ThrowInner());
        Exception outer = CaptureException(() => ThrowOuter(inner));
        logger.Error("审计日志异常", outer);

        IReadOnlyList<LogEntry> snapshot = logger.Snapshot();
        Check.Equal(3, snapshot.Count, "应保存 3 条日志");
        LogEntry error = snapshot[2];
        Check.Equal("ERROR", error.Level, "错误日志级别");
        Check.Equal("审计日志异常", error.Message, "错误日志消息");
        Check.Contains("ArgumentException", error.ExceptionType ?? string.Empty, "保存完整异常类型");
        Check.Equal("outer-boom", error.ExceptionMessage ?? string.Empty, "保存异常消息");
        Check.True(!string.IsNullOrWhiteSpace(error.StackTrace), "保存异常堆栈");
        Check.Contains("AuditSecurityTests", error.StackTrace ?? string.Empty, "堆栈应包含抛出位置");
        Check.Contains("InvalidOperationException", error.InnerException ?? string.Empty, "保存内部异常类型");
        Check.Contains("inner-boom", error.InnerException ?? string.Empty, "保存内部异常消息");

        string formatted = AppLogger.FormatEntry(error);
        Check.Contains("异常类型", formatted, "格式化文本包含异常类型标签");
        Check.Contains("异常消息", formatted, "格式化文本包含异常消息标签");
        Check.Contains("堆栈", formatted, "格式化文本包含堆栈标签");
        Check.Contains("内部异常", formatted, "格式化文本包含内部异常标签");
        Check.Contains("outer-boom", formatted, "格式化文本包含外层异常消息");
        Check.Contains("inner-boom", formatted, "格式化文本包含内部异常消息");
        Check.True(formatted.Contains('\n'), "格式化异常文本应为多行");

        IReadOnlyList<LogEntry> recentTwo = logger.Recent(2);
        Check.Equal(2, recentTwo.Count, "Recent(2) 返回最近 2 条");
        Check.Equal("WARN", recentTwo[0].Level, "Recent 按时间从旧到新");
        Check.Equal("ERROR", recentTwo[1].Level, "Recent 最后一条为最新");
        Check.Equal(0, logger.Recent(0).Count, "Recent(0) 返回空");
        string recentText = logger.FormatRecent(1);
        Check.Contains("审计日志异常", recentText, "FormatRecent(1) 包含最近错误");
        Check.Contains("inner-boom", recentText, "FormatRecent(1) 包含内部异常");

        Check.True(logger.HasErrors, "HasErrors 应检测到错误日志");

        // 纯内存上限 500 条：超出后仅保留最新 500 条。
        var capped = new AppLogger();
        for (int i = 0; i < 520; i++)
        {
            capped.Info("上限测试-" + i);
        }

        IReadOnlyList<LogEntry> cappedSnapshot = capped.Snapshot();
        Check.Equal(500, cappedSnapshot.Count, "内存日志最多保留 500 条");
        Check.Equal("上限测试-20", cappedSnapshot[0].Message, "超出上限应丢弃最旧日志");
        Check.Equal("上限测试-519", cappedSnapshot[^1].Message, "保留最新日志");
    }

    private static Exception CaptureException(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            return ex;
        }

        throw new Exception("预期抛出异常但未抛出");
    }

    private static void ThrowInner() => throw new InvalidOperationException("inner-boom");

    private static void ThrowOuter(Exception inner) => throw new ArgumentException("outer-boom", inner);

    private static void WriteUtf8(string path, string content) =>
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
