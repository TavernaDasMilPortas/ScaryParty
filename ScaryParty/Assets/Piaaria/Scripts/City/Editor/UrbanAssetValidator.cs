using System.Collections.Generic;
using System.Text;
using ScaryParty.City.SpecialLots;
using ScaryParty.City.UrbanProps;
using UnityEditor;
using UnityEngine;

namespace ScaryParty.City.Editor.Urban
{
    public class UrbanValidationReport
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Passes = new List<string>();

        public bool IsValid => Errors.Count == 0;

        public string FormatSummary()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Validação Urbana: {(IsValid ? "APROVADO" : "COM ERROS")} ({Passes.Count} OK, {Warnings.Count} avisos, {Errors.Count} erros)");
            if (Errors.Count > 0)
            {
                sb.AppendLine("\nERROS:");
                for (int i = 0; i < Errors.Count; i++) sb.AppendLine("  - " + Errors[i]);
            }
            if (Warnings.Count > 0)
            {
                sb.AppendLine("\nAVISOS:");
                for (int i = 0; i < Warnings.Count; i++) sb.AppendLine("  - " + Warnings[i]);
            }
            if (Passes.Count > 0)
            {
                sb.AppendLine("\nVERIFICAÇÕES OK:");
                for (int i = 0; i < Passes.Count; i++) sb.AppendLine("  - " + Passes[i]);
            }
            return sb.ToString();
        }
    }

    public static class UrbanAssetValidator
    {
        [MenuItem("Tools/Scary Party/Uso Comum/Cidade/Validar Conteúdo Urbano", false, 171)]
        public static void ValidateMenuItem()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<UrbanPropCatalog>(UrbanAssetImporter.CatalogPath);
            var court = AssetDatabase.LoadAssetAtPath<CourtProfile>(UrbanAssetImporter.CourtProfilePath);
            var plaza = AssetDatabase.LoadAssetAtPath<PlazaProfile>(UrbanAssetImporter.PlazaProfilePath);
            var props = AssetDatabase.LoadAssetAtPath<UrbanPropProfile>(UrbanAssetImporter.PropProfilePath);

            UrbanValidationReport report = ValidateAll(catalog, court, plaza, props);
            string text = report.FormatSummary();
            Debug.Log("[UrbanAssetValidator]\n" + text);
            EditorUtility.DisplayDialog("Validação do Conteúdo Urbano", text, "OK");
        }

        public static UrbanValidationReport ValidateAll(
            UrbanPropCatalog catalog,
            CourtProfile courtProfile,
            PlazaProfile plazaProfile,
            UrbanPropProfile propProfile)
        {
            var report = new UrbanValidationReport();

            if (catalog == null)
            {
                report.Errors.Add("UrbanPropCatalog ausente.");
                return report;
            }

            if (!catalog.Validate(out var catErrors, out var catWarnings))
            {
                report.Errors.AddRange(catErrors);
            }
            report.Warnings.AddRange(catWarnings);

            string[] requiredIds =
            {
                UrbanPropCatalog.IdCourtGoal,
                UrbanPropCatalog.IdCourtFenceSolid,
                UrbanPropCatalog.IdCourtFenceHole01,
                UrbanPropCatalog.IdCourtFenceHole02,
                UrbanPropCatalog.IdPlazaTree01,
                UrbanPropCatalog.IdPlazaTree02,
                UrbanPropCatalog.IdPlazaTree03,
                UrbanPropCatalog.IdPlazaBench,
                UrbanPropCatalog.IdStreetBusStop,
                UrbanPropCatalog.IdStreetBikeRack,
                UrbanPropCatalog.IdStreetNameSign,
                UrbanPropCatalog.IdStreetTrafficSign,
                UrbanPropCatalog.IdStreetTrafficLight
            };

            for (int i = 0; i < requiredIds.Length; i++)
            {
                UrbanPropDefinition def = catalog.GetById(requiredIds[i]);
                if (def == null)
                {
                    report.Errors.Add($"Definição obrigatória '{requiredIds[i]}' ausente no catálogo.");
                    continue;
                }

                if (!def.HasValidVisualSource())
                {
                    report.Errors.Add($"'{def.propId}' sem prefab ou sourceModelFallback.");
                    continue;
                }

                GameObject rootObj = def.prefab != null
                    ? UnityEngine.Object.Instantiate(def.prefab, Vector3.zero, Quaternion.identity)
                    : UrbanPrefabRuntimeFactory.BuildWrappedInstanceFromSource(def, def.sourceModelFallback, Vector3.zero, Quaternion.identity, null);

                try
                {
                    if (rootObj.GetComponentInChildren<Rigidbody>(true) != null)
                    {
                        report.Errors.Add($"'{def.propId}' contém Rigidbody indevido.");
                    }

                    if (!UrbanPrefabRuntimeFactory.TryComputeBoundsInRootSpace(rootObj.transform, rootObj, out Bounds b))
                    {
                        report.Errors.Add($"'{def.propId}' não possui Renderer com malha válida.");
                    }
                    else
                    {
                        if (float.IsNaN(b.size.x) || float.IsInfinity(b.size.x) || b.size.sqrMagnitude < 0.0001f)
                        {
                            report.Errors.Add($"'{def.propId}' possui bounds inválidos: {b.size}.");
                        }
                        else if (Mathf.Abs(b.min.y) > 0.08f)
                        {
                            report.Warnings.Add($"'{def.propId}' base minY={b.min.y:F3} (esperado ~0.000).");
                        }
                    }

                    if (rootObj.GetComponentsInChildren<Collider>(true).Length == 0)
                    {
                        report.Warnings.Add($"'{def.propId}' não possui nenhum Collider.");
                    }

                    if (def.category == UrbanPropCategory.TrafficLight)
                    {
                        bool hasRed = FindChildContains(rootObj.transform, "Cube.003") != null;
                        bool hasYellow = FindChildContains(rootObj.transform, "Cube.002") != null;
                        bool hasGreen = FindChildContains(rootObj.transform, "Cube.001") != null;
                        if (!hasRed || !hasYellow || !hasGreen)
                        {
                            report.Errors.Add($"'{def.propId}' não possui as 3 lentes esperadas (Cube.001/002/003).");
                        }
                    }

                    report.Passes.Add($"'{def.propId}' verificado ({(def.prefab != null ? "prefab" : "fallback")}).");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(rootObj);
                }
            }

            if (courtProfile == null) report.Warnings.Add("CourtProfile não atribuído.");
            else if (courtProfile.presets == null || courtProfile.presets.Count == 0) report.Errors.Add("CourtProfile sem presets.");
            else report.Passes.Add($"CourtProfile OK ({courtProfile.presets.Count} presets).");

            if (plazaProfile == null) report.Warnings.Add("PlazaProfile não atribuído.");
            else if (plazaProfile.presets == null || plazaProfile.presets.Count == 0) report.Errors.Add("PlazaProfile sem presets.");
            else report.Passes.Add($"PlazaProfile OK ({plazaProfile.presets.Count} presets).");

            if (propProfile == null) report.Warnings.Add("UrbanPropProfile não atribuído.");
            else if (propProfile.streetNames == null || propProfile.streetNames.Count == 0) report.Warnings.Add("UrbanPropProfile sem lista de nomes de rua.");
            else report.Passes.Add($"UrbanPropProfile OK ({propProfile.streetNames.Count} nomes de rua).");

            return report;
        }

        private static Transform FindChildContains(Transform root, string partial)
        {
            if (root == null) return null;
            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] != null && children[i].name.Contains(partial))
                {
                    return children[i];
                }
            }
            return null;
        }
    }
}
