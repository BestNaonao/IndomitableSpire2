using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using IndomitableSpire2.IndomitableSpire2Code.Patches.Keywords;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Events;

[HarmonyPatch(typeof(StoneOfAllTime), "GenerateInitialOptions")]
public static class StoneOfAllTimePatch
{
    private const string OptionKey = "STONE_OF_ALL_TIME.pages.INITIAL.options.INDOMITABLE_LEAN_BACK";
    private const string EndingKey = "STONE_OF_ALL_TIME.pages.INDOMITABLE_LEAN_BACK.description";
    private const int CardCount = 2;
    private const decimal HealRatio = 0.10m;
    
    [HarmonyPostfix]
    private static void Postfix(StoneOfAllTime __instance, ref IReadOnlyList<EventOption> __result)
    {
        if (__instance.Owner is not { Character: Indomitable } owner) return;
        // 与螺旋漩涡的 Heal.IntValue 一样舍去小数。展示和结算使用同一个整数。
        var heal = (int)(owner.Creature.MaxHp * HealRatio);
        var tip = HoverTipFactory.FromKeyword(CardKeyword.Eternal);
        var option = CanRest(owner)
            ? new EventOption(__instance, () => Rest(__instance, owner, heal), OptionKey, tip)
            : EventOptionHelper.Locked(__instance, OptionKey, tip);
        option.Description.Add("Heal", heal);
        option.Description.Add("Amount", CardCount);
        EventOptionHelper.Append(ref __result, option);
    }
    
    private static bool CanMark(CardModel card) => !card.Keywords.Contains(CardKeyword.Eternal);
    
    // 必须有两张卡牌可以添加“永恒”
    private static bool CanRest(Player owner) => owner.Deck.Cards.Where(CanMark).Take(CardCount).Count() == CardCount;
    
    private static async Task Rest(StoneOfAllTime stone, Player owner, int heal)
    {
        // 原版选牌在候选不足时会全部选中。先核对代价，避免刷新选项后反复治疗。
        if (!CanRest(owner))
        {
            EventOptionHelper.RefreshInitialOptions(stone);
            return;
        }
        await CreatureCmd.Heal(owner.Creature, heal);
        var prefs = new CardSelectorPrefs(new LocString(stone.LocTable, OptionKey + ".prompt"), CardCount);
        var cards = (await CardSelectCmd.FromDeckGeneric(owner, prefs, CanMark)).ToList();
        foreach (var card in cards) card.GrantPermanentKeyword(PermanentKeywordGrant.StoneEternal);
        CardCmd.Preview(cards, style: CardPreviewStyle.EventLayout);
        EventOptionHelper.ShowEnding(stone, EndingKey);
    }
}