using System.Collections.Generic;
using UnityEngine;
namespace ScaryParty.Combat.Monsters
{
    /// <summary>Optional local test fixtures; no change to campaign DTOs or network serialization.</summary>
    public interface IMonsterSimulationContext
    {
        IEnumerable<Transform> CivilianTargets { get; }
        bool TryConvertCivilian(Transform target);
    }
}
