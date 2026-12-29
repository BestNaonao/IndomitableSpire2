using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Cards.Others;
using IndomitableSpire2.IndomitableSpire2Code.Cards.Rares;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using IndomitableSpire2.IndomitableSpire2Code.Rewards;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Events;

[HarmonyPatch(typeof(DoorsOfLightAndDark), "GenerateInitialOptions")]
public static class DoorsOfLightAndDarkPatch
{
    private const string LightKey = "DOORS_OF_LIGHT_AND_DARK.pages.INITIAL.options.LIGHT";
    private const string DescriptionKey = "DOORS_OF_LIGHT_AND_DARK.pages.INITIAL.options.INDOMITABLE_LIGHT.description";
    private const string EndingKey = "DOORS_OF_LIGHT_AND_DARK.pages.INDOMITABLE_LIGHT.description";
    private const int Heal = 10;
    
    [HarmonyPostfix]
    private static void Postfix(DoorsOfLightAndDark __instance, ref IReadOnlyList<EventOption> __result)
    {
        if (__instance.Owner is not { Character: Indomitable } owner) return;
        EventOptionHelper.ReplaceFirst(ref __result, static option => option is { TextKey: LightKey, IsLocked: false },
            light =>
            {
                // 只看本人的永久牌组。描述、悬浮提示和结算共用同一次判断，领牌后不再重判。
                var healInstead = owner.Deck.Cards.Any(card => card is IllustriousAegis or SororalUnity);
                var description = new LocString(__instance.LocTable, DescriptionKey);
                description.Add("HealInstead", healInstead);
                description.Add("Heal", Heal);
                description.Add("Card", ModelDb.Card<IllustriousAegis>().Title);
                var tips = healInstead ? light.HoverTips
                    : light.HoverTips.Concat(HoverTipFactory.FromCardWithCardHoverTips<IllustriousAegis>());
                return new EventOption(__instance, () => Light(__instance, owner, healInstead),
                    light.Title, description, light.TextKey, tips);
            });
    }
    
    private static async Task Light(DoorsOfLightAndDark doors, Player owner, bool healInstead)
    {
        // 保留原版光之门的升级顺序。没有可升级的牌时，仍结算附加效果。
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1);
        var card = (await CardSelectCmd.FromDeckForUpgrade(owner, prefs)).FirstOrDefault();
        if (card != null) CardCmd.Upgrade(card);
        // 继续分支治疗或获得卡牌
        if (healInstead)
            await CreatureCmd.Heal(owner.Creature, Heal);
        else
            await RewardsCmd.OfferCustom(owner, [new SingleCardReward<IllustriousAegis>(owner)]);
        var ending = new LocString(doors.LocTable, EndingKey);
        ending.Add("HealInstead", healInstead);
        EventOptionHelper.SetEventFinished(doors, ending);
    }
}