using BaseLib.Abstracts;
using BaseLib.Extensions;
using Godot;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using IndomitableSpire2.IndomitableSpire2Code.Patches.Aircraft;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;

/// <summary>
/// 负责统一处理 Mod 内定义的卡牌的纹理资源
/// </summary>
/// <param name="baseCost"></param>
/// <param name="type"></param>
/// <param name="rarity"></param>
/// <param name="target"></param>
/// <param name="showInCardLibrary"></param>
/// <param name="autoAdd"></param>
public abstract class IndomitableSpire2Card(
    int baseCost, 
    CardType type, 
    CardRarity rarity, 
    TargetType target, 
    bool showInCardLibrary = true, 
    bool autoAdd = true
) : CustomCardModel(baseCost, type, rarity, target, showInCardLibrary, autoAdd)
{
    // 不保留旧 SavedSpireField 的完整键名，不确保原版初始化时就为旧地图历史中的卡牌分配网络 ID。
    [SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
    public bool CardModelIndomitableSpire2AircraftGrantedEthereal
    {
        get => AircraftDeckEtherealSave.AircraftGrantedEtherealField.Get(this);
        set => AircraftDeckEtherealSave.AircraftGrantedEtherealField.Set(this, value);
    }
    
    // Image size:
    // Normal art: 1000x760 (Using 500x380 should also work, it will simply be scaled.)
    // Full art: 606x852
    // public override string CustomPortraitPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();
    
    private string? _cachedPortraitPath;
    
    public override string CustomPortraitPath
    {
        get
        {
            if (_cachedPortraitPath != null) return _cachedPortraitPath;
            
            var normalPath = $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();
            _cachedPortraitPath = ResourceLoader.Exists(normalPath)
                ? normalPath : Rarity != CardRarity.Ancient ? 
                    "beta/indomitable_beta_card.png".CardImagePath() : 
                    "beta/indomitable_beta_ancient_card.png".CardImagePath();
            
            return _cachedPortraitPath;
        }
    }
    
    // Marks cards with a dedicated special line, which may include dialogue, audio, or both.
    public virtual string? SpecialLineAudioPath => null;
    public virtual string? SpecialLineBanterLocKey => null;
}