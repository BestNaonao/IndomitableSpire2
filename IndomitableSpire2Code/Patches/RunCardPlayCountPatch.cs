using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches;

/// <summary>按牌组原件统计一次冒险中所有战斗的打出次数，独立于玩家持有的遗物。</summary>
[HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardPlayStarted))]
internal static class RunCardPlayCountPatch
{
    // 保留已有存档的字段名。复制、变化或临时生成的新牌不继承原件的统计。
    private static readonly SavedSpireField<CardModel, int> Plays = new(() => 0, "IndomitableSpire2_RunCardPlayCount");
    
    internal static int GetPlayCount(CardModel card) => Plays[card.DeckVersion ?? card];
    
    [HarmonyPostfix]
    private static void Record(CardPlay cardPlay)
    {
        // 战斗牌可能在队友之间转交，按牌组原件归属记账。
        if (cardPlay.Card.DeckVersion is { } original && original.Owner.Deck.Cards.Contains(original))
            Plays[original]++;
    }
}