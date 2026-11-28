using System;
using System.Collections.Generic;
using UnityEngine;

namespace ScaryParty.Pizzeria.Presentation
{
    public enum BoneEndpointSource { Unknown, HierarchyEstimate, BlenderRest, Manual }

    [Serializable]
    public class BoneEndpointEntry
    {
        public string bonePath;
        public Vector3 tailLocal;
        public BoneEndpointSource source;
    }

    [Serializable]
    public class NamedBoneSocket
    {
        public string socketName;
        public string bonePath;
        public Vector3 localPosition;
    }

    [CreateAssetMenu(menuName = "Scary Party/Character/Bone Endpoint Profile")]
    public class BoneEndpointProfile : ScriptableObject
    {
        [Tooltip("Prefab do rig de referência; os caminhos são relativos ao CharacterVisualController.")]
        public GameObject characterPrefab;
        public string calibrationReport;
        public List<BoneEndpointEntry> bones = new List<BoneEndpointEntry>();
        public List<NamedBoneSocket> sockets = new List<NamedBoneSocket>();

        [Header("Encaixe padrão global das mãos")]
        [Tooltip("Bone e endpoint padrão global para a mão direita quando o item não sobrescreve.")]
        public BoneAttachmentBinding defaultRightHand;
        [Tooltip("Bone e endpoint padrão global para a mão esquerda quando o item não sobrescreve.")]
        public BoneAttachmentBinding defaultLeftHand;

        public BoneAttachmentBinding DefaultHand(int handIndex) =>
            handIndex == 0 ? defaultLeftHand : defaultRightHand;

        public void SetDefaultHand(int handIndex, BoneAttachmentBinding binding)
        {
            if (handIndex == 0) defaultLeftHand = binding;
            else defaultRightHand = binding;
        }

        public BoneEndpointEntry FindBone(string path) =>
            bones?.Find(b => b != null && b.bonePath == path);

        public NamedBoneSocket FindSocket(string name, string path) =>
            sockets?.Find(s => s != null && s.socketName == name && s.bonePath == path);
    }
}
