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
    private const string RestKey = "WELLSPRING.pages.INDOMITABLE_BATHE.description";
    private const string WakeKey = "WELLSPRING.pages.INDOMITABLE_BATHE_WAKE.description";
    private const int Heal = 10;
    
    [HarmonyPostfix]
    private static void Postfix(Wellspring __instance, ref IReadOnlyList<EventOption> __result)
    {
        if (__instance.Owner is not { Character: Indomitable } owner) return;
        EventOptionHelper.ReplaceFirst(ref __result, static option => option is { TextKey: BatheKey, IsLocked: false }, 
            bathe => 
            {
                // 沿用原版标题、历史记录键和愧疚的悬浮提示，只替换本次事件的描述和结算。
                var description = new LocString(__instance.LocTable, DescriptionKey);
                description.Add("Heal", Heal);
                return new EventOption(__instance, () => Bathe(__instance, owner),
                    bathe.Title, description, bathe.TextKey, bathe.HoverTips);
        });
    }
    
    private static async Task Bathe(Wellspring wellspring, Player owner)
    {
        await CreatureCmd.Heal(owner.Creature, Heal);
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1);
        var cards = await CardSelectCmd.FromDeckForRemoval(owner, prefs);
        await CardPileCmd.RemoveFromDeck(cards.ToList());
        var curses = Enumerable.Repeat(ModelDb.Card<Guilty>(), wellspring.DynamicVars["BatheCurses"].IntValue);
        await CardPileCmd.AddCursesToDeck(curses, owner);
        EventOptionHelper.ShowEnding(wellspring, RestKey, WakeKey);
    }
}