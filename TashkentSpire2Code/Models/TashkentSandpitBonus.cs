using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using TashkentSpire2.TashkentSpire2Code.Character;

namespace TashkentSpire2.TashkentSpire2Code.Models;

public sealed class TashkentSandpitBonus : CustomSingletonModel
{
    public TashkentSandpitBonus() : base(HookType.Combat)
    {
    }

    public override bool TryModifyPowerAmountReceived(PowerModel canonicalPower, Creature target,
        decimal amount, Creature? giver, out decimal modifiedAmount)
    {
        modifiedAmount = amount;
        // Liquify sets Target per player before ApplyInternal assigns Owner. Later adjustments already have an owner.
        if (canonicalPower is not SandpitPower { IsMutable: true, Target.Player.Character: TashkentCharacter }
            || canonicalPower.Owner != null || amount <= 0 || target.Monster is not TheInsatiable || giver != target)
            return false;

        modifiedAmount += 1;
        return true;
    }
}
