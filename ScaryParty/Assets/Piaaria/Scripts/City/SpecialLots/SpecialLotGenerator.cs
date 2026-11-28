using System;
using System.Collections.Generic;
using UnityEngine;

namespace ScaryParty.City.SpecialLots
{
    /// <summary>
    /// Orquestra a instanciação dos lotes especiais a partir dos SpecialLotLayouts já planejados.
    /// Não toma decisões geométricas aleatórias fora do layout recebido.
    /// </summary>
    public static class SpecialLotGenerator
    {
        public static Func<SpecialLotLayout, CityConfig, float, Transform, GameObject> CourtAssemblerDelegate;
        public static Func<SpecialLotLayout, CityConfig, float, Transform, GameObject> PlazaAssemblerDelegate;

        public static List<GameObject> Generate(
            IReadOnlyList<SpecialLotLayout> lots,
            CityConfig config,
            Transform specialLotsRoot)
        {
            var spawned = new List<GameObject>();
            if (lots == null || lots.Count == 0 || specialLotsRoot == null)
            {
                return spawned;
            }

            float groundY = 0.02f + (config != null && config.sidewalkHeight > 0f ? config.sidewalkHeight : 0.15f);

            Transform courtsGroup = EnsureChildGroup(specialLotsRoot, "Courts");
            Transform plazasGroup = EnsureChildGroup(specialLotsRoot, "Plazas");

            for (int i = 0; i < lots.Count; i++)
            {
                SpecialLotLayout lot = lots[i];
                if (lot == null) continue;

                GameObject go = null;
                if (lot.lotType == SpecialLotType.Court)
                {
                    if (CourtAssemblerDelegate != null)
                    {
                        go = CourtAssemblerDelegate(lot, config, groundY, courtsGroup);
                    }
                    else
                    {
                        go = CourtAssembler.AssembleCourt(lot, config, groundY, courtsGroup);
                    }
                }
                else
                {
                    if (PlazaAssemblerDelegate != null)
                    {
                        go = PlazaAssemblerDelegate(lot, config, groundY, plazasGroup);
                    }
                    else
                    {
                        go = PlazaAssembler.AssemblePlaza(lot, config, groundY, plazasGroup);
                    }
                }

                if (go != null)
                {
                    spawned.Add(go);
                }
            }

            return spawned;
        }

        public static GameObject CreateFallbackLotRoot(SpecialLotLayout lot, float groundY, Transform parent)
        {
            var root = new GameObject(string.IsNullOrWhiteSpace(lot.lotId) ? $"SpecialLot_{lot.blockIndex}" : lot.lotId);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(lot.worldCenter.x, groundY, lot.worldCenter.z);
            root.transform.rotation = Quaternion.Euler(0f, lot.yawDegrees, 0f);

            var anchorsGroup = new GameObject("Anchors");
            anchorsGroup.transform.SetParent(root.transform, false);
            var centerAnchor = new GameObject("Center");
            centerAnchor.transform.SetParent(anchorsGroup.transform, false);
            centerAnchor.transform.localPosition = Vector3.zero;
            return root;
        }

        private static Transform EnsureChildGroup(Transform root, string groupName)
        {
            Transform existing = root.Find(groupName);
            if (existing != null) return existing;
            GameObject go = new GameObject(groupName);
            go.transform.SetParent(root, false);
            return go.transform;
        }
    }
}
