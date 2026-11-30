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
        private readonly List<NavMeshLink> _runtimeLinks = new List<NavMeshLink>();
        private Vector3 _expectedPizzeria;
        private bool _expectPizzeria;

        private void Awake() { Instance = this; }
        private void OnDisable()
        {
            if (Application.isPlaying && LastBuildStatus == "Building")
            {
                UnityEngine.Debug.LogWarning($"[Navigation] NavigationWorldManager '{name}' foi desativado durante o bake da NavMesh!");
            }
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
            var allRoots = FindObjectsByType<PizzeriaRoot>(FindObjectsSortMode.None);
            foreach (var root in allRoots)
            {
                float d = (root.transform.position - _expectedPizzeria).sqrMagnitude;
                if (d < distance) { best = root; distance = d; }
            }
            if (best != null && (!_expectPizzeria || distance < 16f || allRoots.Length == 1))
                return best.transform;
            return null;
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
                UnityEngine.Debug.LogWarning("[Navigation] Pizzeria not present yet; waiting before bake.");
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
            settings.voxelSize = 0.08f;
            ExteriorSources = InteriorSources = IgnoredColliders = 0;
            var city = CityRoot();
            var pizzeria = FindPizzeria();
            if (city == null)
            {
                LastBuildStatus = "No generated city";
                UnityEngine.Debug.LogError("[Navigation] " + LastBuildStatus);
                return false;
            }

            // Prevent legacy surfaces from registering a second mesh over our data.
            DisableSurfaces(city);
            if (pizzeria != null && !pizzeria.IsChildOf(city)) DisableSurfaces(pizzeria);
            foreach (var branch in new[] { "Streets", "Blocks", "Intersections" })
            {
                var root = city.Find(branch);
                if (root != null) Collect(root, pizzeria, false, sources, ref bounds);
            }
            AddNonPlayableBlockCores(city, sources, ref bounds);
            ExteriorSources = sources.Count;
            if (pizzeria != null)
            {
                Collect(pizzeria, pizzeria, true, sources, ref bounds);
                AddMissingFloorSources(pizzeria, sources, ref bounds);
                AddMissingInteriorObstacleSources(pizzeria, sources, ref bounds);
                CarveUnderPizzeriaInterior(pizzeria, sources);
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
                UnityEngine.Debug.LogError("[Navigation] " + LastBuildStatus);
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
                if (t.GetComponent<ScaryParty.Pizzeria.Stations.NpcWorkPoint>() != null) return true;
                var identity = t.GetComponent<PizzeriaNodeIdentity>();
                if (identity != null && (identity.category == PizzeriaHierarchyCategory.Architecture_Ceilings ||
                    identity.category == PizzeriaHierarchyCategory.Architecture_Openings ||
                    identity.category == PizzeriaHierarchyCategory.Utensils ||
                    identity.category == PizzeriaHierarchyCategory.Anchors ||
                    identity.visualRole == PizzeriaVisualRole.UtensilVisual ||
                    identity.visualRole == PizzeriaVisualRole.IngredientVisual ||
                    identity.visualRole == PizzeriaVisualRole.PizzaVisual ||
                    identity.visualRole == PizzeriaVisualRole.BoxVisual ||
                    identity.visualRole == PizzeriaVisualRole.PanVisual ||
                    identity.visualRole == PizzeriaVisualRole.BackpackVisual)) return true;
                string n = t.name.ToLowerInvariant();
                if (ContainsAny(n, "abertura", "ceiling", "tetosgerados", "roof_", "deliverymotorcycle", "stripeleft", "striperight", "utensil", "ingredient", "ingrediente", "spawnanchor", "workpoint", "work point", "wordpoint", "word point", "interactionanchor")) return true;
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
                    (c.GetComponentInParent<ScaryParty.City.Structures.CityDynamicProp>() is ScaryParty.City.Structures.CityDynamicProp prop && prop.simulationAllowed) ||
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
                if (HasSolidCollider(mf.transform, root)) continue;
                var renderer = mf.GetComponent<Renderer>();
                if (renderer == null || !renderer.enabled) continue;
                AddMeshOrBoundsSource(mf, renderer, NavMesh.GetAreaFromName(NavigationRegion.AreaPizzeriaInterior), sources, ref bounds);
            }
        }

        private static void AddMissingInteriorObstacleSources(Transform root, List<NavMeshBuildSource> sources, ref Bounds bounds)
        {
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.gameObject.activeInHierarchy || mf.sharedMesh == null) continue;
                if (IsInteriorFloor(mf.transform, root) || IgnoreInterior(mf.transform, root)) continue;
                if (mf.GetComponentInParent<NavMeshAgent>() != null) continue;
                var rb = mf.GetComponentInParent<Rigidbody>();
                if (rb != null && !rb.isKinematic) continue;
                if (HasSolidCollider(mf.transform, root)) continue;
                var renderer = mf.GetComponent<Renderer>();
                if (renderer == null || !renderer.enabled) continue;
                AddMeshOrBoundsSource(mf, renderer, 1, sources, ref bounds); // 1 = Not Walkable
            }
        }

        private static void AddMeshOrBoundsSource(MeshFilter mf, Renderer renderer, int area, List<NavMeshBuildSource> sources, ref Bounds bounds)
        {
            var mesh = mf.sharedMesh;
            if (mesh.isReadable)
            {
                AddSource(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Mesh,
                    sourceObject = mesh,
                    transform = mf.transform.localToWorldMatrix,
                    area = area
                }, renderer.bounds, sources, ref bounds);
                return;
            }

            // Meshes with Read/Write disabled cannot be read by NavMeshBuilder in Player builds;
            // fall back to an oriented Box using the local mesh bounds.
            Bounds localBounds = mesh.bounds;
            AddSource(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                size = localBounds.size,
                transform = mf.transform.localToWorldMatrix * Matrix4x4.Translate(localBounds.center),
                area = area
            }, renderer.bounds, sources, ref bounds);
        }

        private static void CarveUnderPizzeriaInterior(Transform pizzeria, List<NavMeshBuildSource> sources)
        {
            foreach (var r in pizzeria.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!IsInteriorFloor(r.transform, pizzeria) || IgnoreInterior(r.transform, pizzeria)) continue;
                if (r.name.ToLowerInvariant().Contains("parkinglotpad")) continue;

                Bounds b = r.bounds;
                if (b.size.x <= 0.6f || b.size.z <= 0.6f) continue;
                const float height = 2.0f;
                const float clearance = 0.12f;
                Vector3 center = new Vector3(b.center.x, b.min.y - clearance - height * 0.5f, b.center.z);
                Vector3 size = new Vector3(b.size.x - 0.4f, height, b.size.z - 0.4f);
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.ModifierBox,
                    area = 1, // Not Walkable
                    transform = Matrix4x4.TRS(center, Quaternion.identity, Vector3.one),
                    size = size
                });
            }
        }

        private static bool HasSolidCollider(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent)
            {
                foreach (var c in t.GetComponents<Collider>())
                {
                    if (c.enabled && !c.isTrigger) return true;
                }
            }
            return false;
        }

        private void AddNonPlayableBlockCores(Transform city, List<NavMeshBuildSource> sources, ref Bounds bounds)
        {
            var cityGen = city.GetComponent<CityGenerator>() ?? FindFirstObjectByType<CityGenerator>();
            var data = cityGen != null ? cityGen.CityData : null;
            if (data == null || data.blocks == null || data.blocks.Count == 0) return;

            var specialLotBlocks = new HashSet<int>();
            if (data.specialLots != null)
            {
                foreach (var lot in data.specialLots)
                {
                    if (lot != null) specialLotBlocks.Add(lot.blockIndex);
                }
            }

            float inset = cityGen.config != null ? Mathf.Max(1.5f, cityGen.config.sidewalkWidth) : 2.0f;
            for (int i = 0; i < data.blocks.Count; i++)
            {
                var block = data.blocks[i];
                if (block.hasPizzaria || specialLotBlocks.Contains(i)) continue;

                Mesh coreMesh = BuildInsetBlockCoreMesh(block, inset);
                if (coreMesh == null) continue;
                _temporaryMeshes.Add(coreMesh);
                AddSource(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Mesh,
                    sourceObject = coreMesh,
                    transform = Matrix4x4.identity,
                    area = 1 // Not Walkable
                }, coreMesh.bounds, sources, ref bounds);
            }
        }

        public static Mesh BuildInsetBlockCoreMesh(BlockInfo block, float inset)
        {
            Vector3[] basePoly = block.polygon;
            if (basePoly == null || basePoly.Length < 3)
            {
                float hx = block.size.x * 0.5f - inset;
                float hz = block.size.z * 0.5f - inset;
                if (hx <= 0.5f || hz <= 0.5f) return null;
                Vector3 c = block.worldCenter;
                basePoly = new[]
                {
                    new Vector3(c.x - hx, c.y, c.z - hz),
                    new Vector3(c.x + hx, c.y, c.z - hz),
                    new Vector3(c.x + hx, c.y, c.z + hz),
                    new Vector3(c.x - hx, c.y, c.z + hz)
                };
            }
            else
            {
                Vector3[] shrunk = new Vector3[basePoly.Length];
                for (int i = 0; i < basePoly.Length; i++)
                {
                    Vector3 toCenter = block.worldCenter - basePoly[i];
                    toCenter.y = 0f;
                    float dist = toCenter.magnitude;
                    if (dist <= inset + 0.5f) return null;
                    shrunk[i] = basePoly[i] + (toCenter / dist) * inset;
                }
                basePoly = shrunk;
            }

            int n = basePoly.Length;
            float signedArea = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = basePoly[i];
                Vector3 b = basePoly[(i + 1) % n];
                signedArea += (a.x * b.z - b.x * a.z);
            }
            if (signedArea > 0f) Array.Reverse(basePoly);

            float yMin = block.worldCenter.y - 0.5f;
            float yMax = block.worldCenter.y + 3.0f;
            var verts = new Vector3[n * 2 + 2];
            for (int i = 0; i < n; i++)
            {
                verts[i] = new Vector3(basePoly[i].x, yMin, basePoly[i].z);
                verts[n + i] = new Vector3(basePoly[i].x, yMax, basePoly[i].z);
            }
            verts[n * 2] = new Vector3(block.worldCenter.x, yMin, block.worldCenter.z);
            verts[n * 2 + 1] = new Vector3(block.worldCenter.x, yMax, block.worldCenter.z);

            var tris = new List<int>(n * 12);
            int botCenter = n * 2;
            int topCenter = n * 2 + 1;
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                // Top cap
                tris.Add(topCenter); tris.Add(n + i); tris.Add(n + next);
                // Bottom cap
                tris.Add(botCenter); tris.Add(next); tris.Add(i);
                // Side quad
                tris.Add(i); tris.Add(next); tris.Add(n + next);
                tris.Add(i); tris.Add(n + next); tris.Add(n + i);
            }

            var mesh = new Mesh { name = "Navigation_BlockCore" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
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
            if (_isReady) CreateOpeningLinks(FindPizzeria());
            LastBuildStatus = _isReady ? $"Built: {ExteriorSources} exterior, {InteriorSources} interior, {_runtimeLinks.Count} links, {IgnoredColliders} ignored" : "Empty NavMesh";
            if (_isReady) { UnityEngine.Debug.Log("[Navigation] " + LastBuildStatus); OnNavigationReady?.Invoke(); }
            else UnityEngine.Debug.LogError("[Navigation] " + LastBuildStatus);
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
            foreach (var link in _runtimeLinks) if (link != null) DisposeObject(link.gameObject);
            _runtimeLinks.Clear();
        }

        private void CreateOpeningLinks(Transform pizzeria)
        {
            if (pizzeria == null) return;
            float floorY = pizzeria.position.y;
            bool hasFloor = false;
            foreach (var r in pizzeria.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!IsInteriorFloor(r.transform, pizzeria) || r.name.ToLowerInvariant().Contains("parkinglotpad")) continue;
                floorY = hasFloor ? Mathf.Min(floorY, r.bounds.max.y) : r.bounds.max.y;
                hasFloor = true;
            }

            int mask = NavigationRegion.GetPedestrianAreaMask();
            int interiorArea = NavMesh.GetAreaFromName(NavigationRegion.AreaPizzeriaInterior);
            if (interiorArea < 0) interiorArea = 0;

            foreach (var identity in pizzeria.GetComponentsInChildren<PizzeriaNodeIdentity>())
            {
                if (identity == null || identity.category != PizzeriaHierarchyCategory.Architecture_Openings) continue;
                string lower = identity.name.ToLowerInvariant();
                if (lower.Contains("janela") || lower.Contains("window")) continue;
                if (!TryGetCombinedBounds(identity.transform, out Bounds b)) continue;
                if (b.min.y > floorY + 0.55f) continue;

                Vector3 axisA = new Vector3(identity.transform.right.x, 0f, identity.transform.right.z);
                if (axisA.sqrMagnitude < 0.001f) axisA = Vector3.right; else axisA.Normalize();
                Vector3 axisB = new Vector3(-axisA.z, 0f, axisA.x);

                float spanA = ProjectBoundsSpan(b, axisA);
                float spanB = ProjectBoundsSpan(b, axisB);
                Vector3 passageDir = spanA <= spanB ? axisA : axisB;
                float thickness = Mathf.Min(spanA, spanB);
                float width = Mathf.Max(spanA, spanB);
                if (width < 0.35f) continue;

                float minHalfSpan = Mathf.Max(0.65f, thickness * 0.5f + 0.45f);
                Vector3 baseCenter = new Vector3(b.center.x, floorY + 0.05f, b.center.z);

                bool foundPair = false;
                NavMeshHit hitStart = default;
                NavMeshHit hitEnd = default;
                foreach (float offset in new[] { minHalfSpan, minHalfSpan + 0.35f, minHalfSpan + 0.75f })
                {
                    Vector3 rawStart = baseCenter - passageDir * offset;
                    Vector3 rawEnd = baseCenter + passageDir * offset;
                    if (!NavMesh.SamplePosition(rawStart, out hitStart, 0.55f, mask)) continue;
                    if (!NavMesh.SamplePosition(rawEnd, out hitEnd, 0.55f, mask)) continue;
                    if (Vector3.Dot(hitStart.position - baseCenter, passageDir) >= -0.1f) continue;
                    if (Vector3.Dot(hitEnd.position - baseCenter, passageDir) <= 0.1f) continue;
                    if ((hitStart.position - hitEnd.position).sqrMagnitude < 0.25f) continue;
                    foundPair = true;
                    break;
                }
                if (!foundPair) continue;

                var linkGo = new GameObject($"OpeningLink_{identity.name}");
                linkGo.SetActive(false);
                linkGo.transform.SetParent(transform, false);
                linkGo.transform.position = (hitStart.position + hitEnd.position) * 0.5f;
                Vector3 linkForward = hitEnd.position - hitStart.position;
                linkForward.y = 0f;
                if (linkForward.sqrMagnitude > 0.001f)
                    linkGo.transform.rotation = Quaternion.LookRotation(linkForward.normalized, Vector3.up);

                var link = linkGo.AddComponent<NavMeshLink>();
                link.agentTypeID = 0;
                link.area = interiorArea;
                link.bidirectional = true;
                link.autoUpdate = false;
                link.costModifier = -1;
                link.width = Mathf.Clamp(width * 0.65f, 0.45f, 2.2f);
                link.startPoint = linkGo.transform.InverseTransformPoint(hitStart.position);
                link.endPoint = linkGo.transform.InverseTransformPoint(hitEnd.position);
                linkGo.SetActive(true);
                _runtimeLinks.Add(link);
            }
        }

        private static bool TryGetCombinedBounds(Transform root, out Bounds combined)
        {
            combined = new Bounds();
            bool has = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!has) { combined = r.bounds; has = true; } else combined.Encapsulate(r.bounds);
            }
            if (has) return true;
            foreach (var c in root.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || !c.gameObject.activeInHierarchy) continue;
                if (!has) { combined = c.bounds; has = true; } else combined.Encapsulate(c.bounds);
            }
            return has;
        }

        private static float ProjectBoundsSpan(Bounds b, Vector3 unitDir)
        {
            Vector3 e = b.extents;
            return 2f * (Mathf.Abs(unitDir.x) * e.x + Mathf.Abs(unitDir.y) * e.y + Mathf.Abs(unitDir.z) * e.z);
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
