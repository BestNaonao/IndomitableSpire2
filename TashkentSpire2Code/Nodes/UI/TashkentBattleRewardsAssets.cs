using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace TashkentSpire2.TashkentSpire2Code.Nodes.UI;

/// <summary>Resource/localization contract shared with the standalone Godot view.</summary>
public static class TashkentBattleRewardsAssets
{
    public const string ScenePath = "res://TashkentSpire2/scenes/ui/tashkent_battle_rewards.tscn";
    public const string ButtonPath = "res://TashkentSpire2/images/ui/battle_rewards/proceed_button.svg";
    public const string OutlinePath = "res://TashkentSpire2/images/ui/battle_rewards/proceed_outline.svg";
    // BaseLib uses this vanilla texture for reward-button highlighting, even
    // when our optional custom reward presentation is disabled.
    public const string RewardHighlightPath = "res://images/packed/card_template/card_frame_sdf.exr";
    public const string LocPrefix = "TASHKENTSPIRE2-BATTLE_REWARDS.";
    public static readonly Vector2 RewardOrigin = new(240f, 226f);
    public const float RewardWindowScale = 0.96f;
    public static readonly string[] PaintingPaths = [
        "res://TashkentSpire2/images/ui/battle_rewards/tashigan_painting.png",
        "res://TashkentSpire2/images/ui/battle_rewards/tashigan_2_painting.png",
        "res://TashkentSpire2/images/ui/battle_rewards/tashigan_3_painting.png",
        "res://TashkentSpire2/images/ui/battle_rewards/tashigan_4_full_painting.png",
        "res://TashkentSpire2/images/ui/battle_rewards/tashigan_idol_painting.png"
    ];

    public static Dictionary<string, string> LoadPreviewStrings(string language)
    {
        var storage = ModStorage.For(MainFile.ModId);
        string json = storage.ReadPackText($"localization/{language}/gameplay_ui.json")
            ?? storage.ReadPackText("localization/eng/gameplay_ui.json")
            ?? throw new InvalidOperationException("Missing Tashkent battle reward localization.");
        return Json.ParseString(json).AsGodotDictionary()
            .Where(pair => pair.Key.AsString().StartsWith(LocPrefix, StringComparison.Ordinal))
            .ToDictionary(pair => pair.Key.AsString(), pair => pair.Value.AsString());
    }
}
