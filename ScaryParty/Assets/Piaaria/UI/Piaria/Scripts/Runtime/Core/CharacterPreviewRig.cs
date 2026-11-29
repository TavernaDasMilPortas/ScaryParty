using System.Collections.Generic;
using ScaryParty.VisualStyles;
using UnityEngine;
using UnityEngine.UIElements;

namespace ScaryParty.UI.Piaria.Core
{
    /// <summary>
    /// Rig isolado de visualização 3D do personagem para a tela de Lobby e Sala de Espera.
    /// Renderiza o modelo do jogador com iluminação própria para uma RenderTexture exibida em UI Toolkit.
    /// Fica isolado no espaço distante (-3000, -3000, -3000) com scripts de gameplay, física e rede rigorosamente ausentes.
    /// </summary>
    public class CharacterPreviewRig : MonoBehaviour
    {
        public static CharacterPreviewRig Instance { get; private set; }

        [Header("Render Texture")]
        public RenderTexture targetTexture;
        public Camera previewCamera;
        public Light previewLight;
        public Transform modelContainer;
        public GameObject defaultModelPrefab;

        private bool _ownsTexture;
        private readonly List<Material> _ownedMaterials = new List<Material>();
        private readonly List<(Renderer renderer, int slot)> _bodySlots = new List<(Renderer, int)>();
        private readonly HashSet<VisualElement> _textureViews = new HashSet<VisualElement>();
        private int _previewLayer = -1;
        private Color _previewColor = new Color(0.85f, 0.18f, 0.15f, 1f);
        private GameObject _spawnedModel;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private float _currentRotationY = 0f;
        private bool _isDragging = false;
        private Vector2 _lastMousePos;
        private float _lastAspect = 1f;

        public RenderTexture RenderTexture => targetTexture;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                // Do not leave an extra camera rendering into a shared target.
                if (previewCamera != null) { previewCamera.enabled = false; previewCamera.targetTexture = null; }
                if (previewLight != null) previewLight.enabled = false;
                Destroy(this);
                return;
            }

            EnsureSetup();
        }

        private void OnDisable()
        {
            if (Instance == this) SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            SetActive(false);
            Instance = null;
        }

        // UI surfaces are registered so stale textures cannot survive a screen transition.
        public void BindRenderTarget(VisualElement view)
        {
            if (view == null || targetTexture == null) return;
            _textureViews.Add(view);
            view.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(targetTexture));
        }

        public void UnbindRenderTarget(VisualElement view)
        {
            if (view == null || !_textureViews.Remove(view)) return;
            view.style.backgroundImage = StyleKeyword.None;
        }

        private void ReleasePreview()
        {
            UnbindDragEvents();
            foreach (var view in _textureViews)
                view.style.backgroundImage = StyleKeyword.None;
            _textureViews.Clear();

            if (previewCamera != null)
            {
                previewCamera.enabled = false;
                previewCamera.targetTexture = null;
            }
            if (previewLight != null) previewLight.enabled = false;
            if (modelContainer != null) modelContainer.gameObject.SetActive(false);
            if (_spawnedModel != null)
            {
                _spawnedModel.SetActive(false);
                Destroy(_spawnedModel);
            }
            _spawnedModel = null;
            _renderers = null;
            _bodySlots.Clear();
            foreach (var material in _ownedMaterials)
                if (material != null) Destroy(material);
            _ownedMaterials.Clear();

            if (targetTexture != null && _ownsTexture)
            {
                targetTexture.Release();
                Destroy(targetTexture);
            }
            targetTexture = null;
            _ownsTexture = false;
        }

        private void AllocateTexture()
        {
            targetTexture = new RenderTexture(512, 704, 24, RenderTextureFormat.ARGB32)
            {
                name = "Piaria_CharacterPreview_RT"
            };
            targetTexture.Create();
            _ownsTexture = true;
            previewCamera.targetTexture = targetTexture;
        }

        private void EnsureSetup()
        {
            transform.position = new Vector3(-3000f, -3000f, -3000f);

            // Every rig owns its target: scene transitions cannot share a live camera target.
            _previewLayer = LayerMask.NameToLayer("CharacterPreview");
            if (_previewLayer < 0)
                Debug.LogError("[CharacterPreviewRig] Missing CharacterPreview layer in TagManager.");
            // Ignore any serialized target; only allocate while the preview is visible.
            targetTexture = null;

            if (previewCamera == null)
            {
                previewCamera = GetComponentInChildren<Camera>();
                if (previewCamera == null)
                {
                    var camGo = new GameObject("PreviewCamera");
                    camGo.transform.SetParent(transform, false);
                    previewCamera = camGo.AddComponent<Camera>();
                }
            }

            previewCamera.targetTexture = targetTexture;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(0.99f, 0.94f, 0.88f, 0f);
            previewCamera.fieldOfView = 36f;
            previewCamera.nearClipPlane = 0.05f;
            previewCamera.farClipPlane = 25f;
            previewCamera.enabled = false;
            previewCamera.cullingMask = _previewLayer >= 0 ? 1 << _previewLayer : 0;
            previewCamera.allowMSAA = false;
            previewCamera.allowHDR = false;

            if (previewLight == null)
            {
                previewLight = GetComponentInChildren<Light>();
                if (previewLight == null)
                {
                    var lightGo = new GameObject("PreviewLight");
                    lightGo.transform.SetParent(transform, false);
                    previewLight = lightGo.AddComponent<Light>();
                }
            }

            previewLight.transform.localPosition = new Vector3(0.6f, 2.2f, 1.6f);
            previewLight.transform.localRotation = Quaternion.Euler(35f, -25f, 0f);
            previewLight.type = LightType.Directional;
            previewLight.intensity = 1.35f;
            previewLight.color = new Color(1f, 0.96f, 0.92f);
            previewLight.cullingMask = _previewLayer >= 0 ? 1 << _previewLayer : 0;
            previewLight.shadows = LightShadows.None;
            previewLight.enabled = false;

            if (modelContainer == null)
            {
                var container = transform.Find("ModelContainer");
                if (container == null)
                {
                    var cGo = new GameObject("ModelContainer");
                    cGo.transform.SetParent(transform, false);
                    cGo.transform.localPosition = Vector3.zero;
                    modelContainer = cGo.transform;
                }
                else
                {
                    modelContainer = container;
                }
            }

            modelContainer.gameObject.SetActive(false);
        }

        private void EnsureModel()
        {
            if (_spawnedModel != null) return;
            if (defaultModelPrefab == null)
                defaultModelPrefab = Resources.Load<GameObject>("PiariaLobbyPreview");

            if (defaultModelPrefab == null)
            {
                Debug.LogError("[CharacterPreviewRig] Missing visual-only PiariaLobbyPreview prefab.");
                return;
            }

            // Fail closed before Instantiate: never run a gameplay component's Awake/OnEnable.
            // The prefab variant is intentionally restricted to these native visual components.
            foreach (var component in defaultModelPrefab.GetComponentsInChildren<Component>(true))
            {
                if (component == null || !(component is Transform || component is Animator ||
                    component is SkinnedMeshRenderer || component is MeshRenderer || component is MeshFilter))
                {
                    Debug.LogError("[CharacterPreviewRig] Invalid component in visual-only prefab: " +
                        (component != null ? component.GetType().Name : "Missing script"), defaultModelPrefab);
                    return;
                }
            }

            _spawnedModel = Instantiate(defaultModelPrefab, modelContainer);
            _spawnedModel.transform.localPosition = Vector3.zero;
            _spawnedModel.transform.localRotation = Quaternion.identity;
            foreach (var child in _spawnedModel.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = _previewLayer;

            _renderers = _spawnedModel.GetComponentsInChildren<Renderer>(true);
            ApplyPreviewStyle();
        }

        /// <summary>
        /// Centraliza e recua a câmera com base nos Renderer.bounds combinados do modelo,
        /// garantindo ~8% de folga vertical acima da cabeça e abaixo dos pés.
        /// </summary>
        public void FrameModelToBounds(float containerAspect = 1f)
        {
            if (previewCamera == null) return;
            if (containerAspect > 0.1f && containerAspect < 10f)
                _lastAspect = containerAspect;

            if (_spawnedModel == null)
            {
                previewCamera.transform.localPosition = new Vector3(0f, 0.9f, 2.6f);
                previewCamera.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                return;
            }

            if (_renderers == null || _renderers.Length == 0)
                _renderers = _spawnedModel.GetComponentsInChildren<Renderer>(true);

            bool hasBounds = false;
            Bounds combined = default;
            if (_renderers != null)
            {
                foreach (var r in _renderers)
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (r is ParticleSystemRenderer) continue;
                    Bounds b = r.bounds;
                    if (b.size.sqrMagnitude < 0.0001f) continue;

                    if (!hasBounds)
                    {
                        combined = b;
                        hasBounds = true;
                    }
                    else
                    {
                        combined.Encapsulate(b);
                    }
                }
            }

            if (!hasBounds)
            {
                previewCamera.transform.localPosition = new Vector3(0f, 0.9f, 2.6f);
                previewCamera.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                return;
            }

            // ~8% acima e abaixo => fator 1.16 sobre metade da altura
            float paddedHalfHeight = Mathf.Max(0.45f, combined.extents.y * 1.16f);
            float paddedHalfWidth = Mathf.Max(0.35f, Mathf.Max(combined.extents.x, combined.extents.z) * 1.25f);

            float rtAspect = targetTexture != null && targetTexture.height > 0
                ? (float)targetTexture.width / targetTexture.height
                : 1f;
            float effectiveAspect = Mathf.Max(0.25f, Mathf.Min(rtAspect, _lastAspect));
            previewCamera.aspect = rtAspect;

            float halfVRad = previewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float tanHalfV = Mathf.Max(0.05f, Mathf.Tan(halfVRad));
            float tanHalfH = Mathf.Max(0.05f, tanHalfV * effectiveAspect);

            float distV = paddedHalfHeight / tanHalfV;
            float distH = paddedHalfWidth / tanHalfH;
            float distance = Mathf.Max(distV, distH) + combined.extents.z * 0.6f;

            Vector3 localCenter = transform.InverseTransformPoint(combined.center);
            previewCamera.transform.localPosition = new Vector3(localCenter.x, localCenter.y, localCenter.z + distance);
            previewCamera.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        // Resolve once per new model using the preset configuration, never a scene-owned manager.
        private void ApplyPreviewStyle()
        {
            var config = VisualStyleRuntimeConfig.LoadCached();
            VisualMaterialResolver resolver = null;
            if (config != null && config.ResolveEffectiveStyleForScene(
                    VisualStyleRuntimeConfig.GetGameplaySceneName(), out _, out var profile, out var library)
                && library != null)
                resolver = new VisualMaterialResolver(profile, library);

            foreach (var renderer in _renderers)
            {
                if (renderer == null) continue;
                var original = renderer.sharedMaterials;
                var materials = new Material[original.Length];
                renderer.SetPropertyBlock(null);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                for (int i = 0; i < materials.Length; i++)
                {
                    renderer.SetPropertyBlock(null, i);
                    var source = original[i];
                    var role = ResolveSlotRole(original, i);
                    var resolved = resolver != null
                        ? resolver.ResolveForSlot(source, role, VisualCategoryIds.Characters,
                            null, i, out _, out _, out _) ?? source
                        : source;
                    if (resolved != null)
                    {
                        // Private material instance: no writes to the preset library or gameplay assets.
                        materials[i] = new Material(resolved) { name = resolved.name + " (Preview)" };
                        _ownedMaterials.Add(materials[i]);
                    }
                    if (role == VisualSemanticRole.PlayerBody)
                        _bodySlots.Add((renderer, i));
                }
                renderer.sharedMaterials = materials;
            }
        }

        private static VisualSemanticRole ResolveSlotRole(Material[] materials, int slot)
        {
            // Canonical mesh: apron, pupil, eye white, body. Prefer this stable slot contract.
            if (materials.Length == 4)
            {
                switch (slot)
                {
                    case 0: return VisualSemanticRole.PlayerApron;
                    case 1: return VisualSemanticRole.PlayerPupil;
                    case 2: return VisualSemanticRole.PlayerEye;
                    case 3: return VisualSemanticRole.PlayerBody;
                }
            }
            var name = materials[slot] != null ? materials[slot].name : string.Empty;
            if (name.IndexOf("Body", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Corpo", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return VisualSemanticRole.PlayerBody;
            return VisualSemanticRole.Unclassified;
        }

        public void SetActive(bool active)
        {
            if (!active)
            {
                ReleasePreview();
                return;
            }

            if (previewCamera == null || previewCamera.enabled || _previewLayer < 0) return;
            EnsureModel();
            if (_spawnedModel == null) return;
            AllocateTexture();
            _currentRotationY = 0f;
            modelContainer.localRotation = Quaternion.identity;
            modelContainer.gameObject.SetActive(true);

            foreach (var anim in _spawnedModel.GetComponentsInChildren<Animator>(true))
            {
                anim.applyRootMotion = false;
                anim.updateMode = AnimatorUpdateMode.UnscaledTime;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.fireEvents = false;
                if (anim.isActiveAndEnabled && anim.runtimeAnimatorController != null)
                {
                    anim.Rebind();
                    anim.Update(0f);
                }
            }

            SetPlayerColor(_previewColor);
            FrameModelToBounds(_lastAspect);
            if (previewLight != null) previewLight.enabled = true;
            previewCamera.enabled = true;
        }

        public void SetPlayerColor(Color color)
        {
            _previewColor = color;
            if (_bodySlots.Count == 0) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (var entry in _bodySlots)
                if (entry.renderer != null)
                    VisualStyleShaderUtility.ApplyColorBlockToSlot(entry.renderer, entry.slot, color, _mpb);
        }

        private VisualElement _boundDragElement;
        private EventCallback<PointerDownEvent> _onPointerDown;
        private EventCallback<PointerMoveEvent> _onPointerMove;
        private EventCallback<PointerUpEvent> _onPointerUp;
        private EventCallback<GeometryChangedEvent> _onGeometryChanged;

        public void BindDragEvents(VisualElement previewElement)
        {
            if (previewElement == null) return;
            if (ReferenceEquals(_boundDragElement, previewElement)) return;
            UnbindDragEvents();

            _onPointerDown = evt =>
            {
                _isDragging = true;
                _lastMousePos = evt.position;
                previewElement.CapturePointer(evt.pointerId);
            };
            _onPointerMove = evt =>
            {
                if (!_isDragging || modelContainer == null) return;
                float deltaX = evt.position.x - _lastMousePos.x;
                _lastMousePos = evt.position;
                _currentRotationY -= deltaX * 0.9f;
                modelContainer.localRotation = Quaternion.Euler(0, _currentRotationY, 0);

            };
            _onPointerUp = evt =>
            {
                _isDragging = false;
                previewElement.ReleasePointer(evt.pointerId);
            };
            _onGeometryChanged = evt =>
            {
                if (evt.newRect.height > 1f && evt.newRect.width > 1f)
                {
                    FrameModelToBounds(evt.newRect.width / evt.newRect.height);

                }
            };

            previewElement.RegisterCallback(_onPointerDown);
            previewElement.RegisterCallback(_onPointerMove);
            previewElement.RegisterCallback(_onPointerUp);
            previewElement.RegisterCallback(_onGeometryChanged);
            _boundDragElement = previewElement;

            if (previewElement.resolvedStyle.height > 1f && previewElement.resolvedStyle.width > 1f)
            {
                FrameModelToBounds(previewElement.resolvedStyle.width / previewElement.resolvedStyle.height);
            }
        }

        private void UnbindDragEvents()
        {
            _isDragging = false;
            if (_boundDragElement == null) return;
            if (_onPointerDown != null) _boundDragElement.UnregisterCallback(_onPointerDown);
            if (_onPointerMove != null) _boundDragElement.UnregisterCallback(_onPointerMove);
            if (_onPointerUp != null) _boundDragElement.UnregisterCallback(_onPointerUp);
            if (_onGeometryChanged != null) _boundDragElement.UnregisterCallback(_onGeometryChanged);
            _boundDragElement = null;
        }
    }
}
