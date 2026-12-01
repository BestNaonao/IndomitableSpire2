using IndomitableSpire2.IndomitableSpire2Code.Configuration;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace IndomitableSpire2.IndomitableSpire2Code.Multiplayer;

/// <summary>与 LobbyBeginRunMessage 共用可靠有序通道，由房主在原版开局包之前发送。</summary>
public struct RunSettingsMessage(string seed, RunSettings settings) : INetMessage
{
    public string Seed { get; private set; } = seed; // 关联的局种子，用于校验消息的时效性和匹配度。
    public RunSettings Settings { get; private set; } = settings; // 携带的设置快照信息
    
    public readonly bool ShouldBroadcast => false; // 不自动广播给所有人，由 NetService 根据逻辑定向发送给客户端。
    public readonly bool ShouldBuffer => true; // 网络缓存
    public readonly NetTransferMode Mode => NetTransferMode.Reliable; // 可靠传输
    public readonly LogLevel LogLevel => LogLevel.VeryDebug; // 日志降级
    
    public readonly void Serialize(PacketWriter writer)
    {
        writer.WriteString(Seed);
        writer.WriteBool(Settings.ImplacableEnabled);
        writer.WriteBool(Settings.HydrangeaTeaPartyEnabled);
    }
    
    public void Deserialize(PacketReader reader)
    {
        Seed = reader.ReadString();
        Settings = new RunSettings(reader.ReadBool(), reader.ReadBool());
    }
}