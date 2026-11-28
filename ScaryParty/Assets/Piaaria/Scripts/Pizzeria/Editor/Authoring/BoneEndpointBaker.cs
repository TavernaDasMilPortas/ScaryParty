using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEngine;
using ScaryParty.Player;
using ScaryParty.Pizzeria.Presentation;

namespace ScaryParty.Pizzeria.Editor.Authoring
{
    internal static class BoneEndpointBaker
    {
        [Serializable] private class Report { public RigObject[] objects; }
        [Serializable] private class RigObject { public string name, type; public RigBone[] bones; }
        [Serializable] private class RigBone { public string name, parent; public float[] headWorld, tailWorld; }
        private class Match { public Transform bone; public RigBone source; public Vector3 from, to; }
        private class Fit
        {
            public int[] axes; public Vector3 signs; public float scale, error; public Vector3 translation;
            public Vector3 Map(Vector3 v) => new Vector3(v[axes[0]]*signs.x,v[axes[1]]*signs.y,v[axes[2]]*signs.z)*scale+translation;
            public string Label => string.Join(",",axes.Select((a,i)=>(signs[i]>0?"+":"-")+"XYZ"[a])) + $" | erro {error:F5} m | escala {scale:G4}";
        }
        internal static Transform Root(GameObject prefab)
        {
            var ctrl = prefab != null ? prefab.GetComponentInChildren<CharacterVisualController>(true) : null;
            return ctrl != null ? ctrl.transform : null;
        }
        internal static Transform[] Bones(Transform root)
        {
            if(root==null)return Array.Empty<Transform>();
            var set=new HashSet<Transform>();
            foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach(var bone in skin.bones ?? Array.Empty<Transform>())
                    for(var t=bone;t!=null && t!=root && t.IsChildOf(root);t=t.parent)set.Add(t);
            return set.OrderBy(t=>AnimationUtility.CalculateTransformPath(t,root)).ToArray();
        }
        internal static string PathOf(Transform t,Transform root)=>AnimationUtility.CalculateTransformPath(t,root);
        internal static List<BoneEndpointEntry> Estimate(Transform root)
        {
            var bones=Bones(root);var set=new HashSet<Transform>(bones);
            return bones.Select(b=>{
                var children=b.Cast<Transform>().Where(t=>set.Contains(t)).ToArray();
                Vector3 tail=Vector3.zero;
                // A child is only a heuristic, never a Blender endpoint.
                if(children.Length==1)tail=b.InverseTransformPoint(children[0].position);
                else if(set.Contains(b.parent))
                    tail=b.InverseTransformVector(b.position-b.parent.position);
                return new BoneEndpointEntry{bonePath=PathOf(b,root),tailLocal=tail,
                    source=tail.sqrMagnitude>1e-10f?BoneEndpointSource.HierarchyEstimate:BoneEndpointSource.Unknown};
            }).ToList();
        }
        internal static BoneEndpointProfile FindProfile(GameObject character) =>
            character == null ? null : AssetDatabase.FindAssets("t:BoneEndpointProfile").Select(AssetDatabase.GUIDToAssetPath)
                .Select(path => AssetDatabase.LoadAssetAtPath<BoneEndpointProfile>(path)).FirstOrDefault(p=>p!=null && p.characterPrefab==character);
        internal static BoneEndpointProfile GetOrCreate(GameObject character)
        {
            if(Root(character)==null)return null;
            var found=FindProfile(character);
            if(found!=null)return found;
            var created=ScriptableObject.CreateInstance<BoneEndpointProfile>();
            created.characterPrefab=character;
            var folder="Assets/Piaaria/ScriptableObjects/Pizzeria";
            var path=AssetDatabase.GenerateUniqueAssetPath(folder+"/BoneEndpoints_"+character.name+".asset");
            AssetDatabase.CreateAsset(created,path);AssetDatabase.SaveAssets();return created;
        }
        internal static void BakeEstimates(BoneEndpointProfile profile)
        {
            if(profile==null)return;
            var entries=Estimate(Root(profile.characterPrefab));
            Undo.RecordObject(profile,"Gerar estimativas de bones");
            foreach(var e in entries)
            {
                var old=profile.FindBone(e.bonePath);
                if(old==null)profile.bones.Add(e);
                else if(old.source==BoneEndpointSource.Unknown || old.source==BoneEndpointSource.HierarchyEstimate)
                {old.tailLocal=e.tailLocal;old.source=e.source;}
            }
            profile.calibrationReport=$"Estimativas: {profile.bones.Count(b=>b.source==BoneEndpointSource.HierarchyEstimate)} | Blender: {profile.bones.Count(b=>b.source==BoneEndpointSource.BlenderRest)} | desconhecidos: {profile.bones.Count(b=>b.source==BoneEndpointSource.Unknown)}. Estimativas não são Tails reais.";
            EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
        }
        private static bool Valid(float[] a)=>a!=null && a.Length==3 && a.All(x=>!float.IsNaN(x)&&!float.IsInfinity(x));
        private static Vector3 Vec(float[] a)=>new Vector3(a[0],a[1],a[2]);
        internal static void Import(BoneEndpointProfile profile, string file, Action refreshed)
        {
            try
            {
                var root=Root(profile.characterPrefab);
                if(root==null)throw new InvalidOperationException("Prefab sem CharacterVisualController.");
                var source=JsonUtility.FromJson<Report>(File.ReadAllText(file));
                var unity=Bones(root);
                var unique=unity.GroupBy(t=>t.name).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.First());
                var candidates=(source?.objects??Array.Empty<RigObject>()).Where(o=>o.type=="ARMATURE"&&o.bones!=null)
                    .Select(o=>new {o, matches=o.bones.Where(b=>b!=null&&b.name!=null&&unique.ContainsKey(b.name)&&Valid(b.headWorld)&&Valid(b.tailWorld))
                        .GroupBy(b=>b.name).Where(g=>g.Count()==1).Select(g=>{
                            var b=g.First();var t=unique[b.name];return new Match{bone=t,source=b,from=Vec(b.headWorld),to=root.InverseTransformPoint(t.position)};
                        }).ToList()}).OrderByDescending(x=>x.matches.Count).ToArray();
                if(candidates.Length==0 || candidates[0].matches.Count<3)throw new InvalidOperationException("Menos de três bones com nomes únicos em comum.");
                if(candidates.Length>1 && candidates[0].matches.Count==candidates[1].matches.Count)
                    throw new InvalidOperationException("Mais de uma armature corresponde ao rig. Exporte somente o personagem correto.");
                var matches=candidates[0].matches;
                var srcMean=matches.Aggregate(Vector3.zero,(v,m)=>v+m.from)/matches.Count;
                var dstMean=matches.Aggregate(Vector3.zero,(v,m)=>v+m.to)/matches.Count;
                var extent=Mathf.Sqrt(matches.Average(m=>(m.to-dstMean).sqrMagnitude));
                if(extent<.0001f)throw new InvalidOperationException("Rig sem dimensão suficiente para calibrar.");
                var denom=matches.Sum(m=>(m.from-srcMean).sqrMagnitude);
                if(denom<1e-12f)throw new InvalidOperationException("Relatório sem dimensão suficiente.");
                var fits=new List<Fit>();
                foreach(var axes in new[]{new[]{0,1,2},new[]{0,2,1},new[]{1,0,2},new[]{1,2,0},new[]{2,0,1},new[]{2,1,0}})
                for(int sign=0;sign<8;sign++)
                {
                    var f=new Fit{axes=axes,signs=new Vector3((sign&1)==0?1:-1,(sign&2)==0?1:-1,(sign&4)==0?1:-1),scale=1};
                    f.scale=matches.Sum(m=>Vector3.Dot(f.Map(m.from-srcMean),m.to-dstMean))/denom;
                    if(f.scale<=0 || float.IsNaN(f.scale)||float.IsInfinity(f.scale))continue;
                    f.translation=dstMean-f.Map(srcMean);
                    f.error=Mathf.Sqrt(matches.Average(m=>(f.Map(m.from)-m.to).sqrMagnitude));fits.Add(f);
                }
                fits=fits.OrderBy(f=>f.error).ToList();
                var tolerance=Mathf.Max(.0005f,extent*.025f);
                if(fits.Count==0 || fits[0].error>tolerance)
                    throw new InvalidOperationException("Heads não correspondem ao prefab em repouso (erro RMS "+(fits.Count>0?fits[0].error.ToString("F4"):"n/a")+"). Verifique rig, pose, nomes e orientação de exportação.");
                var best=fits[0];
                var plausible=fits.Where(f=>f.error<=Mathf.Min(tolerance,best.error+Mathf.Max(.00005f,extent*.001f))).ToList();
                var distinct=new List<Fit>{best};
                foreach(var f in plausible.Skip(1))
                    if(distinct.All(d=>matches.Any(m=>(f.Map(Vec(m.source.tailWorld))-d.Map(Vec(m.source.tailWorld))).magnitude>tolerance)))distinct.Add(f);
                Action<Fit> apply=f=>{
                    if(!EditorUtility.DisplayDialog("Importar extremidades do Blender",
                        $"{matches.Count}/{unity.Length} bones correspondentes.\n{f.Label}\nSubstituir calibrações destes bones? Os sockets serão preservados.","Importar","Cancelar"))return;
                    Undo.RecordObject(profile,"Importar endpoints Blender");
                    int imported=0;
                    foreach(var m in matches)
                    {
                        var tail=m.bone.InverseTransformVector(root.TransformVector(f.Map(Vec(m.source.tailWorld))-f.Map(m.from)));
                        if(tail.sqrMagnitude<1e-12f)continue;
                        var path=PathOf(m.bone,root);var old=profile.FindBone(path);
                        if(old==null){old=new BoneEndpointEntry{bonePath=path};profile.bones.Add(old);}
                        old.tailLocal=tail;old.source=BoneEndpointSource.BlenderRest;imported++;
                    }
                    profile.calibrationReport=$"Blender: {candidates[0].o.name} | {imported}/{unity.Length} bones | {f.Label}";
                    EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();refreshed?.Invoke();
                };
                if(distinct.Count==1){apply(best);return;}
                // A planar rig cannot disambiguate the missing axis solely from head positions.
                EditorUtility.DisplayDialog("Eixos ambíguos","Mais de uma conversão explica os Heads. Selecione explicitamente o mapeamento Blender → Unity de acordo com sua exportação FBX. Nenhum dado será salvo até confirmar.","Escolher");
                var menu=new GenericMenu();
                foreach(var f in distinct){var choice=f;menu.AddItem(new GUIContent(choice.Label),false,()=>apply(choice));}
                menu.ShowAsContext();
            }
            catch(Exception e){EditorUtility.DisplayDialog("Importação não realizada",e.Message,"OK");}
        }
    }
}
