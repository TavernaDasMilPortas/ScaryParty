using System;
using UnityEngine;
using ScaryParty.Player;

namespace ScaryParty.Pizzeria.Presentation
{
    public enum AttachmentEndpoint { Head = 0, Tail = 1, Custom = 2, Center = 3, Socket = 4 }

    [Serializable]
    public struct BoneAttachmentBinding
    {
        [Tooltip("Desativado preserva o encaixe legado. Ativado resolve o caminho no CharacterVisual.")]
        public bool enabled;
        [Tooltip("Caminho relativo ao CharacterVisualController, incluindo Armature. Não é o nome do GripPoint.")]
        public string bonePath;
        [Tooltip("Head = origem do bone. Tail = extremidade calibrada. Custom = ponto local manual.")]
        public AttachmentEndpoint endpoint;
        [Tooltip("Extremidade em coordenadas locais do bone, medida no rig de referência. Não é inferida em runtime.")]
        public Vector3 tailLocal;
        [Tooltip("Ponto local personalizado, independente do offset do item.")]
        public Vector3 customLocal;

        [Tooltip("Perfil de calibração compartilhado, opcional. Os offsets legados permanecem válidos.")]
        public BoneEndpointProfile endpointProfile;
        public bool useSharedTail;
        public string socketName;

        public Vector3 ResolvedTail
        {
            get
            {
                var entry = useSharedTail && endpointProfile != null ? endpointProfile.FindBone(bonePath) : null;
                return entry != null && entry.source != BoneEndpointSource.Unknown ? entry.tailLocal : tailLocal;
            }
        }
        public Vector3 Point
        {
            get
            {
                switch (endpoint)
                {
                    case AttachmentEndpoint.Tail: return ResolvedTail;
                    case AttachmentEndpoint.Center: return ResolvedTail * .5f;
                    case AttachmentEndpoint.Custom: return customLocal;
                    case AttachmentEndpoint.Socket:
                        var socket = endpointProfile != null ? endpointProfile.FindSocket(socketName, bonePath) : null;
                        return socket != null ? socket.localPosition : customLocal;
                    default: return Vector3.zero;
                }
            }
        }

        public Transform Resolve(Transform characterRoot)
        {
            if (!enabled || characterRoot == null || string.IsNullOrEmpty(bonePath)) return null;
            return characterRoot.Find(bonePath);
        }

        public static Transform ResolveRemote(Transform legacyHand, BoneAttachmentBinding binding, ref ItemPoseOffset pose, int handIndex = 1)
        {
            if (legacyHand == null) return legacyHand;
            var active = binding;
            if (!active.enabled)
            {
                if (active.endpointProfile == null) return legacyHand;
                active = active.endpointProfile.DefaultHand(handIndex);
                if (!active.enabled) return legacyHand;
                if (active.endpointProfile == null) active.endpointProfile = binding.endpointProfile;
            }
            var character = legacyHand.GetComponentInParent<CharacterVisualController>(true);
            var bone = active.Resolve(character != null ? character.transform : null);
            if (bone == null) return legacyHand;
            pose.position += active.Point;
            return bone;
        }
    }
}
