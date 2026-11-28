using NUnit.Framework;
using UnityEngine;
using ScaryParty.Pizzeria.Presentation;
using ScaryParty.Pizzeria.Editor.Authoring;
using System.Linq;

namespace ScaryParty.Pizzeria.Editor.Tests
{
    public class BoneEndpointTests
    {
        [Test]
        public void LegacyEnumValuesAndLocalOffsetsRemainStable()
        {
            Assert.AreEqual(0,(int)AttachmentEndpoint.Head);
            Assert.AreEqual(1,(int)AttachmentEndpoint.Tail);
            Assert.AreEqual(2,(int)AttachmentEndpoint.Custom);
            var binding=new BoneAttachmentBinding{endpoint=AttachmentEndpoint.Tail,tailLocal=new Vector3(0,.2f,0)};
            Assert.AreEqual(binding.tailLocal,binding.Point);
            binding.endpoint=AttachmentEndpoint.Center;
            Assert.AreEqual(binding.tailLocal*.5f,binding.Point);
        }

        [Test]
        public void SharedTailAndSocketCanBeReusedWithoutChangingLegacyBinding()
        {
            var profile=ScriptableObject.CreateInstance<BoneEndpointProfile>();
            try
            {
                profile.bones.Add(new BoneEndpointEntry{bonePath="Armature/arm",tailLocal=Vector3.up*.3f,source=BoneEndpointSource.BlenderRest});
                profile.sockets.Add(new NamedBoneSocket{bonePath="Armature/arm",socketName="Grip",localPosition=Vector3.right*.1f});
                var binding=new BoneAttachmentBinding{endpointProfile=profile,bonePath="Armature/arm",tailLocal=Vector3.up*.1f,endpoint=AttachmentEndpoint.Tail};
                Assert.AreEqual(Vector3.up*.1f,binding.Point);
                binding.useSharedTail=true;
                Assert.AreEqual(Vector3.up*.3f,binding.Point);
                binding.endpoint=AttachmentEndpoint.Center;
                Assert.AreEqual(Vector3.up*.15f,binding.Point);
                binding.endpoint=AttachmentEndpoint.Socket;binding.socketName="Grip";
                Assert.AreEqual(Vector3.right*.1f,binding.Point);
                profile.bones[0].source=BoneEndpointSource.Unknown;
                binding.endpoint=AttachmentEndpoint.Tail;
                Assert.AreEqual(Vector3.up*.1f,binding.Point);
            }
            finally{Object.DestroyImmediate(profile);}
        }

        [Test]
        public void TerminalBoneGetsEstimateAndUnknownIsNotInventedForIsolatedRoot()
        {
            var root=new GameObject("Rig");
            try
            {
                var arm=new GameObject("Armature").transform;arm.SetParent(root.transform,false);
                var a=new GameObject("upper").transform;a.SetParent(arm,false);
                var b=new GameObject("lower").transform;b.SetParent(a,false);b.localPosition=Vector3.up*.2f;
                var skin=root.AddComponent<SkinnedMeshRenderer>();skin.bones=new[]{a,b};
                var entries=BoneEndpointBaker.Estimate(root.transform);
                var lower=entries.Single(e=>e.bonePath=="Armature/upper/lower");
                Assert.AreEqual(BoneEndpointSource.HierarchyEstimate,lower.source);
                Assert.That(lower.tailLocal.y,Is.EqualTo(.2f).Within(.00001f));
                Assert.AreEqual(BoneEndpointSource.Unknown,entries.Single(e=>e.bonePath=="Armature").source);
            }
            finally{Object.DestroyImmediate(root);}
        }
    }
}
