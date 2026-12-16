using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Events;

[HarmonyPatch(typeof(PotionCourier), "GenerateInitialOptions")]
public static class PotionCourierPatch
{
    private const string OptionKey = "POTION_COURIER.pages.INITIAL.options.INDOMITABLE_WALK_AWAY";
    private const string EndingKey = "POTION_COURIER.pages.INDOMITABLE_WALK_AWAY.description";
    
    [HarmonyPostfix]
    private static void Postfix(PotionCourier __instance, ref IReadOnlyList<EventOption> __result)
    {
        // 只要玩家是不挠，就添加选项，如果不满足有可变化的牌的条件，则添加一个被锁住的选项
        if (__instance.Owner is not { Character: Indomitable } owner) return;
        var tip = HoverTipFactory.Static(StaticHoverTip.Transform);
        var option = owner.Deck.Cards.Any(CanTransform)
            ? new EventOption(__instance, () => WalkAway(__instance, owner), OptionKey, tip)
            : EventOptionHelper.Locked(__instance, OptionKey, tip);
        EventOptionHelper.Append(ref __result, option);
    }
    
    // 与 FromDeckForTransformation 的候选条件一致。
    private static bool CanTransform(CardModel card) => card.Type != CardType.Quest && card.IsTransformable;
    
    private static async Task WalkAway(PotionCourier courier, Player owner)
    {
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, 1);
        var card = (await CardSelectCmd.FromDeckForTransformation(owner, prefs)).FirstOrDefault();
        if (card == null || card.Pile != owner.Deck || !CanTransform(card))
        {
            EventOptionHelper.RefreshInitialOptions(courier);
            return;
        }
        await CardCmd.TransformToRandom(card, courier.Rng, CardPreviewStyle.EventLayout);
        EventOptionHelper.ShowEnding(courier, EndingKey);
    }
}