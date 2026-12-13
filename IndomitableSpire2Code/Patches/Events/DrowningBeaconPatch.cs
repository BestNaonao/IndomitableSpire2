using System.Runtime.CompilerServices;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Relics;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Events;

[HarmonyPatch(typeof(DrowningBeacon), "GenerateInitialOptions")]
public static class DrowningBeaconPatch
{
    private const string OptionKey = "DROWNING_BEACON.pages.INITIAL.options.INDOMITABLE_RETRIEVE";
    private const string EndingKey = "DROWNING_BEACON.pages.INDOMITABLE_RETRIEVE.description";
    
    [HarmonyPostfix]
    private static void Postfix(DrowningBeacon __instance, ref IReadOnlyList<EventOption> __result)
    {
        if (__instance.Owner is not { Character: Indomitable } owner || !owner.Deck.Cards.Any(CanRetrieve))
            return;
        var option = new EventOption(__instance, () => Retrieve(__instance, owner), OptionKey,
            HoverTipFactory.FromRelic<FresnelLens>());
        __result = [.. __result, option];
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
            SetInitialEventState(beacon, false);
            return;
        }
        await CardPileCmd.RemoveFromDeck(card);
        await RelicCmd.Obtain<FresnelLens>(owner);
        SetEventFinished(beacon, new LocString(beacon.LocTable, EndingKey));
    }
    
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetInitialEventState")]
    private static extern void SetInitialEventState(EventModel instance, bool isPreFinished);
    
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetEventFinished")]
    private static extern void SetEventFinished(EventModel instance, LocString description);
}