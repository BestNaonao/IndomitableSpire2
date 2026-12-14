using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using IndomitableSpire2.IndomitableSpire2Code.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Events;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Events;

[HarmonyPatch(typeof(UnrestSite), "GenerateInitialOptions")]
public static class UnrestSitePatch
{
    private const string OptionKey = "UNREST_SITE.pages.INITIAL.options.INDOMITABLE_SAMPLE";
    private const string EndingKey = "UNREST_SITE.pages.INDOMITABLE_SAMPLE.description";
    
    [HarmonyPostfix]
    private static void Postfix(UnrestSite __instance, ref IReadOnlyList<EventOption> __result)
    {
        if (__instance.Owner is not { Character: Indomitable } owner ||
            !owner.Deck.Cards.Any(c => c.IsDurableAircraft())) return;
        var option = new EventOption(__instance, () => Sample(__instance, owner), OptionKey,
            HoverTipFactory.FromRelic<LastKindling>());
        EventOptionHelper.Append(ref __result, option);
    }
    
    private static async Task Sample(UnrestSite unrestSite, Player owner)
    {
        await RelicCmd.Obtain<LastKindling>(owner);
        EventOptionHelper.ShowEnding(unrestSite, EndingKey);
    }
}