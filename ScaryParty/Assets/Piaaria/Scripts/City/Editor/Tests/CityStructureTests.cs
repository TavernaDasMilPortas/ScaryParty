using System;
using NUnit.Framework;
using UnityEngine;
using ScaryParty.City.Structures;
using ScaryParty.City.Modular;
using ScaryParty.City.UrbanProps;
namespace ScaryParty.City.Editor.Tests
{
    public sealed class CityStructureTests
    {
        CityPiece piece; GameObject source;
        [SetUp] public void SetUp()
        {
            piece = ScriptableObject.CreateInstance<CityPiece>(); piece.id = "test";
            source = GameObject.CreatePrimitive(PrimitiveType.Cube); source.transform.localPosition = new Vector3(100,20,-70); source.transform.localScale = new Vector3(2,4,6);
            piece.source = source; piece.artState = CityArtState.Ready;
        }
        [TearDown] public void TearDown() { UnityEngine.Object.DestroyImmediate(source); UnityEngine.Object.DestroyImmediate(piece); }
        [Test] public void FitsProportionallyAndIgnoresDegenerateAxes()
        {
            Assert.That(CityPieceAssembler.Fit(new Vector3(2,4,6),new Vector3(1,4,3)),Is.EqualTo(.5f));
            Assert.That(CityPieceAssembler.Fit(new Vector3(0,4,6),new Vector3(1,4,3)),Is.EqualTo(.5f));
            Assert.Throws<ArgumentException>(()=>CityPieceAssembler.Fit(Vector3.zero,Vector3.one));
        }
        [Test] public void NormalizationDoesNotEditSourceOrAccumulateTransforms()
        {
            piece.rotation = new Vector3(0,90,0); piece.scale=.5f;
            var a=CityPieceAssembler.Build(piece,null,true); var b=CityPieceAssembler.Build(piece,null,true);
            try
            {
                Assert.IsTrue(UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(a.transform,a,out var ba));
                Assert.IsTrue(UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(b.transform,b,out var bb));
                Assert.That(ba.min.y,Is.EqualTo(0).Within(.001)); Assert.That(ba.center.x,Is.EqualTo(0).Within(.001)); Assert.That(ba.center.z,Is.EqualTo(0).Within(.001));
                Assert.That(Vector3.Distance(ba.size,bb.size),Is.LessThan(.001f)); Assert.That(source.transform.localPosition,Is.EqualTo(new Vector3(100,20,-70)));
                Assert.That(a.GetComponentsInChildren<Collider>().Length,Is.EqualTo(0));
            }
            finally { UnityEngine.Object.DestroyImmediate(a);UnityEngine.Object.DestroyImmediate(b); }
        }
        [Test] public void RemovedMeshPathFailsInsteadOfSilentlyReplacingVisual()
        { piece.rendererPaths.Add("removed");Assert.Throws<ArgumentException>(()=>CityPieceAssembler.Build(piece,null,true)); }
        [Test] public void InvalidMaterialMappingFailsAfterModelChange()
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"); Assert.IsNotNull(shader);
            var other=new Material(shader);
            try { piece.materials.Add(new CityMaterialBinding { rendererPath="",slot=0,source=other }); Assert.Throws<ArgumentException>(()=>CityPieceAssembler.Build(piece,null,true)); }
            finally { UnityEngine.Object.DestroyImmediate(other); }
        }
        [Test] public void PlaceholderPolicyAndAvailabilityAreIndependent()
        {
            piece.source=null;piece.artState=CityArtState.Placeholder;
            Assert.IsTrue(piece.CanUse(true)); Assert.IsFalse(piece.CanUse(false)); piece.available=false; Assert.IsFalse(piece.CanUse(true));
        }
        [Test] public void RequiredAndOptionalDependenciesRespectPolicy()
        {
            var preset=ScriptableObject.CreateInstance<CityStructurePreset>();
            try
            {
                preset.parts.Add(new CityStructurePart { id="missing",required=true });Assert.IsFalse(preset.Validate(true,out _));
                preset.parts[0].required=false;Assert.IsTrue(preset.Validate(true,out _));
                preset.parts.Add(new CityStructurePart { id="missing",required=false });Assert.IsFalse(preset.Validate(true,out _));
            }
            finally { UnityEngine.Object.DestroyImmediate(preset); }
        }
        [Test] public void DisabledPresetIsNeverEligible()
        {
            var p=ScriptableObject.CreateInstance<CityStructurePreset>();
            try { p.id="shop"; p.generate=false; Assert.IsFalse(p.Eligible(true,ZoneType.Commercial)); }
            finally { UnityEngine.Object.DestroyImmediate(p); }
        }
        [Test] public void OversizedPresetCannotReplaceParcel()
        {
            var p=ScriptableObject.CreateInstance<CityStructurePreset>();
            try { p.lotSize=new Vector2(8,10);Assert.IsFalse(CityStructureAssembler.Fits(p,new BuildingLayout { widthModules=3,depthModules=3 }));Assert.IsTrue(CityStructureAssembler.Fits(p,new BuildingLayout { widthModules=4,depthModules=5 })); }
            finally { UnityEngine.Object.DestroyImmediate(p); }
        }
        [Test] public void GeometryEscapingReservationFailsBeforeUse()
        {
            var p=ScriptableObject.CreateInstance<CityStructurePreset>();
            try
            {
                p.assembly=CityStructureAssembly.Composition;p.parts.Add(new CityStructurePart { id="outside",piece=piece,position=new Vector3(99,0,0) });
                Assert.Throws<ArgumentException>(()=>CityStructureAssembler.Build(p,null,null,Vector3.zero,Quaternion.identity,1,"test",0,true));
            }
            finally { UnityEngine.Object.DestroyImmediate(p); }
        }
        [Test] public void VisualAdjustmentDoesNotChangeLogicalSignature()
        {
            var catalog=ScriptableObject.CreateInstance<CityStructureCatalog>();
            try
            {
                catalog.props.Add(new CityPropRule { id="test",generate=true,piece=piece });
                uint before=CityStructureSignature.Compute(catalog);piece.scale=2;piece.offset=Vector3.one;piece.rotation=Vector3.up*90;
                Assert.AreEqual(before,CityStructureSignature.Compute(catalog));
                piece.colliders.Add(new UrbanColliderSpec { kind=UrbanColliderKind.Box,localSize=Vector3.one });Assert.AreNotEqual(before,CityStructureSignature.Compute(catalog));
            }
            finally { UnityEngine.Object.DestroyImmediate(catalog); }
        }
        [Test] public void CatalogOrderingDoesNotChangeLogicalSignature()
        {
            var c=ScriptableObject.CreateInstance<CityStructureCatalog>();
            try { c.props.Add(new CityPropRule { id="a",generate=true,piece=piece });c.props.Add(new CityPropRule { id="b",generate=true,piece=piece });uint hash=CityStructureSignature.Compute(c);c.props.Reverse();Assert.AreEqual(hash,CityStructureSignature.Compute(c)); }
            finally { UnityEngine.Object.DestroyImmediate(c); }
        }
        [Test] public void IncompleteDisabledPresetCanBeAuthoredButNotGenerated()
        {
            var p=ScriptableObject.CreateInstance<CityStructurePreset>();
            try { p.id="unfinished";p.parts.Add(new CityStructurePart { id="missing",required=true });Assert.IsTrue(p.Validate(false,out _,false));Assert.IsFalse(p.Eligible(false,ZoneType.Commercial)); }
            finally { UnityEngine.Object.DestroyImmediate(p); }
        }
        [Test] public void CylinderPlaceholderMatchesReferenceDimensions()
        {
            piece.source=null;piece.artState=CityArtState.Placeholder;piece.placeholderShape=PrimitiveType.Cylinder;piece.referenceSize=new Vector3(1,6,1);
            var go=CityPieceAssembler.Build(piece,null,true);
            try { Assert.IsTrue(UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(go.transform,go,out var b));Assert.That(b.size.y,Is.EqualTo(6).Within(.001f)); }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
        [Test] public void ColliderCannotEscapeLogicalFootprint()
        {
            piece.colliders.Add(new UrbanColliderSpec { kind=UrbanColliderKind.Box,localCenter=Vector3.right*5,localSize=Vector3.one });
            Assert.Throws<ArgumentException>(()=>CityPieceAssembler.Build(piece,null,true));
        }
        [Test] public void InvalidPhysicalMassFailsBeforeCreatingObject()
        { piece.mass=float.NaN;Assert.Throws<ArgumentException>(()=>CityPieceAssembler.Build(piece,null,true)); }
        [Test] public void StableSeedUsesIdentityAndInputSeed()
        { Assert.AreEqual(CityStructurePlacement.StableSeed("abc",12),CityStructurePlacement.StableSeed("abc",12));Assert.AreNotEqual(CityStructurePlacement.StableSeed("abc",12),CityStructurePlacement.StableSeed("abc",13)); }
    }
}
