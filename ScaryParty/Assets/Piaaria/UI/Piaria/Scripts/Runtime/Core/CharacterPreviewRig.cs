using System;
using System.Collections.Generic;
using ScaryParty.VisualStyles;
using UnityEngine;
using UnityEngine.UIElements;
#if UNITY_EDITOR
using UnityEditor;
#endif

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
        private readonly Dictionary<Renderer, Material[]> _sourceMaterials = new Dictionary<Renderer, Material[]>();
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

        private void OnDestroy()
        {
            if (Instance != this) return;
            UnbindDragEvents();
            if (previewCamera != null) previewCamera.targetTexture = null;
            if (targetTexture != null && _ownsTexture)
            {
                targetTexture.Release();
                Destroy(targetTexture);
                targetTexture = null;
            }
            if (_spawnedModel != null)
            {
                Destroy(_spawnedModel);
                _spawnedModel = null;
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void EnsureSetup()
        {
            transform.position = new Vector3(-3000f, -3000f, -3000f);

            // Every rig owns its target: scene transitions cannot share a live camera target.
            _previewLayer = LayerMask.NameToLayer("CharacterPreview");
            if (_previewLayer < 0)
                Debug.LogError("[CharacterPreviewRig] Missing CharacterPreview layer in TagManager.");
            targetTexture = new RenderTexture(512, 704, 24, RenderTextureFormat.ARGB32)
            {
                name = "Piaria_CharacterPreview_RT"
            };
            targetTexture.Create();
            _ownsTexture = true;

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
            EnsureModel();
        }

        private void EnsureModel()
        {
            if (_spawnedModel != null) return;

            if (defaultModelPrefab == null) defaultModelPrefab = Resources.Load<GameObject>("PiariaLobbyPreview");
            if (defaultModelPrefab == null)
            {
#if UNITY_EDITOR
                defaultModelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Piaaria/Prefabs/Characters/CharacterVisual.prefab");
                if (defaultModelPrefab == null)
                {
                    defaultModelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/StarterAssets/ThirdPersonController/Prefabs/PlayerArmature_Preview.prefab");
                }
                if (defaultModelPrefab == null)
                {
                    defaultModelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/StarterAssets/ThirdPersonController/Prefabs/PlayerArmature.prefab");
                }
#endif
                if (defaultModelPrefab == null)
                {
                    defaultModelPrefab = Resources.Load<GameObject>("CharacterVisual")
                        ?? Resources.Load<GameObject>("PlayerArmature_Preview")
                        ?? Resources.Load<GameObject>("PlayerArmature");
                }
            }

            if (defaultModelPrefab != null)
            {
                _spawnedModel = Instantiate(defaultModelPrefab, modelContainer);
                _spawnedModel.transform.localPosition = Vector3.zero;
                _spawnedModel.transform.localRotation = Quaternion.identity;

                // Higienização segura em ordem inversa de dependência
                var weaponInput = _spawnedModel.GetComponent<WeaponInputHandler>();
                if (weaponInput != null) DestroyImmediate(weaponInput);

                var weaponCtrl = _spawnedModel.GetComponent<WeaponController>();
                if (weaponCtrl != null) DestroyImmediate(weaponCtrl);

                var tpc = _spawnedModel.GetComponent<StarterAssets.ThirdPersonController>();
                if (tpc != null) DestroyImmediate(tpc);

                var bPush = _spawnedModel.GetComponent("BasicRigidBodyPush");
                if (bPush != null) DestroyImmediate(bPush);

                var starterInputs = _spawnedModel.GetComponent<StarterAssets.StarterAssetsInputs>();
                if (starterInputs != null) DestroyImmediate(starterInputs);

                var playerInput = _spawnedModel.GetComponent<UnityEngine.InputSystem.PlayerInput>();
                if (playerInput != null) DestroyImmediate(playerInput);

                var cc = _spawnedModel.GetComponent<CharacterController>();
                if (cc != null) DestroyImmediate(cc);

                var playerState = _spawnedModel.GetComponent<PlayerState>();
                if (playerState != null) DestroyImmediate(playerState);

                var netTransform = _spawnedModel.GetComponent<Unity.Netcode.Components.NetworkTransform>();
                if (netTransform != null) DestroyImmediate(netTransform);

                var netObj = _spawnedModel.GetComponent<Unity.Netcode.NetworkObject>();
                if (netObj != null) DestroyImmediate(netObj);

                var camSetup = _spawnedModel.GetComponent<PlayerCameraSetup>();
                if (camSetup != null) DestroyImmediate(camSetup);

                var fpCam = _spawnedModel.GetComponent<ScaryParty.Player.FirstPersonCameraController>();
                if (fpCam != null) DestroyImmediate(fpCam);

                var pInteraction = _spawnedModel.GetComponent<PlayerInteraction>();
                if (pInteraction != null) DestroyImmediate(pInteraction);

                var minimap = _spawnedModel.GetComponent<MinimapController>();
                if (minimap != null) DestroyImmediate(minimap);

                var outline = _spawnedModel.GetComponent<ScaryParty.Interaction.OutlineService>();
                if (outline != null) DestroyImmediate(outline);

                StripRemainingComponentsSafely(_spawnedModel);

                var cams = _spawnedModel.GetComponentsInChildren<Camera>(true);
                foreach (var cam in cams)
                {
                    if (cam != null && cam != previewCamera)
                    {
                        cam.enabled = false;
                        if (cam.gameObject != _spawnedModel)
                        {
                            cam.gameObject.SetActive(false);
                            DestroyImmediate(cam.gameObject);
                        }
                    }
                }

                var listeners = _spawnedModel.GetComponentsInChildren<AudioListener>(true);
                foreach (var l in listeners)
                {
                    if (l != null)
                    {
                        l.enabled = false;
                        if (l.gameObject != _spawnedModel)
                        {
                            l.gameObject.SetActive(false);
                            DestroyImmediate(l.gameObject);
                        }
                    }
                }

                var colliders = _spawnedModel.GetComponentsInChildren<Collider>(true);
                foreach (var c in colliders)
                {
                    if (c != null) c.enabled = false;
                }

                // The container is inactive, so gameplay Awake/OnEnable cannot run before isolation.
                if (_previewLayer >= 0)
                {
                    foreach (var child in _spawnedModel.GetComponentsInChildren<Transform>(true))
                        child.gameObject.layer = _previewLayer;
                }
                foreach (var binder in _spawnedModel.GetComponentsInChildren<VisualStyleBinder>(true))
                {
                    binder.applyOnAwake = false;
                    binder.listenForStyleChanges = false;
                    binder.enabled = false;
                }
                foreach (var appearance in _spawnedModel.GetComponentsInChildren<ScaryParty.Player.CharacterAppearance>(true))
                    appearance.IsPreviewOnly = true;

                _renderers = _spawnedModel.GetComponentsInChildren<Renderer>(true);
                foreach (var renderer in _renderers)
                {
                    if (renderer == null) continue;
                    _sourceMaterials[renderer] = renderer.sharedMaterials;
                }

                var visualCtrl = _spawnedModel.GetComponentInChildren<ScaryParty.Player.CharacterVisualController>(true);
                if (visualCtrl != null)
                {
                    visualCtrl.ResolveReferences();
                    visualCtrl.SetPreparing(false);
                    visualCtrl.SetSitting(false, false);
                    visualCtrl.SetLocomotion(0f, 1f, true);
                }

                var anim = _spawnedModel.GetComponentInChildren<Animator>(true);
                if (anim != null)
                {
                    anim.Rebind();
                    anim.Update(0f);
                }

                // Bounds and animator pose are refreshed once the preview is active.
            }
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

        private static void StripRemainingComponentsSafely(GameObject go)
        {
            int safetyLimit = 50;
            while (safetyLimit-- > 0)
            {
                var comps = go.GetComponents<Component>();
                Component compToRemove = null;

                foreach (var c in comps)
                {
                    if (c == null || c is Transform || c is Animator || c is Renderer || c is MeshFilter || c is VisualStyleIdentifier ||
                        c is ScaryParty.Player.CharacterAppearance ||
                        c is ScaryParty.Player.CharacterVisualController)
                        continue;

                    if (!IsRequiredByAny(go, c))
                    {
                        compToRemove = c;
                        break;
                    }
                }

                if (compToRemove == null) break;

                DestroyImmediate(compToRemove);
            }
        }

        private static bool IsRequiredByAny(GameObject go, Component target)
        {
            var comps = go.GetComponents<Component>();
            var targetType = target.GetType();

            foreach (var c in comps)
            {
                if (c == null || c == target) continue;

                var reqAttrs = c.GetType().GetCustomAttributes(typeof(RequireComponent), true);
                foreach (RequireComponent req in reqAttrs)
                {
                    if ((req.m_Type0 != null && req.m_Type0.IsAssignableFrom(targetType)) ||
                        (req.m_Type1 != null && req.m_Type1.IsAssignableFrom(targetType)) ||
                        (req.m_Type2 != null && req.m_Type2.IsAssignableFrom(targetType)))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // Resolve against the configured gameplay preset, not the scene-owned active manager.
        // Always start from the original prefab slots; do not register preview renderers in a gameplay resolver.
        private void ApplyPreviewStyle()
        {
            var config = VisualStyleRuntimeConfig.LoadCached();
            VisualMaterialResolver resolver = null;
            if (config != null && config.ResolveEffectiveStyleForScene(
                    VisualStyleRuntimeConfig.GetGameplaySceneName(), out _, out var profile, out var library)
                && library != null)
                resolver = new VisualMaterialResolver(profile, library);

            foreach (var entry in _sourceMaterials)
            {
                var renderer = entry.Key;
                if (renderer == null) continue;
                var original = entry.Value;
                renderer.SetPropertyBlock(null);
                for (int i = 0; i < original.Length; i++)
                    renderer.SetPropertyBlock(null, i);

                var materials = (Material[])original.Clone();
                if (resolver != null)
                {
                    var identifier = renderer.GetComponent<VisualStyleIdentifier>();
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var metadata = identifier != null ? identifier.GetMetadataForSlot(i) : null;
                        if ((identifier != null && identifier.preserveHierarchyMaterials) ||
                            (metadata != null && (metadata.preserveMaterial || metadata.action == VisualConversionAction.Preserve || metadata.action == VisualConversionAction.Skip)))
                            continue;
                        // Canonical character: apron, pupil, eye white, body.
                        var role = VisualSemanticRole.Unclassified;
                        if (materials.Length == 4)
                        {
                            switch (i)
                            {
                                case 0: role = VisualSemanticRole.PlayerApron; break;
                                case 1: role = VisualSemanticRole.PlayerPupil; break;
                                case 2: role = VisualSemanticRole.PlayerEye; break;
                                case 3: role = VisualSemanticRole.PlayerBody; break;
                            }
                        }
                        if (metadata != null) role = metadata.role;
                        else if (identifier != null) role = identifier.defaultRole;
                        materials[i] = resolver.ResolveForSlot(original[i], role,
                            metadata != null ? metadata.categoryId : VisualCategoryIds.Characters,
                            null, i, out _, out _, out _) ?? original[i];
                    }
                }
                renderer.sharedMaterials = materials;
            }
        }

        public void SetActive(bool active)
        {
            if (!active)
            {
                if (previewCamera != null) previewCamera.enabled = false;
                if (previewLight != null) previewLight.enabled = false;
                if (modelContainer != null) modelContainer.gameObject.SetActive(false);
                UnbindDragEvents();
                return;
            }

            if (previewCamera == null || previewCamera.enabled) return;
            if (_previewLayer < 0) return;
            if (targetTexture != null && !targetTexture.IsCreated()) targetTexture.Create();

            ApplyPreviewStyle();
            if (modelContainer != null) modelContainer.gameObject.SetActive(true);
            var anim = _spawnedModel != null ? _spawnedModel.GetComponentInChildren<Animator>(true) : null;
            if (anim != null)
            {
                anim.Rebind();
                anim.Update(0f);
            }
            SetPlayerColor(_previewColor);
            FrameModelToBounds(_lastAspect);
            if (previewLight != null) previewLight.enabled = true;
            previewCamera.enabled = true;
        }

        public void SetPlayerColor(Color color)
        {
            _previewColor = color;
            if (_spawnedModel != null)
            {
                var appearance = _spawnedModel.GetComponentInChildren<ScaryParty.Player.CharacterAppearance>(true);
                if (appearance != null)
                {
                    appearance.ApplyPrimaryTint(color);

                    return;
                }
            }

            if (_renderers == null || _renderers.Length == 0)
            {
                if (_spawnedModel != null)
                    _renderers = _spawnedModel.GetComponentsInChildren<Renderer>();
            }

            if (_renderers == null) return;

            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (var r in _renderers)
            {
                if (r == null || r.sharedMaterials == null) continue;
                if (r.sharedMaterials.Length == 4)
                {
                    r.GetPropertyBlock(_mpb, 3);
                    _mpb.SetColor("_BaseColor", color);
                    _mpb.SetColor("_Color", color);
                    _mpb.SetColor("_MainColor", color);
                    r.SetPropertyBlock(_mpb, 3);
                }
                else
                {
                    for (int i = 0; i < r.sharedMaterials.Length; i++)
                    {
                        r.GetPropertyBlock(_mpb, i);
                        _mpb.SetColor("_BaseColor", color);
                        _mpb.SetColor("_Color", color);
                        _mpb.SetColor("_MainColor", color);
                        r.SetPropertyBlock(_mpb, i);
                    }
                }
            }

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
