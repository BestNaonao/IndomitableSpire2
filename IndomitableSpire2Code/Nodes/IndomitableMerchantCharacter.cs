using Godot;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;

namespace IndomitableSpire2.IndomitableSpire2Code.Nodes;

[GlobalClass]
public partial class IndomitableMerchantCharacter : NMerchantCharacter
{
    // 以商店场景区分皮肤。同一队伍有多个同皮肤角色时，Godot 可能重命名节点。
    internal static string AnimationFor(string merchantScenePath) =>
        merchantScenePath == SkinManager.GetDefinition(IndomitableSkin.RaceQueen).MerchantAnimPath ? "sit" : "sleep";
    
    public override void _Ready()
    {
        PlayAnimation(AnimationFor(SceneFilePath), loop: true);
    }
}