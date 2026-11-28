using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using ScaryParty.Navigation.Core;

namespace ScaryParty.City.Editor
{
    public class CityNavigationValidatorWindow : OdinEditorWindow
    {
        [MenuItem("Tools/Scary Party/Wizards/Cidade/Validador de Navegação e População", false, 52)]
        public static void OpenWindow()
        {
            GetWindow<CityNavigationValidatorWindow>("City Nav Validator").Show();
        }

        [Title("Validação de Navegação e População", "Ferramenta de Auditoria Procedural")]
        [InfoBox("Audita a geometria das calçadas, conectividade do NavMesh, entradas de edifícios e distribuição de delivery.")]

        [PropertySpace(10)]
        [ReadOnly]
        public string validationStatus = "Não auditado";

        [ReadOnly]
        public int totalBuildingsFound = 0;

        [ReadOnly]
        public int validEntrancesOnNavMesh = 0;

        [ReadOnly]
        public int reachableToPizzeria = 0;

        [ReadOnly]
        public int deliveryPointsCount = 0;

        [ReadOnly]
        public int pedestrianCrossingsCount = 0;

        [ShowInInspector, ReadOnly]
        public string BakeStatus => NavigationWorldManager.Instance != null ? NavigationWorldManager.Instance.LastBuildStatus : "Sem gerenciador";

        [Button("Reconstruir NavMesh atual", ButtonSizes.Large)]
        public void RebuildNavigation()
        {
            var manager = NavigationWorldManager.Instance ?? UnityEngine.Object.FindFirstObjectByType<NavigationWorldManager>();
            if (manager == null) { validationStatus = "Gere a cidade primeiro."; return; }
            manager.BuildCityNavMesh();
        }

        private static Vector3 FindEntrance()
        {
            var root = UnityEngine.Object.FindFirstObjectByType<ScaryParty.Pizzeria.Composition.PizzeriaRoot>();
            if (root == null) return Vector3.zero;
            if (root.entranceAnchor != null) return root.entranceAnchor.position;
            var footprint = root.GetComponent<ScaryParty.Pizzeria.Composition.PizzeriaFootprint>();
            if (footprint != null && footprint.entranceAnchor != null) return footprint.entranceAnchor.position;
            foreach (var child in root.GetComponentsInChildren<Transform>())
                if (child.name == "EntranceAnchor") return child.position;
            return Vector3.zero;
        }

        [Button("Validar Cidade Atual no Scene", ButtonSizes.Large)]
        [GUIColor(0.2f, 0.8f, 0.3f)]
        public void ValidateCurrentCity()
        {
            CityGenerator generator = UnityEngine.Object.FindFirstObjectByType<CityGenerator>();
            if (generator == null)
            {
                validationStatus = "Erro: Nenhum CityGenerator encontrado na cena.";
                return;
            }

            var buildings = UnityEngine.Object.FindObjectsByType<CityBuilding>(FindObjectsSortMode.None);
            totalBuildingsFound = buildings.Length;

            var dps = UnityEngine.Object.FindObjectsByType<DeliveryPoint>(FindObjectsSortMode.None);
            deliveryPointsCount = dps.Length;

            var crossings = UnityEngine.Object.FindObjectsByType<PedestrianCrossing>(FindObjectsSortMode.None);
            pedestrianCrossingsCount = crossings.Length;

            Vector3 pizzeriaEntrance = FindEntrance();

            var manager = NavigationWorldManager.Instance;
            if (manager == null || !manager.IsReady) { validationStatus = "NavMesh não pronto. Reconstrua antes de validar."; return; }
            var report = NavigationValidationService.ValidateCityNavigation(pizzeriaEntrance, buildings);

            validEntrancesOnNavMesh = report.ValidEntrances;
            reachableToPizzeria = report.ReachableEntrancesToPizzeria;
            validationStatus = report.Summary;

            Debug.Log($"[CityNavigationValidator] {validationStatus}");
        }

        [Button("Executar Bateria de Testes (20 Seeds)", ButtonSizes.Medium)]
        [GUIColor(0.3f, 0.6f, 0.9f)]
        public void RunBatchValidation20Seeds()
        {
            CityGenerator generator = UnityEngine.Object.FindFirstObjectByType<CityGenerator>();
            if (generator == null || generator.config == null)
            {
                validationStatus = "Erro: CityGenerator ou CityConfig não configurados.";
                return;
            }

            if (Application.isPlaying) { validationStatus = "Execute em Edit Mode."; return; }
            int successCount = 0;
            int totalSeeds = 20;

            for (int i = 1; i <= totalSeeds; i++)
            {
                int testSeed = i * 1337 + 42;
                if (!generator.TryGenerateEditorWithSeed(testSeed)) continue;

                var buildings = UnityEngine.Object.FindObjectsByType<CityBuilding>(FindObjectsSortMode.None);
                Vector3 pEntrance = FindEntrance();
                if (NavigationWorldManager.Instance == null || !NavigationWorldManager.Instance.IsReady) continue;
                var report = NavigationValidationService.ValidateCityNavigation(pEntrance, buildings);

                if (report.PizzeriaReachable && report.TotalBuildings > 0 && report.ReachableEntrancesToPizzeria == report.TotalBuildings)
                {
                    successCount++;
                }
            }

            validationStatus = $"Bateria de 20 Seeds Concluída: {successCount}/{totalSeeds} seeds com 100% das entradas conectadas à pizzaria.";
            Debug.Log($"[CityNavigationValidator] {validationStatus}");
        }
    }
}
