using BaseLib.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Patches.Events;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Multiplayer;

/// <summary>
/// 原版只传选项下标。吟唱前后「离开」下标相同，必须随选择一起传递点击时看到的版本。使用原版房间缓冲和可靠广播，玩家身份取自连接，不由消息指定。
/// </summary>
public sealed class WongoLeaveMessage : ICustomTargetedMessage
{
    public RunLocation Location { get; set; }
    public bool Quiet { get; set; }
    public bool ShouldBroadcast => true;
    public bool IsRewardMessage => false;
    
    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteBool(Quiet);
    }
    
    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        Quiet = reader.ReadBool();
    }
    
    public void HandleMessage(ulong senderId)
    {
        var run = RunManager.Instance;
        if (run.RunLocationTargetedBuffer.CurrentLocation != Location) return;
        WelcomeToWongosPatch.ReceiveLeave(run.EventSynchronizer, senderId, Quiet);
    }
}