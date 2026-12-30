using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using GhostOverlay.Models;

namespace GhostOverlay.Services;

internal sealed record PortableSettingsSaveResult(bool Persisted, string? Warning);

/// <summary>
/// 便携配置：仅当用户勾选“记住设置”并保存时写入程序所在目录旁的 portable-settings.json。
/// 不写注册表、AppData 或系统目录；写入失败不抛异常，设置仍在本次运行内存中生效。
/// </summary>
internal static class PortableSettingsStore
{
    public const string FileName = "portable-settings.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static string GetConfigPath(string? baseDirectory = null) =>
        Path.Combine(string.IsNullOrWhiteSpace(baseDirectory) ? AppContext.BaseDirectory : baseDirectory, FileName);

    public static UserSettings LoadOrDefault(string? baseDirectory, AppLogger? logger = null)
    {
        string path = GetConfigPath(baseDirectory);
        if (!File.Exists(path))
        {
            return UserSettings.CreateDefault();
        }

        try
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            PersistedSettings? stored = JsonSerializer.Deserialize<PersistedSettings>(json, JsonOptions);
            if (stored == null)
            {
                logger?.Warn($"便携配置 {FileName} 内容为空，使用默认设置。");
                return UserSettings.CreateDefault();
            }

            UserSettings candidate = stored.ToSettings();
            candidate.RememberSettings = true;
            SettingsValidationResult result = SettingsValidator.Validate(candidate);
            if (!result.IsValid || result.Settings == null)
            {
                logger?.Warn($"便携配置 {FileName} 校验失败，使用默认设置：{string.Join("；", result.Errors)}");
                return UserSettings.CreateDefault();
            }

            result.Settings.RememberSettings = true;
            logger?.Info($"已读取程序旁便携配置 {FileName}（界面大小 {UiScale.Format(result.Settings.UiScalePercent)}）。");
            return result.Settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            logger?.Warn($"读取便携配置 {FileName} 失败，使用默认设置：{ex.Message}");
            return UserSettings.CreateDefault();
        }
    }

    /// <summary>
    /// 保存或清除程序旁便携配置：RememberSettings=false 时不写盘（并尽力删除旧的便携配置）。
    /// 任何写入失败都只返回警告，由调用方继续使用内存设置。
    /// </summary>
    public static PortableSettingsSaveResult ApplyPersistence(UserSettings settings, string? baseDirectory = null, AppLogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        string path = GetConfigPath(baseDirectory);

        if (!settings.RememberSettings)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                string warning = $"未能删除旧的便携配置，但本次设置仍仅在内存生效：{ex.Message}";
                logger?.Warn(warning);
                return new PortableSettingsSaveResult(false, warning);
            }

            return new PortableSettingsSaveResult(false, null);
        }

        try
        {
            string? directory = Path.GetDirectoryName(path);
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                throw new DirectoryNotFoundException("程序所在目录不存在。");
            }

            string json = JsonSerializer.Serialize(PersistedSettings.FromSettings(settings), JsonOptions);
            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tempPath, path, overwrite: true);
            logger?.Info($"已写入程序旁便携配置 {FileName}（界面大小 {UiScale.Format(settings.UiScalePercent)}）。");
            return new PortableSettingsSaveResult(true, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or JsonException)
        {
            try
            {
                string tempPath = path + ".tmp";
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // 清理临时文件失败不影响内存回退。
            }

            string warning = $"便携配置写入失败，设置仅在本次运行内存中生效：{ex.Message}";
            logger?.Warn(warning);
            return new PortableSettingsSaveResult(false, warning);
        }
    }

    /// <summary>持久化 DTO：固定字段集合，便于人工核对；不包含任何隐藏对局信息。</summary>
    internal sealed class PersistedSettings
    {
        public int SchemaVersion { get; set; } = 1;

        public ShortcutSettings Shortcuts { get; set; } = new();

        public MapPanelActivationMode MapPanelMode { get; set; } = MapPanelActivationMode.Toggle;

        public double UiScalePercent { get; set; } = UiScale.DefaultPercent;

        public bool LinkPanelScale { get; set; } = true;

        public double MapPanelScalePercent { get; set; } = UiScale.DefaultPercent;

        public double GhostPanelScalePercent { get; set; } = UiScale.DefaultPercent;

        public bool RememberSettings { get; set; } = true;

        public static PersistedSettings FromSettings(UserSettings settings) => new()
        {
            SchemaVersion = 1,
            Shortcuts = settings.Shortcuts.Clone(),
            MapPanelMode = settings.MapPanelMode,
            UiScalePercent = settings.UiScalePercent,
            LinkPanelScale = settings.LinkPanelScale,
            MapPanelScalePercent = settings.MapPanelScalePercent,
            GhostPanelScalePercent = settings.GhostPanelScalePercent,
            RememberSettings = true,
        };

        public UserSettings ToSettings() => new()
        {
            Shortcuts = Shortcuts?.Clone() ?? new ShortcutSettings(),
            MapPanelMode = MapPanelMode,
            UiScalePercent = UiScalePercent,
            LinkPanelScale = LinkPanelScale,
            MapPanelScalePercent = MapPanelScalePercent,
            GhostPanelScalePercent = GhostPanelScalePercent,
            RememberSettings = true,
        };
    }
}
