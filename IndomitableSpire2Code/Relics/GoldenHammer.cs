using System.Runtime.CompilerServices;
using BaseLib.Patches.Localization;
using BaseLib.Utils;
using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Commands;
using IndomitableSpire2.IndomitableSpire2Code.Patches;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Nodes.Screens;

namespace IndomitableSpire2.IndomitableSpire2Code.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class GoldenHammer : IndomitableSpire2Relic, IIndomitableClickableModel
{
    // 存储预览界面的快照文本
    private static readonly ConditionalWeakTable<CardModel, string> SnapshotText = new();
    
    private CombatId? _lastOpeningCombat;
    
    // 在类加载时，订阅 BaseLib 的描述修改事件
    static GoldenHammer() => DescriptionOverrides.CustomizeDescriptionPost += AppendPlayCount;
    
    public override RelicRarity Rarity => RelicRarity.Event;
    
    public bool SynchronizeClick => false;
    
    // 右键点击时，展示统计面板
    public Task OnClick(PlayerChoiceContext? choiceContext, IndomitableClickContext clickContext)
    {
        var cards = new List<CardPileAddResult>(Owner.Deck.Cards.Count);
        foreach (var original in Owner.Deck.Cards)
        {
            // 克隆一张牌用于预览，避免修改真实牌组
            var preview = (CardModel)original.MutableClone();
            var count = L10NLookup(Id.Entry + ".playCount");
            count.Add("Count", RunCardPlayCountPatch.GetPlayCount(original));
            SnapshotText.Add(preview, count.GetFormattedText()); // 缓存文本
            cards.Add(new CardPileAddResult { cardAdded = preview, targetPile = PileType.Deck, success = true });
        }
        NSimpleCardsViewScreen.ShowScreen(cards, L10NLookup(Id.Entry + ".history"));
        return Task.CompletedTask;
    }
    
    // 只为打开时的快照及其详情、升级预览追加统计，不修改普通牌面的描述。
    private static void AppendPlayCount(CardModel card, Creature? _, ref string description)
    {
        if (SnapshotText.TryGetValue(CustomCardPileCmd.GetPreviewSource(card), out var text))
            description += $"\n[color=#FF91B9]{text}[/color]";
    }
    
    // 只用牌组原件决定名次与顺序。战斗版已经洗牌，按 DeckVersion 反查同一张牌。
    private List<CardModel> GetOpeningCards()
    {
        var deck = Owner.Deck.Cards;
        if (deck.Count == 0) return [];
        var mostPlays = deck.Max(RunCardPlayCountPatch.GetPlayCount);
        if (mostPlays == 0) return [];
        // 对抽牌堆中有牌组版本的卡牌构建其牌组版本指回自身的字典
        var combatCards = Owner.PlayerCombatState!.DrawPile.Cards
            .Where(card => card.DeckVersion != null)
            .ToDictionary(card => card.DeckVersion!);
        var result = new List<CardModel>();
        foreach (var original in deck)
        {
            if (RunCardPlayCountPatch.GetPlayCount(original) == mostPlays && combatCards.TryGetValue(original, out var card))
                result.Add(card);
        }
        return result;
    }
    
    public override async Task BeforeCombatStart()
    {
        var manager = CombatManager.Instance;
        if (manager.IsOverOrEnding || manager.CurrentCombatId is not { } combatId ||
            _lastOpeningCombat == combatId || Owner.Creature.CombatState is not { } combat) return;
        // 首个收到钩子的持有者为全队预留入选牌，防止队友的抽牌效果抢先移走它们。
        var pending = new List<CardModel>();
        foreach (var player in combat.Players)
        {
            if (!player.IsActiveForHooks || player.Creature.IsDead ||
                player.GetRelic<GoldenHammer>() is not { IsMelted: false } hammer) continue;
            // 标记当前战斗已处理，防止重复触发
            hammer._lastOpeningCombat = combatId;
            var cards = hammer.GetOpeningCards();
            if (cards.Count == 0) continue;
            // 与原版 AutoPlayFromDrawPile 一样先移到打出区，防止前一张抽走后续并列牌。
            hammer.Flash();
            await CardPileCmd.Add(cards, PileType.Play);
            if (!manager.IsCurrentLiveCombat(combatId) || manager.IsEnding) return;
            pending.AddRange(cards);
        }
        // 真正执行打出逻辑
        foreach (var card in pending)
        {
            if (!manager.IsCurrentLiveCombat(combatId) || manager.IsEnding) return;
            if (card.Pile?.Type != PileType.Play || card.Owner.Creature.IsDead ||
                card.DeckVersion?.Pile?.Type != PileType.Deck) continue;
            await CardCmd.AutoPlay(new BlockingPlayerChoiceContext(), card, target: null);
        }
    }
}