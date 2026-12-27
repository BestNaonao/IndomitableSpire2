using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Cards.Options;
using IndomitableSpire2.IndomitableSpire2Code.Commands;
using IndomitableSpire2.IndomitableSpire2Code.Enums;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace IndomitableSpire2.IndomitableSpire2Code.Cards.Uncommons;

public sealed class MasterOfLife() : IndomitableCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self), IVersatileCard
{
    private static readonly IReadOnlyList<VersatileCardOption> Options =
        Array.AsReadOnly<VersatileCardOption>([new SeasideHoliday(), new SofaRaider()]);
    
    protected override IEnumerable<DynamicVar> CanonicalVars => this.CreateVersatileVars();
    
    protected override HashSet<CardTag> CanonicalTags => [IndomitableTags.Versatile];
    
    public CardModel CardModel => this;
    
    public string? SelectedOptionId { get; private set; }
    string? IVersatileCard.SelectedOptionId
    {
        get => SelectedOptionId;
        set => SelectedOptionId = value;
    }
    
    public IReadOnlyList<VersatileCardOption> CreateVersatileOptions() => Options;
    
    // 干劲不足时仍可选择沙发袭者，母卡只要求至少有一个可选项。
    protected override bool IsPlayable => this.HasAvailableOption();
    
    // 原版自动打出跳过 IsPlayable。只为本卡的自动打出补上检查。
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        card != this || autoPlayType == AutoPlayType.None || IsPlayable;
    
    public override string Title => this.SelectedOption()?.GetTitle(this) ?? base.Title;
    
    public override string CustomPortraitPath => SelectedOptionId == null
        ? base.CustomPortraitPath
        : $"{SelectedOptionId}.png".BigCardImagePath(); // 母卡使用默认卡图，选项使用各自的卡图
    
    public override IEnumerable<string> AllPortraitPaths =>
        [base.CustomPortraitPath, .. Options.Select(option => $"{option.Id}.png".BigCardImagePath())];
    
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        this.AddVersatileDescriptionArgs(description);
    }
    
    protected override IEnumerable<IHoverTip> ExtraHoverTips => SelectedOptionId switch
    {
        null => this.GetVersatileHoverTips(HoverTipFactory.FromPower<VigorPower>()),
        SeasideHoliday.OptionId => [HoverTipFactory.FromKeyword(IndomitableKeywords.Require), HoverTipFactory.FromPower<VigorPower>()],
        _ => [HoverTipFactory.FromPower<VigorPower>()]
    };
    
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
        await VersatileCardCmd.ChooseAndExecute(choiceContext, cardPlay);
    }
    
    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        // 放大查看选项时原版会克隆预览，保留其形态。仅在实牌入堆或离开打出区时重置。
        if (card == this && (oldPileType == PileType.None || Pile?.Type != PileType.Play))
            VersatileCardCmd.ResetAfterPileChange(this);
        return base.AfterCardChangedPiles(card, oldPileType, clonedBy);
    }
    
    protected override void OnUpgrade() => VersatileCardCmd.UpgradeVersatileOptions(this);
}