using System;
using System.Collections.Generic;
using UnityEngine;
using ScaryParty.City.Structures;

public partial class CityGenerator
{
    private CityDynamicProp[] dynamicProps = Array.Empty<CityDynamicProp>();
    private readonly List<CityDynamicPropNetwork> structureProxies = new List<CityDynamicPropNetwork>();
    private uint dynamicSignature;
    private bool dynamicReady;

    private bool HasStructureNetworkPrefab()
    {
        var prefab = config != null && config.structureCatalog != null ? config.structureCatalog.dynamicNetworkPrefab : null;
        if (prefab == null || prefab.GetComponent<CityDynamicPropNetwork>() == null || NetworkManager == null) return false;
        foreach (var list in NetworkManager.NetworkConfig.Prefabs.NetworkPrefabsLists)
            if (list != null) foreach (var item in list.PrefabList) if (item.Prefab == prefab) return true;
        return false;
    }
    private void PrepareStructurePhysics()
    {
        var all = new List<CityDynamicProp>(GeneratedRoot.GetComponentsInChildren<CityDynamicProp>());
        all.Sort((a,b) => string.CompareOrdinal(a.stableId,b.stableId));
        var ids = new HashSet<string>(StringComparer.Ordinal);
        bool valid = !IsSpawned || HasStructureNetworkPrefab();
        if (!valid && all.Count > 0) Debug.LogWarning("[City Props] Prefab físico não registrado. Reabra Criar Catálogo de Estruturas antes de iniciar a sessão. Objetos permanecem estáticos.");
        foreach (var p in all)
            if (string.IsNullOrWhiteSpace(p.stableId) || System.Text.Encoding.UTF8.GetByteCount(p.stableId)>125 || !ids.Add(p.stableId))
            { Debug.LogError("ID físico inválido/duplicado: " + p.stableId); valid = false; }
        for (int i=0;i<all.Count;i++) all[i].simulationAllowed = valid && i<32;
    }
    private void ResetStructurePhysics()
    {
        foreach (var proxy in structureProxies)
            if (proxy != null && proxy.IsSpawned && proxy.IsServer) proxy.NetworkObject.Despawn();
        structureProxies.Clear(); dynamicReady=false; dynamicProps=Array.Empty<CityDynamicProp>();
    }
    public CityDynamicProp FindStructurePhysicsTarget(string id, uint signature)
    {
        if (!dynamicReady || signature != dynamicSignature) return null;
        foreach (var p in dynamicProps) if (p != null && p.stableId == id) return p;
        return null;
    }
    private void Update()
    {
        if(!Application.isPlaying || ShowcaseMode || !NavigationReady || GeneratedRoot==null || dynamicReady)return;
        var all=new List<CityDynamicProp>(GeneratedRoot.GetComponentsInChildren<CityDynamicProp>());
        all.RemoveAll(p => !p.simulationAllowed); all.Sort((a,b)=>string.CompareOrdinal(a.stableId,b.stableId));
        dynamicProps=all.ToArray(); dynamicSignature=CityStructureSignature.Compute(config.structureCatalog);
        foreach(var p in dynamicProps)
        {
            p.Initialize(IsSpawned&&!IsServer);
            if (!IsSpawned || !IsServer) continue;
            var obj = Instantiate(config.structureCatalog.dynamicNetworkPrefab, p.transform.position, p.transform.rotation);
            var proxy = obj.GetComponent<CityDynamicPropNetwork>();
            proxy.BindServer(this,p,dynamicSignature); proxy.NetworkObject.Spawn(); structureProxies.Add(proxy);
        }
        dynamicReady=true;
    }
}
