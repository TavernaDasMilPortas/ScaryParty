using System;
using UnityEngine;
using UnityEngine.UIElements;
using ScaryParty.UI.Piaria.Core;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace ScaryParty.UI.Piaria.Presenters
{
    public class MainMenuPresenter : MonoBehaviour, IScreenView
    {
        public static MainMenuPresenter Instance { get; private set; }

        public string ScreenId => "MainMenuScreen";
        public VisualElement RootElement { get; private set; }
        public ScreenState State { get; private set; } = ScreenState.Hidden;

        [Header("Configuração de UI Document")]
        public UIDocument uiDocument;

        private VisualElement _menuWall;
        private Button _btnPlay;
        private Button _btnSettings;
        private Button _btnQuit;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(this);
                return;
            }

            ResolveUIDocument();
        }

        public void ResolveUIDocument()
        {
            PiariaPresenterUtils.ResolveUIDocument(this, ref uiDocument, "Assets/Piaaria/UI/Piaria/UXML/LobbySceneContainer.uxml");
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (uiDocument == null)
            {
                uiDocument = GetComponent<UIDocument>() ?? GetComponentInParent<UIDocument>() ?? FindFirstObjectByType<UIDocument>();
            }
            ResolveUIDocument();
        }

        private void Reset()
        {
            if (uiDocument == null)
            {
                uiDocument = GetComponent<UIDocument>() ?? GetComponentInParent<UIDocument>() ?? FindFirstObjectByType<UIDocument>();
            }
            ResolveUIDocument();
        }
#endif

        private void Start()
        {
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            EnsureInitialized();
            if (UIScreenRouter.Instance != null)
            {
                UIScreenRouter.Instance.RegisterScreen(this);
                if (UIScreenRouter.Instance.ActiveScreen == null)
                {
                    UIScreenRouter.Instance.NavigateTo(ScreenId);
                }
            }
            else
            {
                Open();
            }
        }

        private void Update()
        {
            if (State == ScreenState.Active || State == ScreenState.Opening)
            {
                if (UnityEngine.Cursor.lockState != CursorLockMode.None)
                {
                    UnityEngine.Cursor.lockState = CursorLockMode.None;
                }
                if (!UnityEngine.Cursor.visible)
                {
                    UnityEngine.Cursor.visible = true;
                }
            }
        }

        private void OnDestroy()
        {
            if (_menuWall != null) _menuWall.generateVisualContent -= DrawMenuWall;
            RootElement?.UnregisterCallback<GeometryChangedEvent>(OnMenuGeometryChanged);
            UIScreenRouter.Instance?.UnregisterScreen(this);
            if (Instance == this) Instance = null;
        }

        public void EnsureInitialized()
        {
            if (RootElement != null) return;
            ResolveUIDocument();
            if (uiDocument == null)
            {
                uiDocument = GetComponent<UIDocument>() ?? GetComponentInParent<UIDocument>() ?? FindFirstObjectByType<UIDocument>();
            }
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;

            PiariaPresenterUtils.ConfigureHierarchyPicking(uiDocument.rootVisualElement);

            RootElement = uiDocument.rootVisualElement.Q<VisualElement>("MainMenuRoot");
            if (RootElement == null)
            {
                var template = PiariaPresenterUtils.ResolveTemplate(
                    c => c.templateMainMenu,
                    "Assets/Piaaria/UI/Piaria/UXML/MainMenuScreen.uxml");
                if (template != null)
                {
                    template.CloneTree(uiDocument.rootVisualElement);
                    RootElement = uiDocument.rootVisualElement.Q<VisualElement>("MainMenuRoot");
                }
            }
            if (RootElement == null) return;

            RootElement.pickingMode = PickingMode.Ignore;
            PiariaPresenterUtils.ConfigureHierarchyPicking(RootElement);

            _btnPlay = RootElement.Q<Button>("BtnPlay");
            _btnSettings = RootElement.Q<Button>("BtnSettings");
            _btnQuit = RootElement.Q<Button>("BtnQuit");

            _menuWall = RootElement.Q("MenuWall");
            if (_menuWall != null) _menuWall.generateVisualContent += DrawMenuWall;
            RootElement.RegisterCallback<GeometryChangedEvent>(OnMenuGeometryChanged);
            LayoutArtwork(RootElement.contentRect.size);
            BindEvents();
        }

        private void OnMenuGeometryChanged(GeometryChangedEvent evt)
        {
            LayoutArtwork(evt.newRect.size);
        }

        // Sampled from the approved wall artwork composited over the cream menu background.
        private static readonly Color32[] WallColors =
        {
            new Color32(255, 242, 227, 255), new Color32(255, 242, 227, 255),
            new Color32(255, 241, 225, 255), new Color32(254, 240, 224, 255),
            new Color32(254, 238, 222, 255), new Color32(253, 235, 218, 255),
            new Color32(252, 232, 213, 255), new Color32(251, 227, 206, 255),
            new Color32(250, 222, 199, 255)
        };

        private static void DrawMenuWall(MeshGenerationContext context)
        {
            Rect rect = context.visualElement.contentRect;
            if (rect.width <= 0 || rect.height <= 0) return;

            int bands = WallColors.Length - 1;
            var mesh = context.Allocate(WallColors.Length * 2, bands * 6);
            for (int row = 0; row <= bands; row++)
            {
                float y = rect.yMin + rect.height * row / bands;
                var vertex = new Vertex { position = new Vector3(rect.xMin, y, Vertex.nearZ), tint = WallColors[row] };
                mesh.SetNextVertex(vertex);
                vertex.position.x = rect.xMax;
                mesh.SetNextVertex(vertex);
            }

            for (int row = 0; row < bands; row++)
            {
                ushort left = (ushort)(row * 2);
                mesh.SetNextIndex(left);
                mesh.SetNextIndex((ushort)(left + 1));
                mesh.SetNextIndex((ushort)(left + 2));
                mesh.SetNextIndex((ushort)(left + 1));
                mesh.SetNextIndex((ushort)(left + 3));
                mesh.SetNextIndex((ushort)(left + 2));
            }
        }

        private void LayoutArtwork(Vector2 size)
        {
            if (size.x <= 0 || size.y <= 0) return;
            // The approved artwork was measured on an 823 by 459 board.
            float scale = Mathf.Min(size.x / 823f, size.y / 459f);
            float width = 823f * scale;
            float height = 459f * scale;
            var header = RootElement.Q("BrandBoard");
            var actions = RootElement.Q("ActionBoard");
            header.style.width = actions.style.width = width;
            header.style.height = actions.style.height = height;
            header.style.left = (size.x - width) * 0.5f;
            RootElement.Q("AwningBoard").style.height = height;
            float horizon = size.y - 190f * scale;
            var wall = RootElement.Q("MenuWall");
            wall.style.top = 26f * scale;
            wall.style.height = horizon - 26f * scale + 3f * scale;
            var floor = RootElement.Q("MenuFloor");
            floor.style.top = horizon;
            floor.style.height = 274f * scale;
        }

        private void BindEvents()
        {
            if (_btnPlay != null)
            {
                UIFeedbackService.Instance?.BindButton(_btnPlay);
                _btnPlay.clicked -= OnPlayClicked;
                _btnPlay.clicked += OnPlayClicked;
            }

            if (_btnSettings != null)
            {
                UIFeedbackService.Instance?.BindButton(_btnSettings);
                _btnSettings.clicked -= OnSettingsClicked;
                _btnSettings.clicked += OnSettingsClicked;
            }

            if (_btnQuit != null)
            {
                UIFeedbackService.Instance?.BindButton(_btnQuit);
                _btnQuit.clicked -= OnQuitClicked;
                _btnQuit.clicked += OnQuitClicked;
            }
        }

        private void OnPlayClicked()
        {
            Debug.Log("[MainMenuPresenter] Ação acionada: Jogar");
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            if (UIScreenRouter.Instance != null && UIScreenRouter.Instance.HasScreen("LobbyScreen"))
            {
                UIScreenRouter.Instance.NavigateTo("LobbyScreen");
            }
            else
            {
                Close(() =>
                {
                    if (LobbyPresenter.Instance != null)
                    {
                        LobbyPresenter.Instance.Open();
                    }
                    else
                    {
                        try
                        {
                            ScaryParty.Pizzeria.Presentation.PizzeriaSceneLoadingCoordinator.EnsureInstance().TransitionToScene("LobbyScene");
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning($"[MainMenuPresenter] Não foi possível carregar LobbyScene: {ex.Message}");
                        }
                    }
                });
            }
        }

        private void OnSettingsClicked()
        {
            Debug.Log("[MainMenuPresenter] Ação acionada: Configurações");
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            if (SettingsPresenter.Instance != null)
            {
                SettingsPresenter.Instance.OpenModal();
            }
            else
            {
                Debug.LogWarning("[MainMenuPresenter] SettingsPresenter não encontrado na cena.");
            }
        }

        private void OnQuitClicked()
        {
            Debug.Log("[MainMenuPresenter] Ação acionada: Sair");
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            if (ModalPresenter.Instance != null)
            {
                ModalPresenter.Instance.ShowConfirmation("Deseja realmente sair do jogo?", () =>
                {
#if UNITY_EDITOR
                    EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                });
            }
            else
            {
#if UNITY_EDITOR
                EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        public void Open(Action onComplete = null)
        {
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            EnsureInitialized();
            if (RootElement == null)
            {
                onComplete?.Invoke();
                return;
            }

            var curr = RootElement;
            while (curr != null && curr != uiDocument?.rootVisualElement)
            {
                curr.style.display = DisplayStyle.Flex;
                curr = curr.parent;
            }

            RootElement.style.opacity = 1f;
            State = ScreenState.Opening;
            UIToolkitTweenService.FadeIn(RootElement, 0.22f, () =>
            {
                State = ScreenState.Active;
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;
                onComplete?.Invoke();
            });
        }

        public void Close(Action onComplete = null)
        {
            if (RootElement == null)
            {
                State = ScreenState.Hidden;
                onComplete?.Invoke();
                return;
            }

            State = ScreenState.Closing;
            UIToolkitTweenService.FadeOut(RootElement, 0.18f, () =>
            {
                State = ScreenState.Hidden;
                if (RootElement.parent != null && RootElement.parent != uiDocument?.rootVisualElement)
                {
                    RootElement.parent.style.display = DisplayStyle.None;
                }
                onComplete?.Invoke();
            });
        }
    }
}
