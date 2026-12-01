using System.Runtime.CompilerServices;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Configuration;
using IndomitableSpire2.IndomitableSpire2Code.Events;
using IndomitableSpire2.IndomitableSpire2Code.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches;

[HarmonyPatch]
internal static class RunSettingsPatches
{
    // 大厅级别的临时状态容器。仅用于客机在“加入大厅”到“正式开始游戏”这段窗口期暂存数据。
    private sealed class LobbySettings(StartRunLobby lobby)
    {
        // 按 Seed 缓存设置。大厅中可能多次生成种子，错误种子的包不能占用正确种子的位置，杜绝缓存错位。
        public Dictionary<string, RunSettings> BySeed { get; } = new(StringComparer.Ordinal);
        
        // 客户端接受消息时的处理函数，只接受主机端发来的消息，拒绝客户端伪造。
        public void Receive(RunSettingsMessage message, ulong senderId)
        {
            if (lobby.NetService is INetClientGameService client && client.NetClient?.HostNetId == senderId)
                BySeed.TryAdd(message.Seed, message.Settings);
        }
    }
    
    private static readonly ConditionalWeakTable<StartRunLobby, LobbySettings> Lobbies = new(); // 绑定临时的大厅设置
    
    // 客机加入大厅初始化前，注册 RunSettingsMessage 消息，注册后开始监听。InitializeFromMessage 的参数和语境保证只有客机会调用。
    [HarmonyPrefix, HarmonyPatch(typeof(StartRunLobby), nameof(StartRunLobby.InitializeFromMessage))]
    private static void JoinLobby(StartRunLobby __instance)
    {
        var pending = new LobbySettings(__instance);
        if (Lobbies.TryAdd(__instance, pending))
            __instance.NetService.RegisterMessageHandler<RunSettingsMessage>(pending.Receive);
    }
    
    // 拦截主机点击“开始游戏”的方法
    [HarmonyPrefix, HarmonyPatch(typeof(StartRunLobby), "BeginRunForAllPlayers")]
    private static void SendHostSettings(StartRunLobby __instance, string seed, bool ____isBeginningRun)
    {
        if (__instance.NetService.Type != NetGameType.Host || ____isBeginningRun) return;
        var pending = Lobbies.GetValue(__instance, static lobby => new LobbySettings(lobby));
        if (!pending.BySeed.TryGetValue(seed, out var settings))
        {
            // 如果字典中没有此 Seed 的设置，则从当前的全局配置中抓取一份快照，并加入字典
            settings = RunSettings.Capture();
            pending.BySeed.Add(seed, settings);
        }
        // 由主机负责通知其他所有客机本局游戏的游戏运行内容设置。
        __instance.NetService.SendMessage(new RunSettingsMessage(seed, settings));
    }
    
    // 拦截多人游戏实际开始构建 RunState 的方法
    [HarmonyPrefix, HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpNewMultiplayer))]
    private static void StartMultiplayer(RunState state, StartRunLobby lobby)
    {
        // 从当前大厅对应的缓存中读取实际种子（已杜绝网络消息不确定性的精准绑定）对应的设置，如果读不到说明状态不同步。
        if (!Lobbies.TryGetValue(lobby, out var pending) ||
            !pending.BySeed.TryGetValue(state.Rng.StringSeed, out var settings))
            throw new InvalidDataException("Missing host run settings or mismatched start seed.");
        // 校验通过，将缓存的设置绑定到游戏运行状态实例，后续交给存档系统保存。
        settings.Attach(state);
    }
    
    // 拦截大厅清理方法
    [HarmonyPrefix, HarmonyPatch(typeof(StartRunLobby), nameof(StartRunLobby.CleanUp))]
    private static void LeaveLobby(StartRunLobby __instance)
    {
        if (!Lobbies.TryGetValue(__instance, out var pending)) return;
        if (__instance.NetService.Type == NetGameType.Client) // 客机必须注销消息监听，避免内存泄漏和幽灵回调
            __instance.NetService.UnregisterMessageHandler<RunSettingsMessage>(pending.Receive);
        Lobbies.Remove(__instance); // 移除，允许垃圾回收
    }
    
    // 拦截单机游戏开始构建 RunState 的方法，直接简单抓拍全局配置并绑定即可。
    [HarmonyPrefix, HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpNewSingleplayer))]
    private static void StartSingleplayer(RunState state) => RunSettings.Capture().Attach(state);
    
    // 原版在所有事件都已访问后会直接取队列下一项，绕过 IsAllowed。生成时移除才能涵盖重复遭遇。
    [HarmonyPostfix, HarmonyPatch(typeof(ActModel), nameof(ActModel.GenerateRooms), [typeof(RunState)])]
    private static void RemoveDisabledEvent(ActModel __instance, RunState runState)
    {
        if (!RunSettings.For(runState).HydrangeaTeaPartyEnabled)
            __instance.GetRoomsDebug().events.RemoveAll(e => e is HydrangeaTeaParty);
    }
}