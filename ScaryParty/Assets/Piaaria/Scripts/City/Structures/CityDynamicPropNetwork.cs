using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace ScaryParty.City.Structures
{
    // A registered, server-owned network proxy. Geometry remains in the seeded city hierarchy.
    // NetworkTransform supplies reliable spawn/late-join state and interpolated motion.
    [RequireComponent(typeof(NetworkObject), typeof(NetworkTransform))]
    public sealed class CityDynamicPropNetwork : NetworkBehaviour
    {
        public NetworkVariable<FixedString128Bytes> pieceId = new NetworkVariable<FixedString128Bytes>();
        public NetworkVariable<int> citySeed = new NetworkVariable<int>();
        public NetworkVariable<uint> catalogSignature = new NetworkVariable<uint>();
        CityDynamicProp target;
        CityGenerator city;

        public void BindServer(CityGenerator generator, CityDynamicProp piece, uint signature)
        {
            city = generator; target = piece;
            pieceId.Value = new FixedString128Bytes(piece.stableId);
            citySeed.Value = generator.CurrentSeed; catalogSignature.Value = signature;
        }
        void LateUpdate()
        {
            if (!IsSpawned) return;
            if (city == null) city = FindFirstObjectByType<CityGenerator>();
            if (city == null || city.CurrentSeed != citySeed.Value || !city.NavigationReady) return;
            if (!IsServer && (target == null || !target.gameObject.activeInHierarchy))
                target = city.FindStructurePhysicsTarget(pieceId.Value.ToString(), catalogSignature.Value);
            if (target == null || !target.gameObject.activeInHierarchy) return;
            if (IsServer) transform.SetPositionAndRotation(target.transform.position, target.transform.rotation);
            else target.Apply(transform.position, transform.rotation);
        }
    }
}
