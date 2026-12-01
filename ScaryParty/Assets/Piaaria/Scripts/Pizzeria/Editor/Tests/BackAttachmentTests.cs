using NUnit.Framework;
using ScaryParty.Player;
using ScaryParty.Pizzeria.Authoring;
using ScaryParty.Pizzeria.Presentation;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.Pizzeria.Editor.Tests
{
    public class BackAttachmentTests
    {
        [Test]
        public void BackBindingUsesItsOwnSocketAndNeverFallsBackToGlobalHand()
        {
            var root = new GameObject("Character");
            root.SetActive(false);
            var endpoints = ScriptableObject.CreateInstance<BoneEndpointProfile>();
            try
            {
                root.AddComponent<CharacterVisualController>();
                var chest = new GameObject("chest").transform;
                chest.SetParent(root.transform, false);
                endpoints.sockets.Add(new NamedBoneSocket { bonePath="chest", socketName="Back", localPosition=Vector3.back });
                endpoints.defaultRightHand = new BoneAttachmentBinding { enabled=true, bonePath="chest", endpoint=AttachmentEndpoint.Custom, customLocal=Vector3.right*10 };
                var binding = new BoneAttachmentBinding { enabled=true, bonePath="chest", endpoint=AttachmentEndpoint.Socket, socketName="Back", endpointProfile=endpoints };
                var pose = ItemPoseOffset.Identity;
                pose.position = Vector3.up;
                Assert.AreSame(chest, BackAttachmentUtility.Resolve(root.transform, root.transform, binding, ref pose));
                Assert.AreEqual(Vector3.up+Vector3.back, pose.position);

                binding.enabled=false;
                pose=ItemPoseOffset.Identity;
                Assert.AreSame(root.transform, BackAttachmentUtility.Resolve(root.transform, root.transform, binding, ref pose));
                Assert.AreEqual(Vector3.zero, pose.position);

                binding.enabled=true; binding.bonePath="MissingBone";
                Assert.AreSame(root.transform, BackAttachmentUtility.Resolve(root.transform, root.transform, binding, ref pose));
                Assert.AreEqual(Vector3.zero, pose.position);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(endpoints); }
        }

        [Test]
        public void BackpackReferencePreservesAuthoredMeshAndProportionsWithoutMutatingSource()
        {
            var source = GameObject.CreatePrimitive(PrimitiveType.Cube);
            source.SetActive(false);
            GameObject model = null;
            try
            {
                source.transform.localScale = new Vector3(2,3,4);
                source.transform.localRotation = Quaternion.Euler(0,35,0);
                var bag = source.AddComponent<DeliveryBagAuthoring>();
                var serialized = new SerializedObject(bag);
                serialized.FindProperty("bagRenderer").objectReferenceValue = source.GetComponent<Renderer>();
                serialized.ApplyModifiedPropertiesWithoutUndo();
                model = BackAttachmentUtility.CreateBackpackModel(bag);
                Assert.IsNotNull(model);
                var visual = model.transform.GetChild(0);
                Assert.AreSame(source.GetComponent<MeshFilter>().sharedMesh, visual.GetComponent<MeshFilter>().sharedMesh);
                Assert.AreSame(source.GetComponent<Renderer>().sharedMaterial, visual.GetComponent<Renderer>().sharedMaterial);
                Assert.That(Vector3.Distance(new Vector3(2,3,4)*(.65f/4),visual.localScale),Is.LessThan(.00001f));
                Assert.That(Quaternion.Angle(source.transform.localRotation,visual.localRotation),Is.LessThan(.001f));
                Assert.AreEqual(new Vector3(2,3,4),source.transform.localScale);
                Assert.IsEmpty(model.GetComponentsInChildren<Collider>());
                Assert.IsEmpty(model.GetComponentsInChildren<DeliveryBagAuthoring>());
            }
            finally { if(model!=null)Object.DestroyImmediate(model); Object.DestroyImmediate(source); }
        }
    }
}
