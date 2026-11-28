using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using ScaryParty.Pizzeria.Authoring;
using ScaryParty.Pizzeria.Composition;

namespace ScaryParty.Navigation.Core
{
    // One owned, continuous bake; exterior/interior sources are classified separately.
    // Never collect scene-wide: the NGO pizzeria may be outside the procedural hierarchy.
    public class NavigationWorldManager : MonoBehaviour
    {
        public static NavigationWorldManager Instance { get; private set; }
        [Header("Legacy surfaces (disabled when managed bake takes ownership)")]
        public NavMeshSurface citySurface;
        public NavMeshSurface pizzeriaInteriorSurface;
        [SerializeField] private bool _isReady;
        public bool IsReady => _isReady;
        public int ExteriorSources { get; private set; }
        public int InteriorSources { get; private set; }
        public int IgnoredColliders { get; private set; }
        public string LastBuildStatus { get; private set; } = "Not built";
        public event Action OnNavigationReady;

        private NavMeshData _data;
        private NavMeshDataInstance _instance;
        private AsyncOperation _operation;
        private readonly List<Mesh> _temporaryMeshes = new List<Mesh>();
        private Vector3 _expectedPizzeria;
        private bool _expectPizzeria;

        private void Awake() { Instance = this; }
        private void OnDisable()
        {
            InvalidateNavigation();
            if (Instance == this) Instance = null;
        }
        private void OnDestroy()
        {
            InvalidateNavigation();
            if (Instance == this) Instance = null;
        }

        public static NavigationWorldManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var found = FindFirstObjectByType<NavigationWorldManager>();
            if (found != null) return Instance = found;
            var root = GameObject.Find("__City__");
            return Instance = (root != null ? root : new GameObject("NavigationWorldManager")).AddComponent<NavigationWorldManager>();
        }

        public void BuildCityNavMesh() { BuildCityNavMesh(_expectedPizzeria, _expectPizzeria); }
        public void BuildCityNavMesh(Vector3 expectedPizzeria, bool expectPizzeria)
        {
            InvalidateNavigation();
            Instance = this;
            _expectedPizzeria = expectedPizzeria;
            _expectPizzeria = expectPizzeria;
            LastBuildStatus = "Building";
            if (Application.isPlaying) StartCoroutine(BuildRoutine());
            else BuildImmediate();
        }

        private Transform CityRoot()
        {
            return name == "__City__" ? transform : GameObject.Find("__City__")?.transform;
        }

        private Transform FindPizzeria()
        {
            var city = CityRoot();
            var local = city != null ? city.GetComponentInChildren<PizzeriaRoot>() : null;
            if (local != null) return local.transform;
            PizzeriaRoot best = null;
            float distance = float.PositiveInfinity;
            foreach (var root in FindObjectsByType<PizzeriaRoot>(FindObjectsSortMode.None))
            {
                float d = (root.transform.position - _expectedPizzeria).sqrMagnitude;
                if (d < distance) { best = root; distance = d; }
            }
            return best != null && (!_expectPizzeria || distance < 4f) ? best.transform : null;
        }

        private IEnumerator BuildRoutine()
        {
            yield return null;
            // Remote NGO spawn may arrive after local procedural generation.
            float deadline = Time.realtimeSinceStartup + 12f;
            while (_expectPizzeria && FindPizzeria() == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            if (_expectPizzeria && FindPizzeria() == null)
            {
                LastBuildStatus = "Waiting for network pizzeria";
                Debug.LogWarning("[Navigation] Pizzeria not present yet; waiting before bake.");
                while (_expectPizzeria && FindPizzeria() == null) yield return null;
            }

            if (!Prepare(out var sources, out var bounds, out var settings)) yield break;
            _data = new NavMeshData(settings.agentTypeID);
            _operation = NavMeshBuilder.UpdateNavMeshDataAsync(_data, settings, sources, bounds);
            if (_operation != null) yield return _operation;
            _operation = null;
            Publish();
        }

        private void BuildImmediate()
        {
            if (!Prepare(out var sources, out var bounds, out var settings)) return;
            _data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            Publish();
        }

        private bool Prepare(out List<NavMeshBuildSource> sources, out Bounds bounds, out NavMeshBuildSettings settings)
        {
            sources = new List<NavMeshBuildSource>();
            bounds = new Bounds();
            settings = NavMesh.GetSettingsByID(0);
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.1f;
            ExteriorSources = InteriorSources = IgnoredColliders = 0;
            var city = CityRoot();
            var pizzeria = FindPizzeria();
            if (city == null) { LastBuildStatus = "No generated city"; return false; }

            // Prevent legacy surfaces from registering a second mesh over our data.
            DisableSurfaces(city);
            if (pizzeria != null && !pizzeria.IsChildOf(city)) DisableSurfaces(pizzeria);
            foreach (var branch in new[] { "Streets", "Blocks", "Intersections" })
            {
                var root = city.Find(branch);
                if (root != null) Collect(root, pizzeria, false, sources, ref bounds);
            }
            ExteriorSources = sources.Count;
            if (pizzeria != null)
            {
                Collect(pizzeria, pizzeria, true, sources, ref bounds);
                AddMissingFloorSources(pizzeria, sources, ref bounds);
            }
            InteriorSources = sources.Count - ExteriorSources;
            foreach (var crossing in city.GetComponentsInChildren<PedestrianCrossing>())
            {
                Vector3 delta = crossing.waitingPointB - crossing.waitingPointA;
                delta.y = 0;
                if (delta.sqrMagnitude < 0.01f) continue;
                var center = (crossing.waitingPointA + crossing.waitingPointB) * 0.5f;
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.ModifierBox,
                    area = NavMesh.GetAreaFromName(NavigationRegion.AreaCrosswalk),
                    transform = Matrix4x4.TRS(center, Quaternion.LookRotation(delta.normalized), Vector3.one),
                    size = new Vector3(Mathf.Max(1.2f, crossing.crossingWidth), 2f, delta.magnitude + 0.4f)
                });
            }
            bool hasInteriorFloor = sources.Exists(x => x.area == NavMesh.GetAreaFromName(NavigationRegion.AreaPizzeriaInterior));
            if (ExteriorSources == 0 || (_expectPizzeria && !hasInteriorFloor))
            {
                LastBuildStatus = "Missing required navigation sources";
                Debug.LogError("[Navigation] " + LastBuildStatus);
                return false;
            }
            bounds.Expand(new Vector3(2f, 4f, 2f));
            return true;
        }

        private static void DisableSurfaces(Transform root)
        {
            foreach (var surface in root.GetComponentsInChildren<NavMeshSurface>(true))
            {
                surface.RemoveData();
                surface.enabled = false;
            }
        }

        private static bool ContainsAny(string name, params string[] values)
        {
            foreach (var value in values) if (name.Contains(value)) return true;
            return false;
        }

        // Public for diagnostics/tests; identity takes precedence for architectural floors.
        public static bool IsInteriorFloor(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent)
            {
                var identity = t.GetComponent<PizzeriaNodeIdentity>();
                if (identity != null && identity.category == PizzeriaHierarchyCategory.Architecture_Floors) return true;
                string n = t.name.ToLowerInvariant();
                if (n == "parkinglotpad" || n == "floor" || n.StartsWith("floor_") || n.StartsWith("piso") || n.StartsWith("chao") || n.StartsWith("chão")) return true;
            }
            return false;
        }

        public static bool IgnoreInterior(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent)
            {
                var identity = t.GetComponent<PizzeriaNodeIdentity>();
                if (identity != null && (identity.category == PizzeriaHierarchyCategory.Architecture_Ceilings ||
                    identity.category == PizzeriaHierarchyCategory.Utensils ||
                    identity.category == PizzeriaHierarchyCategory.Anchors)) return true;
                string n = t.name.ToLowerInvariant();
                if (ContainsAny(n, "abertura", "ceiling", "tetosgerados", "roof_", "deliverymotorcycle", "stripeleft", "striperight", "utensil", "ingredient", "ingrediente", "spawnanchor", "workpoint", "interactionanchor")) return true;
            }
            return false;
        }

        private void Collect(Transform root, Transform pizzeria, bool interior, List<NavMeshBuildSource> sources, ref Bounds bounds)
        {
            foreach (var c in root.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy ||
                    (!interior && pizzeria != null && (c.transform == pizzeria || c.transform.IsChildOf(pizzeria))) ||
                    c.GetComponentInParent<NavMeshAgent>() != null ||
                    (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) ||
                    (interior && IgnoreInterior(c.transform, root)))
                { IgnoredColliders++; continue; }

                bool floor = interior && IsInteriorFloor(c.transform, root);
                string n = c.name.ToLowerInvariant();
                if (!interior && c is MeshCollider road && road.sharedMesh != null &&
                    road.sharedMesh.name == "UnifiedRoadMesh" && road.sharedMesh.subMeshCount >= 2)
                {
                    AddRoadSubmesh(road, 0, NavigationRegion.AreaRoad, sources, ref bounds);
                    AddRoadSubmesh(road, 1, NavigationRegion.AreaSidewalk, sources, ref bounds);
                    continue;
                }
                bool ground = !interior && (n.StartsWith("blockground") || n.StartsWith("sidewalk") ||
                    n.StartsWith("street") || n.StartsWith("road") || n.StartsWith("intersection") ||
                    n.Contains("parkingfloor") || n.Contains("courtground") || n.Contains("plazaground"));
                int area = floor ? NavMesh.GetAreaFromName(n == "parkinglotpad" ? NavigationRegion.AreaSidewalk : NavigationRegion.AreaPizzeriaInterior) :
                    ground ? NavMesh.GetAreaFromName(NavigationRegion.AreaSidewalk) : 1;
                if (TryColliderSource(c, area, out var source))
                {
                    AddSource(source, c.bounds, sources, ref bounds);
                }
                else IgnoredColliders++;
            }
        }

        private static bool TryColliderSource(Collider c, int area, out NavMeshBuildSource source)
        {
            source = new NavMeshBuildSource { area = area, component = c, transform = c.transform.localToWorldMatrix };
            if (c is MeshCollider mesh && mesh.sharedMesh != null)
            { source.shape = NavMeshBuildSourceShape.Mesh; source.sourceObject = mesh.sharedMesh; return true; }
            if (c is BoxCollider box)
            {
                source.shape = NavMeshBuildSourceShape.Box; source.size = box.size;
                source.transform *= Matrix4x4.Translate(box.center); return true;
            }
            if (c is SphereCollider sphere)
            {
                source.shape = NavMeshBuildSourceShape.Sphere; source.size = Vector3.one * sphere.radius * 2f;
                source.transform *= Matrix4x4.Translate(sphere.center); return true;
            }
            if (c is CapsuleCollider capsule)
            {
                source.shape = NavMeshBuildSourceShape.Capsule;
                source.size = new Vector3(capsule.radius * 2f, capsule.height, capsule.radius * 2f);
                Quaternion rot = capsule.direction == 0 ? Quaternion.Euler(0, 0, 90) :
                    capsule.direction == 2 ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
                source.transform *= Matrix4x4.TRS(capsule.center, rot, Vector3.one); return true;
            }
            return false;
        }

        private void AddRoadSubmesh(MeshCollider road, int index, string area, List<NavMeshBuildSource> sources, ref Bounds bounds)
        {
            var original = road.sharedMesh;
            var indices = original.GetTriangles(index);
            if (indices.Length == 0) return;
            var mesh = new Mesh { name = "Navigation_" + area, indexFormat = original.indexFormat };
            mesh.vertices = original.vertices;
            mesh.triangles = indices;
            mesh.RecalculateBounds();
            _temporaryMeshes.Add(mesh);
            AddSource(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = mesh,
                transform = road.transform.localToWorldMatrix, area = NavMesh.GetAreaFromName(area) },
                road.bounds, sources, ref bounds);
        }

        private static void AddMissingFloorSources(Transform root, List<NavMeshBuildSource> sources, ref Bounds bounds)
        {
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || !IsInteriorFloor(mf.transform, root) || IgnoreInterior(mf.transform, root)) continue;
                if (mf.GetComponent<Collider>() != null || mf.GetComponentInParent<Collider>() != null) continue;
                var renderer = mf.GetComponent<Renderer>();
                if (renderer == null || !renderer.enabled) continue;
                AddSource(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = mf.sharedMesh,
                    transform = mf.transform.localToWorldMatrix, area = NavMesh.GetAreaFromName(NavigationRegion.AreaPizzeriaInterior) },
                    renderer.bounds, sources, ref bounds);
            }
        }

        private static void AddSource(NavMeshBuildSource source, Bounds sourceBounds, List<NavMeshBuildSource> sources, ref Bounds bounds)
        {
            if (sources.Count == 0) bounds = sourceBounds;
            else bounds.Encapsulate(sourceBounds);
            sources.Add(source);
        }

        private void Publish()
        {
            if (_data == null) { LastBuildStatus = "Bake returned no data"; return; }
            _instance = NavMesh.AddNavMeshData(_data);
            var triangles = NavMesh.CalculateTriangulation();
            _isReady = _instance.valid && triangles.indices.Length >= 3;
            LastBuildStatus = _isReady ? $"Built: {ExteriorSources} exterior, {InteriorSources} interior, {IgnoredColliders} ignored" : "Empty NavMesh";
            if (_isReady) { Debug.Log("[Navigation] " + LastBuildStatus); OnNavigationReady?.Invoke(); }
            else Debug.LogError("[Navigation] " + LastBuildStatus);
        }

        public void InvalidateNavigation()
        {
            _isReady = false;
            LastBuildStatus = "Not built";
            StopAllCoroutines();
            if (_operation != null && !_operation.isDone && _data != null) NavMeshBuilder.Cancel(_data);
            _operation = null;
            if (_instance.valid) _instance.Remove();
            if (_data != null) DisposeObject(_data);
            _data = null;
            foreach (var mesh in _temporaryMeshes) if (mesh != null) DisposeObject(mesh);
            _temporaryMeshes.Clear();
        }

        private static void DisposeObject(UnityEngine.Object obj)
        {
            if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }

        public static bool TrySampleNear(Vector3 position, out NavMeshHit hit, float distance, int mask, float vertical = 0.55f)
        {
            return NavMesh.SamplePosition(position, out hit, distance, mask) &&
                Mathf.Abs(hit.position.y - position.y) <= vertical;
        }

        public bool SamplePosition(Vector3 sourcePosition, out Vector3 snappedPosition, float maxDistance = 0.85f, int areaMask = NavMesh.AllAreas)
        {
            bool ok = TrySampleNear(sourcePosition, out var hit, Mathf.Min(maxDistance, 1.25f), areaMask);
            snappedPosition = ok ? hit.position : sourcePosition;
            return ok;
        }

        public bool CalculatePath(Vector3 source, Vector3 destination, out NavMeshPath path, int areaMask = NavMesh.AllAreas)
        {
            path = new NavMeshPath();
            return SamplePosition(source, out var start, 0.85f, areaMask) &&
                SamplePosition(destination, out var end, 0.85f, areaMask) &&
                NavMesh.CalculatePath(start, end, areaMask, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        public bool IsReachable(Vector3 from, Vector3 to, int areaMask = NavMesh.AllAreas)
        { return CalculatePath(from, to, out _, areaMask); }
    }
}
