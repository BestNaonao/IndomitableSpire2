using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using TashkentSpire2.TashkentSpire2Code.Character;

namespace TashkentSpire2.TashkentSpire2Code.Patches;

[HarmonyPatch(typeof(NSpeechBubbleVfx), nameof(NSpeechBubbleVfx.Create),
    [typeof(string), typeof(Creature), typeof(double), typeof(VfxColor)])]
internal static class TashkentSpeechBubblePatch
{
    [HarmonyPostfix]
    private static void Postfix(Creature speaker, NSpeechBubbleVfx? __result)
    {
        if (__result == null || speaker.Player?.Character is not TashkentCharacter)
            return;

        __result.Connect(Node.SignalName.Ready, Callable.From(() => ApplyStyle(__result)),
            (uint)GodotObject.ConnectFlags.OneShot);
    }

    private static void ApplyStyle(NSpeechBubbleVfx speech)
    {
        var bubble = speech.GetNodeOrNull<Sprite2D>("%Bubble");
        var shadow = speech.GetNodeOrNull<Sprite2D>("%Shadow");
        var label = speech.GetNodeOrNull<RichTextLabel>("%Text");
        if (bubble == null || shadow == null || label == null)
            return;

        var texture = ResourceLoader.Load<Texture2D>(TashkentCharacter.SpeechBubbleTexturePath);
        if (texture == null)
            return;

        bubble.Material = null;
        bubble.Texture = texture;
        shadow.Texture = texture;
        label.OffsetLeft = -70f;
        label.OffsetRight = 194f;
        label.OffsetTop = -128f;
        label.OffsetBottom = -6f;
        label.AddThemeColorOverride("default_color", new Color("F7FBFF"));
        label.AddThemeColorOverride("font_shadow_color", new Color("171337DB"));
    }
}
