using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using IndomitableSpire2.IndomitableSpire2Code.Registries;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Rooms;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches;

/// <summary>
/// 开战钩子中还没有可结束的回合。
/// 避免此时发送 PlayerEndedTurn 让屏幕外的结束回合按钮提前从 Hidden 变为 Disabled，首回合启用时便不会滑入的问题。
/// </summary>
[HarmonyPatch(typeof(PlayerCmd), nameof(PlayerCmd.EndTurn))]
internal static class PrematureEndTurnPatch
{
    [HarmonyPrefix]
    private static bool Prefix(Player player)
    {
        // 回合编号从 1 开始。Start 起就允许正常结束回合，包括回合内的自动出牌。
        // None 也会出现在敌方回合和额外回合交接时，死亡处理同样应走原版逻辑。
        var beforeFirstTurn =
            player is
            {
                PlayerCombatState: { TurnNumber: 1, Phase: PlayerTurnPhase.None },
                Creature: { IsAlive: true, CombatState.CurrentSide: CombatSide.Player }
            } && CombatManager.Instance.IsInProgress && CombatManager.Instance.PlayersTakingExtraTurn.Count == 0;
        return !beforeFirstTurn;
    }
}

/// <summary>
/// 建立战斗时，立刻重置特殊台词的注册表，并且给不挠添加 0 层干劲 Buff。
/// </summary>
[HarmonyPatch(typeof(CombatManager), nameof(CombatManager.SetUpCombat))]
public static class PatchCombatManagerSetUpCombat
{
    [HarmonyPostfix]
    public static void Postfix(CombatState state)
    {
        SpecialLinesPlaybackRegistry.Reset();
        // 此时，战斗大框架已搭建完毕，且所有玩家的 PlayerCombatState 已经成功初始化
        foreach (var player in state.Players)
        {
            if (player is { Character: Indomitable, Creature.IsAlive: true })
            {
                MainFile.Logger.Info("Harmony Patch: Indomitable's CombatState is fully populated. Initializing Motivation.");
                // 由于原方法是同步的，使用 RunSafely 是最规范的做法
                // 它会在主线程安全地将我们的异步初始化任务加入引擎队列
                TaskHelper.RunSafely(InitMotivation(player.Creature));
            }
        }
    }
    
    private static async Task InitMotivation(Creature creature)
    {
        // 先 +1，触发 AfterApplied 自动补齐底数，此时 Amount=2, 显示=1
        await PowerCmd.Apply<MotivationPower>(
            new ThrowingPlayerChoiceContext(), creature, 1, creature, null, silent: true);
        // 再 -1，触发正常的递减，此时 Amount=1, 显示=0。// 达到拥有能力图标且数字为 0 的状态，且绝对早于任何进房遗物的触发！
        await PowerCmd.Apply<MotivationPower>(
            new ThrowingPlayerChoiceContext(), creature, -1, creature, null, silent: true);
    }
}

/// <summary>
/// 房间重建时清除内存中的特殊台词标志，覆盖游戏内 Save & Load。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterRoomEntered))]
public static class SpecialLineRoomEnteredPatch
{
    [HarmonyPrefix]
    public static void Prefix(AbstractRoom room)
    {
        if (room is CombatRoom) SpecialLinesPlaybackRegistry.Reset();
    }
}

/// <summary>
/// 战斗结束时清除特殊台词标志，防止记录跨战斗残留。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCombatEnd))]
public static class SpecialLineCombatEndedPatch
{
    [HarmonyPrefix]
    public static void Prefix() => SpecialLinesPlaybackRegistry.Reset();
}