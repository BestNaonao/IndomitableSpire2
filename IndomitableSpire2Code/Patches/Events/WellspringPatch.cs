using System.Runtime.CompilerServices;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Events;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Events;

[HarmonyPatch(typeof(Wellspring), "GenerateInitialOptions")]
public static class WellspringPatch
{
    private const string BatheKey = "WELLSPRING.pages.INITIAL.options.BATHE";
    private const string DescriptionKey = "WELLSPRING.pages.INITIAL.options.INDOMITABLE_BATHE.description";
    private const string EndingKey = "WELLSPRING.pages.INDOMITABLE_BATHE.description";
    private const int Heal = 10;
    
    [HarmonyPostfix]
    private static void Postfix(Wellspring __instance, ref IReadOnlyList<EventOption> __result)
    {
        if (__instance.Owner is not { Character: Indomitable } owner) return;
        var options = __result.ToList();
        var index = options.FindIndex(option => option is { TextKey: BatheKey, IsLocked: false });
        if (index < 0) return;
        // 沿用原版标题、历史记录键和愧疚的悬浮提示，只替换本次事件的描述和结算。
        var bathe = options[index];
        var description = new LocString(__instance.LocTable, DescriptionKey);
        description.Add("Heal", Heal);
        options[index] = new EventOption(__instance, () => Bathe(__instance, owner),
            bathe.Title, description, bathe.TextKey, bathe.HoverTips);
        __result = options;
    }
    
    private static async Task Bathe(Wellspring wellspring, Player owner)
    {
        await CreatureCmd.Heal(owner.Creature, Heal);
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1);
        var cards = await CardSelectCmd.FromDeckForRemoval(owner, prefs);
        await CardPileCmd.RemoveFromDeck(cards.ToList());
        var curses = Enumerable.Repeat(ModelDb.Card<Guilty>(), wellspring.DynamicVars["BatheCurses"].IntValue);
        await CardPileCmd.AddCursesToDeck(curses, owner);
        SetEventFinished(wellspring, new LocString(wellspring.LocTable, EndingKey));
    }
    
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetEventFinished")]
    private static extern void SetEventFinished(EventModel instance, LocString description);
}