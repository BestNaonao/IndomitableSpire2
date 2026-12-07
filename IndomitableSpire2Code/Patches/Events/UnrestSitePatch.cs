using System.Runtime.CompilerServices;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using IndomitableSpire2.IndomitableSpire2Code.Enchantments;
using IndomitableSpire2.IndomitableSpire2Code.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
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
            !owner.Deck.Cards.Any(OldwoodEmberEnchantment.IsDurableAircraft)) return;
        
        var option = new EventOption(__instance, () => Sample(__instance, owner), OptionKey, 
            HoverTipFactory.FromRelic<LastKindling>());
        __result = [.. __result, option];
    }
    
    private static async Task Sample(UnrestSite unrestSite, Player owner)
    {
        await RelicCmd.Obtain<LastKindling>(owner);
        SetEventFinished(unrestSite, new LocString(unrestSite.LocTable, EndingKey));
    }
    
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetEventFinished")] // 高性能地获取私有方法
    private static extern void SetEventFinished(EventModel instance, LocString description);
}