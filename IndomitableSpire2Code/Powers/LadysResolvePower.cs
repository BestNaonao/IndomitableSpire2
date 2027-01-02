using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace IndomitableSpire2.IndomitableSpire2Code.Powers;

public sealed class LadysResolvePower : IndomitableTemporaryPower<StrengthPower>
{
    public override AbstractModel OriginModel => ModelDb.Relic<LadysHallmarkPerhaps>();
}