using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using BaseLib.Patches.Saves;
using MegaCrit.Sts2.Core.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Configuration;

/// <summary>按 RunState 保存的只读内容开关。相同种子也可以对应多局独立的游戏。</summary>
public sealed record RunSettings(
    [property: JsonRequired] bool ImplacableEnabled,
    [property: JsonRequired] bool HydrangeaTeaPartyEnabled)
{
    private static readonly ConditionalWeakTable<IRunState, RunSettings> Snapshots = new();
    // 向后兼容设计。如果读取的是旧版本存档（没有保存过此设置），则回退到默认值 (true, true)。
    private static readonly RunSettings LegacyDefaults = new(true, true);
    
    // 全局统一的获取入口，优先从内存快照中获取，如果不存在（如旧存档），则安全降级到默认
    public static RunSettings For(IRunState run) => For(run, out _);
    
    // 在获取快照的基础上，返回是否有对应这局游戏的记录。
    internal static RunSettings For(IRunState run, out bool hasSnapshot)
    {
        hasSnapshot = Snapshots.TryGetValue(run, out var settings);
        return settings ?? LegacyDefaults;
    }
    
    // 在开局时捕获一份配置快照
    internal static RunSettings Capture() => new(
        IndomitableConfiguration.EnableImplacable, IndomitableConfiguration.EnableHydrangeaTeaParty);
    
    // 将本设置记录实例绑定到指定 RunState 内存对象上
    internal void Attach(IRunState run) => Snapshots.Add(run, this);
    
    // 注册保存的序列化、反序列化逻辑
    internal static void RegisterSave() => ExtendedSaveTypes.RegisterSavedValue<IRunState, string>(
        "Indomitable.RunSettings.v1",
        run => JsonSerializer.Serialize(For(run)),
        (run, json) => (JsonSerializer.Deserialize<RunSettings>(json!)
            ?? throw new JsonException("Missing Indomitable run settings.")).Attach(run),
        (json, writer) => writer.WriteString(json), reader => reader.ReadString());
}