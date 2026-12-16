using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Relics;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Events;

[HarmonyPatch(typeof(DrowningBeacon), "GenerateInitialOptions")]
public static class DrowningBeaconPatch
{
    private const string OptionKey = "DROWNING_BEACON.pages.INITIAL.options.INDOMITABLE_RETRIEVE";
    private const string RetrieveKey = "DROWNING_BEACON.pages.INDOMITABLE_RETRIEVE.description";
    private const string ReturnKey = "DROWNING_BEACON.pages.INDOMITABLE_RETRIEVE_RETURN.description";
    
    [HarmonyPostfix]
    private static void Postfix(DrowningBeacon __instance, ref IReadOnlyList<EventOption> __result)
    {
        if (__instance.Owner is not { Character: Indomitable } owner) return;
        var tips = HoverTipFactory.FromRelic<FresnelLens>();
        var option = owner.Deck.Cards.Any(CanRetrieve)
            ? new EventOption(__instance, () => Retrieve(__instance, owner), OptionKey, tips)
            : EventOptionHelper.Locked(__instance, OptionKey, tips);
        EventOptionHelper.Append(ref __result, option);
    }
    
    private static bool CanRetrieve(CardModel card) => card.IsRemovable && card.IsDurableAircraft();
    
    private static async Task Retrieve(DrowningBeacon beacon, Player owner)
    {
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1);
        var cards = await CardSelectCmd.FromDeckForRemoval(owner, prefs, c => c.IsDurableAircraft());
        var card = cards.FirstOrDefault();
        // 选项生成后牌组仍可能变化。失去目标时重新生成选项，避免空手取得透镜。
        if (card == null || card.Pile != owner.Deck || !CanRetrieve(card))
        {
            EventOptionHelper.RefreshInitialOptions(beacon);
            return;
        }
        await CardPileCmd.RemoveFromDeck(card);
        await RelicCmd.Obtain<FresnelLens>(owner);
        EventOptionHelper.ShowEnding(beacon, RetrieveKey, ReturnKey);
    }
}