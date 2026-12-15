using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using IndomitableSpire2.IndomitableSpire2Code.Patches.Keywords;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Aircraft;

/// <summary>
/// 战斗结束时，为消耗牌堆中所有舰载机对应的牌组版本添加虚无。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCombatEnd))]
public static class AircraftDeckEtherealPatch
{
    [HarmonyPostfix]
    public static void Postfix(ICombatState combatState, ref Task __result)
    {
        // 保持在原版战斗结束流程的 await 链中，并在战斗牌堆清空和战后存档之前修改 Deck。
        __result = ApplyEtherealAfterHooks(__result, combatState);
    }
    
    private static async Task ApplyEtherealAfterHooks(Task originalTask, ICombatState combatState)
    {
        await originalTask;
        var deckCards = combatState.Players
            .SelectMany(player => player.PlayerCombatState?.ExhaustPile.Cards ?? [])
            .Where(card => card.IsCarrierAircraft())
            .Select(card => card.DeckVersion)
            .OfType<CardModel>()
            .Where(card => card.Pile?.Type == PileType.Deck)
            .Distinct()
            .ToList();
        foreach (var deckCard in deckCards) deckCard.GrantPermanentKeyword(PermanentKeywordGrant.AircraftEthereal);
    }
}