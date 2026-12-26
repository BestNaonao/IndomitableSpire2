using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using IndomitableSpire2.IndomitableSpire2Code.Patches;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;

namespace IndomitableSpire2.IndomitableSpire2Code.Commands;

public static class VersatileCardCmd
{
    /// <summary>仅从传入的选项中选择一个预览副本，不更改母卡或执行效果。</summary>
    public static async Task<CardModel?> ChoosePreview(PlayerChoiceContext choiceContext, Player player,
        CardModel source, IReadOnlyList<VersatileCardOption> options)
    {
        if (options.Count == 0) return null;
        var previews = options.Select(option => option.CreatePreview(source)).ToArray();
        // 原版 FromChooseACardScreen 界面最多容纳三个选项，超过三个选项就交给 FromSimpleGrid。
        return previews.Length <= 3
            ? await CardSelectCmd.FromChooseACardScreen(choiceContext, previews, player)
            : (await CardSelectCmd.FromSimpleGrid(choiceContext, previews, player,
                new CardSelectorPrefs(new LocString("gameplay_ui", "CHOOSE_CARD_HEADER"), 1)
                )).FirstOrDefault();
    }
    
    public static async Task<VersatileCardOption?> ChooseAndExecute(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card is not IVersatileCard card)
            throw new ArgumentException("The played card must implement IVersatileCard.", nameof(cardPlay));
        if (card.SelectedOption() is not { } option)
        {
            var options = card.GetAvailableOptions().ToArray();
            var selected = await ChoosePreview(choiceContext, cardPlay.Player, cardPlay.Card, options);
            // 只接受本次提供的选项。重放直接沿用首次选择。Id 相同即匹配。
            if (selected is not IVersatileCard { SelectedOptionId: { } selectedId }) return null;
            option = options.FirstOrDefault(candidate => candidate.Id == selectedId);
            if (option == null) return null;
            card.SelectVersatileOption(option.Id);
            NCard.FindOnTable(cardPlay.Card)?.UpdateVisuals(PileType.Play, CardPreviewMode.Normal);
            if (cardPlay.Card.Type == CardType.Power)
                await VersatilePowerFlyPatch.PlayPowerCardFlyVfx(cardPlay.Card);
        }
        // 首次执行时校验预先指定的选项，不满足条件则跳过本次效果。同次打出的重放沿用已选项，不重复检查资源条件。
        else if (cardPlay.IsFirstInSeries && !option.CanChoose(cardPlay.Card)) return null;
        
        await option.Execute(cardPlay.Card, choiceContext, cardPlay);
        return option;
    }
    
    /// <summary>在母卡离开打出区或新副本首次入堆时清除选项并刷新卡面。</summary>
    public static void ResetAfterPileChange(CardModel source)
    {
        if (source is IVersatileCard { SelectedOptionId: not null } versatile)
        {
            versatile.SelectVersatileOption(null);
            NCard.FindOnTable(source)?.UpdateVisuals(source.Pile?.Type ?? PileType.None, CardPreviewMode.Normal);
        }
    }
    
    /// <summary>在母卡升级时升级全部选项的变量；不增加母卡升级等级，也不处理母卡自身的耐久升级。</summary>
    public static void UpgradeVersatileOptions(CardModel source)
    {
        source.AssertMutable();
        if (source is IVersatileCard versatile)
            foreach (var option in versatile.CreateVersatileOptions()) option.Upgrade(source);
    }
}