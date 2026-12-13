using System.Runtime.CompilerServices;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using IndomitableSpire2.IndomitableSpire2Code.Nodes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Events.Custom;
using MegaCrit.Sts2.Core.Random;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Character;

[HarmonyPatch]
internal static class IndomitableFakeMerchantPatch
{
    // 假商人只将战斗模型传给动画方法。按实例保留创建它的角色，避免依赖本地玩家或队伍顺序。
    private static readonly ConditionalWeakTable<NCreatureVisuals, Indomitable> Characters = new();
    
    [HarmonyPostfix]
    [HarmonyPatch(typeof(CharacterModel), nameof(CharacterModel.CreateVisuals))]
    private static void RememberCharacter(CharacterModel __instance, NCreatureVisuals __result)
    {
        if (__instance is Indomitable character && __result != null)
            Characters.AddOrUpdate(__result, character);
    }
    
    [HarmonyPrefix]
    [HarmonyPatch(typeof(NFakeMerchant), "StartCharacterAnimation")]
    private static bool PlayMerchantAnimation(NCreatureVisuals visuals)
    {
        if (!Characters.TryGetValue(visuals, out var character)) return true;
        if (visuals.SpineBody is not { } sprite) return false;
        // 获取动画名，用 normal 做保底。
        var name = IndomitableMerchantCharacter.AnimationFor(character.CustomMerchantAnimPath);
        if (!sprite.HasAnimation(name))
        {
            if (!sprite.HasAnimation("normal")) return false;
            name = "normal";
        }
        // 与 NMerchantCharacter.PlayAnimation 一样循环播放，并随机错开各角色的起始帧。
        visuals.SpineAnimation.SetAnimation(name);
        using var track = visuals.SpineAnimation.GetCurrentTrack();
        
        {
            if (track == null) return false;
            track.SetLoop(true);
            track.SetTimeScale(Rng.Chaotic.NextFloat(0.9f, 1.1f));
            track.SetTrackTime(track.GetAnimationEnd() * Rng.Chaotic.NextFloat());
        }
        return false;
    }
}