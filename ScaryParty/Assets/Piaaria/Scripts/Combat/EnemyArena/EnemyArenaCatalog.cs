using System;
using UnityEngine;
using ScaryParty.Pizzeria.Domain.Services;
namespace ScaryParty.Combat.Monsters
{
    [CreateAssetMenu(menuName = "Scary Party/Enemy Arena/Catalog")]
    public sealed class EnemyArenaCatalog : ScriptableObject
    {
        [Serializable] public sealed class Entry
        {
            public string id;
            public NpcSpecies species;
            public GameObject model;
            public RuntimeAnimatorController controller;
            public Vector3 modelScale = Vector3.one;
            public Vector3 modelOffset;
        }
        public Entry[] entries = Array.Empty<Entry>();
    }
}
