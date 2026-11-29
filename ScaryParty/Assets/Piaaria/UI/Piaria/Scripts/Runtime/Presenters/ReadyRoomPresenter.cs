using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using ScaryParty.Pizzeria.Domain.Services;
using ScaryParty.Pizzeria.Network;
using ScaryParty.Pizzeria.Presentation;
using ScaryParty.UI.Piaria.Core;

namespace ScaryParty.UI.Piaria.Presenters
{
    public class ReadyRoomPresenter : MonoBehaviour, IScreenView
    {
        public static ReadyRoomPresenter Instance { get; private set; }

        public string ScreenId => "ReadyRoomScreen";
        public VisualElement RootElement { get; private set; }
        public ScreenState State { get; private set; } = ScreenState.Hidden;

        [Header("Configuração de UI Document")]
        public UIDocument uiDocument;

        private struct SlotCardElements
        {
            public VisualElement SlotRoot;
            public VisualElement Occupied;
            public VisualElement Empty;
            public VisualElement NameBar;
            public Label NameLabel;
            public VisualElement ColorBox;
            public VisualElement PreviewRT;
            public Label AvatarIcon;
            public Label RoleLabel;
            public Label ReadyBadge;
            public bool LastKnownReady;
            public bool Initialized;
        }

        private readonly SlotCardElements[] _slots = new SlotCardElements[4];

        private VisualElement _readyCard;
        private VisualElement _titleWaitingRoom;
        private Label _roomCodeLabel;
        private Button _btnCopyCode;
        private ScrollView _playersContainer;

        private Button _btnReady;
        private Button _btnStartGame;
        private Button _btnLeaveRoom;
        private Button _btnEditProfile;
        private ProfileEditorController _profileEditor;
        private bool _profileEditorSyncedOnce;

        private float _lastUpdate = -999f;
        private string _currentRoomCode = "";
        private bool _offlineReady = false;
        private bool? _optimisticReadyState = null;
        private readonly HashSet<PlayerState> _observedPlayers = new HashSet<PlayerState>();
        private NetworkManager _hookedNm;
        private bool _isLeavingVoluntarily;
        private bool _handlingDisconnect;
        private int _boundPreviewSlotIndex = -1;
        private Color _lastPreviewColor;
        private int _localPlayerSlotIndex = 0;

        // P4: Configuração da sessão pelo Host
        private VisualElement _hostConfigPanel;
        private Button _btnPreset;
        private Button _btnDifficulty;
        private Button _btnNights;
        private Button _btnTutorial;
        private TextField _seedField;
        private Label _hostConfigStatusLabel;
        private DropdownField _presetField, _difficultyField, _nightsField;
        private Tween _readinessTween;
        private float _shownReadyRatio, _targetReadyRatio = -1f;
        private bool _launching, _savingProfile;
        private string _lastProfileName;
        private Color _lastProfileColor;
        private Action _confirmExit;
        private int _presetIndex = 0;
        private static readonly string[] BuiltInPresets = { "Entrega_3Noites", "Playtest_Integracao", "Tutorial_Noite0", "NoiteDeTeste" };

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
            PiariaPresenterUtils.ResolveUIDocument(this, ref uiDocument, "Assets/Piaaria/UI/Piaria/UXML/ReadyRoomScreen.uxml");
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            ResolveUIDocument();
        }

        private void Reset()
        {
            ResolveUIDocument();
        }
#endif

        private void Start()
        {
            var activeSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (activeSceneName.IndexOf("Lobby", StringComparison.OrdinalIgnoreCase) >= 0 &&
                activeSceneName.IndexOf("Ready", StringComparison.OrdinalIgnoreCase) < 0)
            {
                // Este presenter é exclusivo da sala de espera (ReadyScene). Na LobbyScene, desativa-se.
                enabled = false;
                return;
            }

            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            EnsureInitialized();
            UIScreenRouter.Instance?.RegisterScreen(this);
            SessionLaunchConfig.OnConfigChanged += OnSessionLaunchConfigChanged;
            SessionLaunchConfig.EnsureNetworkHooksRegistered();
            EnsureDisconnectHooks();
            Open();
        }

        private void OnDestroy()
        {
            _readinessTween?.Kill();
            UnhookDisconnectCallbacks();
            SessionLaunchConfig.OnConfigChanged -= OnSessionLaunchConfigChanged;
            foreach (var ps in _observedPlayers)
            {
                if (ps != null)
                {
                    ps.IsReady.OnValueChanged -= OnPlayerReadyChanged;
                    ps.PlayerName.OnValueChanged -= OnPlayerNameChanged;
                    ps.PlayerColor.OnValueChanged -= OnPlayerColorChanged;
                }
            }
            _observedPlayers.Clear();

            UIScreenRouter.Instance?.UnregisterScreen(this);
            if (Instance == this) Instance = null;
        }

        private void EnsureDisconnectHooks()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;
            if (ReferenceEquals(_hookedNm, nm)) return;

            UnhookDisconnectCallbacks();
            _hookedNm = nm;
            _hookedNm.OnClientDisconnectCallback += HandleNetworkClientDisconnected;
            _hookedNm.OnClientStopped += HandleNetworkClientStopped;
        }

        private void UnhookDisconnectCallbacks()
        {
            if (_hookedNm == null) return;
            try { _hookedNm.OnClientDisconnectCallback -= HandleNetworkClientDisconnected; } catch { }
            try { _hookedNm.OnClientStopped -= HandleNetworkClientStopped; } catch { }
            _hookedNm = null;
        }

        private void HandleNetworkClientDisconnected(ulong clientId)
        {
            if (_isLeavingVoluntarily || _handlingDisconnect) return;
            var nm = NetworkManager.Singleton ?? _hookedNm;
            if (nm == null || nm.IsServer) return;
            if (clientId != nm.LocalClientId && clientId != NetworkManager.ServerClientId) return;

            string reason = !string.IsNullOrWhiteSpace(nm.DisconnectReason)
                ? nm.DisconnectReason
                : "O líder encerrou a sala ou a conexão foi perdida.";
            TriggerUnexpectedDisconnectReturn(reason);
        }

        private void HandleNetworkClientStopped(bool isHost)
        {
            if (_isLeavingVoluntarily || _handlingDisconnect || isHost) return;
            var nm = NetworkManager.Singleton ?? _hookedNm;
            string reason = nm != null && !string.IsNullOrWhiteSpace(nm.DisconnectReason)
                ? nm.DisconnectReason
                : "Conexão com a sala encerrada.";
            TriggerUnexpectedDisconnectReturn(reason);
        }

        private void TriggerUnexpectedDisconnectReturn(string reason)
        {
            _handlingDisconnect = true;
            CharacterPreviewRig.Instance?.SetActive(false);
            NotificationManager.Show(reason, NotificationType.Warning);
            PizzeriaSceneLoadingCoordinator.EnsureInstance().TransitionToScene("LobbyScene");
        }

        private void OnPlayerReadyChanged(bool previous, bool current)
        {
            RefreshPlayers();
        }

        private void OnPlayerNameChanged(Unity.Collections.FixedString32Bytes previous, Unity.Collections.FixedString32Bytes current)
        {
            RefreshPlayers();
        }

        private void OnPlayerColorChanged(Color previous, Color current)
        {
            RefreshPlayers();
        }

        public void EnsureInitialized()
        {
            if (RootElement != null) return;
            if (uiDocument == null)
                uiDocument = GetComponent<UIDocument>() ?? FindFirstObjectByType<UIDocument>();
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;

            RootElement = uiDocument.rootVisualElement.Q<VisualElement>("ReadyRoomRoot");
            if (RootElement == null)
            {
                var template = PiariaPresenterUtils.ResolveTemplate(
                    c => c.templateReadyRoom,
                    "Assets/Piaaria/UI/Piaria/UXML/ReadyRoomScreen.uxml");
                if (template != null)
                {
                    template.CloneTree(uiDocument.rootVisualElement);
                    RootElement = uiDocument.rootVisualElement.Q<VisualElement>("ReadyRoomRoot");
                }
            }
            if (RootElement == null) return;

            _readyCard = RootElement.Q<VisualElement>("ReadyCard");
            _titleWaitingRoom = RootElement.Q<VisualElement>("TitleWaitingRoom");
            _roomCodeLabel = RootElement.Q<Label>("RoomCodeLabel");
            _btnCopyCode = RootElement.Q<Button>("BtnCopyCode");
            _playersContainer = RootElement.Q<ScrollView>("PlayersContainer");

            _btnReady = RootElement.Q<Button>("BtnReady");
            _btnStartGame = RootElement.Q<Button>("BtnStartGame");
            _btnLeaveRoom = RootElement.Q<Button>("BtnLeaveRoom");
            _btnEditProfile = RootElement.Q<Button>("BtnEditProfile");

            var board = RootElement.Q("LobbyBoard");
            void FitBoard(Rect rect)
            {
                float scale = Mathf.Min(rect.width / 1920f, rect.height / 1080f);
                if (board == null || scale <= 0f) return;
                board.style.scale = new Scale(new Vector3(scale, scale, 1f));
                board.style.left = (rect.width - 1920f * scale) * 0.5f;
                board.style.top = (rect.height - 1080f * scale) * 0.5f;
            }
            RootElement.RegisterCallback<GeometryChangedEvent>(evt => FitBoard(evt.newRect));
            FitBoard(RootElement.contentRect);

            _profileEditor = new ProfileEditorController(RootElement);
            _profileEditor.LoadFromPrefsOrData(Resources.Load<PlayerData>("PlayerData"));
            _lastProfileName = _profileEditor.PlayerName;
            _lastProfileColor = _profileEditor.SelectedColor;
            var nameField = RootElement.Q<TextField>("PlayerNameInput");
            nameField?.RegisterCallback<FocusOutEvent>(_ => CommitProfileIfChanged());
            nameField?.RegisterCallback<KeyDownEvent>(evt => { if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) CommitProfileIfChanged(); });
            foreach (var name in new[] { "BtnColorRed", "BtnColorOrange", "BtnColorGreen", "BtnColorBlue", "BtnColorPink" })
            {
                var swatch = RootElement.Q<Button>(name);
                if (swatch != null) swatch.clicked += CommitProfileIfChanged;
            }
            var no = RootElement.Q<Button>("ExitNo");
            var yes = RootElement.Q<Button>("ExitYes");
            if (no != null) { no.clicked += HideExit; UIFeedbackService.Instance?.BindButton(no); UIToolkitTweenService.BindInteractiveFeedback(no); }
            if (yes != null) { yes.clicked += () => { var action = _confirmExit; HideExit(); action?.Invoke(); }; UIFeedbackService.Instance?.BindButton(yes); UIToolkitTweenService.BindInteractiveFeedback(yes); }
            RootElement.RegisterCallback<KeyDownEvent>(evt => { if (evt.keyCode == KeyCode.Escape) { if (_confirmExit != null) HideExit(); else OnLeaveRoomClicked(); evt.StopPropagation(); } });

            // 4 Cartões persistentes
            for (int i = 0; i < 4; i++)
            {
                var slotRoot = RootElement.Q<VisualElement>($"SlotCard{i}");
                if (slotRoot != null)
                {
                    _slots[i] = new SlotCardElements
                    {
                        SlotRoot = slotRoot,
                        Occupied = slotRoot.Q<VisualElement>($"CardOccupied{i}"),
                        Empty = slotRoot.Q<VisualElement>($"CardEmpty{i}"),
                        NameBar = slotRoot.Q<VisualElement>($"PlayerNameBar{i}"),
                        NameLabel = slotRoot.Q<Label>($"PlayerNameLabel{i}"),
                        ColorBox = slotRoot.Q<VisualElement>($"PlayerColor{i}"),
                        PreviewRT = slotRoot.Q<VisualElement>($"PlayerPreviewRT{i}"),
                        AvatarIcon = slotRoot.Q<Label>($"PlayerAvatarIcon{i}"),
                        RoleLabel = slotRoot.Q<Label>($"PlayerRoleLabel{i}"),
                        ReadyBadge = slotRoot.Q<Label>($"PlayerReadyBadge{i}"),
                        LastKnownReady = false,
                        Initialized = true
                    };
                }
            }

            EnsureHostLaunchConfigPanel();
            BindEvents();
            UpdateRoomCodeDisplay();
            RefreshHostLaunchConfigUi();
        }

        private void OnSessionLaunchConfigChanged(SessionLaunchConfigData _)
        {
            RefreshHostLaunchConfigUi();
        }

        private static readonly string[] PresetLabels = { "Entrega — 3 noites", "Playtest de integração", "Tutorial — noite 0", "Noite de teste" };

        private void EnsureHostLaunchConfigPanel()
        {
            _hostConfigPanel = RootElement.Q("HostLaunchConfigPanel");
            _presetField = RootElement.Q<DropdownField>("PresetField");
            _difficultyField = RootElement.Q<DropdownField>("DifficultyField");
            _nightsField = RootElement.Q<DropdownField>("NightsField");
            _btnTutorial = RootElement.Q<Button>("TutorialButton");
            _seedField = RootElement.Q<TextField>("SeedField");
            _hostConfigStatusLabel = RootElement.Q<Label>("HostConfigStatus");
            _presetField.choices = new List<string>(PresetLabels);
            _difficultyField.choices = new List<string> { "Normal", "Difícil" };
            _nightsField.choices = new List<string> { "1 noite", "2 noites", "3 noites", "4 noites", "5 noites", "6 noites", "7 noites" };
            _presetField.RegisterValueChangedCallback(evt => {
                if (!IsLocalHostAuthority()) return;
                int i = Array.IndexOf(PresetLabels, evt.newValue);
                if (i < 0) return;
                var c = SessionLaunchConfig.Current;
                SessionLaunchConfig.ApplyHostSelection(BuiltInPresets[i], c.Difficulty, i == 0 ? 3 : c.MaxNights, c.SeedOverride, i == 2);
            });
            _difficultyField.RegisterValueChangedCallback(evt => {
                if (!IsLocalHostAuthority()) return;
                var c = SessionLaunchConfig.Current;
                SessionLaunchConfig.ApplyHostSelection(c.PresetId, evt.newValue == "Difícil" ? RunDifficulty.Hard : RunDifficulty.Normal, c.MaxNights, c.SeedOverride, c.IncludeNight0Tutorial);
            });
            _nightsField.RegisterValueChangedCallback(evt => {
                if (!IsLocalHostAuthority()) return;
                int i = _nightsField.choices.IndexOf(evt.newValue);
                if (i < 0) return;
                var c = SessionLaunchConfig.Current;
                SessionLaunchConfig.ApplyHostSelection(c.PresetId, c.Difficulty, i + 1, c.SeedOverride, c.IncludeNight0Tutorial);
            });
            _btnTutorial.clicked += ToggleTutorialNight0;
            UIFeedbackService.Instance?.BindButton(_btnTutorial);
            UIToolkitTweenService.BindInteractiveFeedback(_btnTutorial);
            _seedField.RegisterValueChangedCallback(evt => {
                if (!IsLocalHostAuthority()) return;
                var c = SessionLaunchConfig.Current;
                if (int.TryParse(evt.newValue, out int seed))
                    SessionLaunchConfig.ApplyHostSelection(c.PresetId, c.Difficulty, c.MaxNights, seed, c.IncludeNight0Tutorial);
                else _seedField.SetValueWithoutNotify(c.SeedOverride.ToString());
            });
        }

        private static bool IsLocalHostAuthority()
            => NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsServer;

        private void CyclePreset()
        {
            if (!IsLocalHostAuthority()) return;
            _presetIndex = (_presetIndex + 1) % BuiltInPresets.Length;
            string pid = BuiltInPresets[_presetIndex];
            bool tut = pid == "Tutorial_Noite0";
            var cur = SessionLaunchConfig.Current;
            SessionLaunchConfig.ApplyHostSelection(pid, cur.Difficulty, cur.MaxNights, cur.SeedOverride, tut);
        }

        private void CycleDifficulty()
        {
            if (!IsLocalHostAuthority()) return;
            var cur = SessionLaunchConfig.Current;
            var next = cur.Difficulty == RunDifficulty.Hard
                ? RunDifficulty.Normal
                : RunDifficulty.Hard;
            SessionLaunchConfig.ApplyHostSelection(cur.PresetId, next, cur.MaxNights, cur.SeedOverride, cur.IncludeNight0Tutorial);
        }

        private void CycleMaxNights()
        {
            if (!IsLocalHostAuthority()) return;
            var cur = SessionLaunchConfig.Current;
            int nextNights = cur.MaxNights switch
            {
                1 => 2,
                2 => 3,
                3 => 5,
                _ => 1
            };
            SessionLaunchConfig.ApplyHostSelection(cur.PresetId, cur.Difficulty, nextNights, cur.SeedOverride, cur.IncludeNight0Tutorial);
        }

        private void ToggleTutorialNight0()
        {
            if (!IsLocalHostAuthority()) return;
            var cur = SessionLaunchConfig.Current;
            SessionLaunchConfig.ApplyHostSelection(cur.PresetId, cur.Difficulty, cur.MaxNights, cur.SeedOverride, !cur.IncludeNight0Tutorial);
        }

        private void RefreshHostLaunchConfigUi()
        {
            if (_hostConfigPanel == null) return;
            bool host = IsLocalHostAuthority();
            var c = SessionLaunchConfig.Current;
            int i = Mathf.Max(0, Array.IndexOf(BuiltInPresets, c.PresetId));
            _presetField.SetValueWithoutNotify(PresetLabels[i]);
            _difficultyField.SetValueWithoutNotify(c.Difficulty == RunDifficulty.Hard ? "Difícil" : "Normal");
            _nightsField.SetValueWithoutNotify(_nightsField.choices[Mathf.Clamp(c.MaxNights, 1, 7) - 1]);
            _seedField.SetValueWithoutNotify(c.SeedOverride.ToString());
            _btnTutorial.EnableInClassList("tutorial-on", c.IncludeNight0Tutorial);
            _btnTutorial.tooltip = c.IncludeNight0Tutorial ? "Tutorial: Sim" : "Tutorial: Não";
            foreach (var field in new VisualElement[] { _presetField, _difficultyField, _nightsField, _seedField, _btnTutorial })
                field.SetEnabled(host);
            _hostConfigStatusLabel.text = host ? "Você configura a partida para todos." : "Apenas o anfitrião pode alterar.";
            var hint = RootElement.Q<Label>("PresetHint");
            if (hint != null) hint.text = new[] { "A jornada padrão da pizzaria.", "Sessão para testar a integração.", "Comece com o tutorial.", "Modo de teste sem limite de tempo." }[i];
        }

        private void CommitProfileIfChanged()
        {
            if (_savingProfile || _profileEditor == null || _launching || State == ScreenState.Hidden) return;
            string name = _profileEditor.PlayerName?.Trim();
            if (string.IsNullOrWhiteSpace(name)) name = "Jogador";
            Color color = _profileEditor.SelectedColor;
            if (name == _lastProfileName && color == _lastProfileColor) return;
            _lastProfileName = name;
            _lastProfileColor = color;
            _savingProfile = true;
            try { HandleLocalProfileSaved(name, color); }
            finally { _savingProfile = false; }
        }

        private void BindEvents()
        {
            if (_btnCopyCode != null)
            {
                UIFeedbackService.Instance?.BindButton(_btnCopyCode);
                UIToolkitTweenService.BindInteractiveFeedback(_btnCopyCode, 1.04f, 0.96f);
                _btnCopyCode.clicked += () =>
                {
                    if (!string.IsNullOrEmpty(_currentRoomCode))
                    {
                        GUIUtility.systemCopyBuffer = _currentRoomCode;
                        _btnCopyCode.tooltip = "Código copiado!";
                        UIFeedbackService.Instance?.PlaySuccess();
                    }
                };
            }

            if (_btnReady != null)
            {
                UIFeedbackService.Instance?.BindButton(_btnReady);
                UIToolkitTweenService.BindInteractiveFeedback(_btnReady, 1.03f, 0.97f);
                _btnReady.clicked += OnReadyClicked;
            }

            if (_btnStartGame != null)
            {
                UIFeedbackService.Instance?.BindButton(_btnStartGame);
                UIToolkitTweenService.BindInteractiveFeedback(_btnStartGame, 1.03f, 0.97f);
                _btnStartGame.clicked += OnStartGameClicked;
            }

            if (_btnLeaveRoom != null)
            {
                UIFeedbackService.Instance?.BindButton(_btnLeaveRoom);
                UIToolkitTweenService.BindInteractiveFeedback(_btnLeaveRoom, 1.03f, 0.97f);
                _btnLeaveRoom.clicked += OnLeaveRoomClicked;
            }

            if (_btnEditProfile != null)
            {
                UIFeedbackService.Instance?.BindButton(_btnEditProfile);
                UIToolkitTweenService.BindInteractiveFeedback(_btnEditProfile, 1.03f, 0.97f);
                _btnEditProfile.clicked += () =>
                {
                    RootElement?.Q<TextField>("PlayerNameInput")?.Focus();
                };
            }
        }

        private void HandleLocalProfileSaved(string savedName, Color savedColor)
        {
            var localPs = GetLocalPlayerState();
            bool currentlyReady = _optimisticReadyState ?? (localPs != null ? localPs.IsReady.Value : _offlineReady);

            if (currentlyReady)
            {
                _optimisticReadyState = false;
                _offlineReady = false;
                if (localPs != null)
                {
                    localPs.SetReady(false);
                }
                ApplyLocalReadyUI(false);
                NotificationManager.Show("Perfil alterado: 'Pronto' desmarcado para confirmação.", NotificationType.Info);
            }

            _profileEditor?.SaveProfileToStorage(Resources.Load<PlayerData>("PlayerData"));

            if (localPs != null)
            {
                localPs.UpdateProfile(savedName, savedColor);
            }

            NotificationManager.Show($"Perfil atualizado: {savedName}", NotificationType.Success);
            RefreshPlayers();
        }

        private void UpdateRoomCodeDisplay()
        {
            if (!string.IsNullOrEmpty(LobbyManager.CurrentJoinCode))
            {
                _currentRoomCode = LobbyManager.CurrentJoinCode;
            }
            else
            {
                _currentRoomCode = RoomDiscoveryService.GetLocalIPAddress();
            }

            if (_roomCodeLabel != null)
            {
                _roomCodeLabel.text = _currentRoomCode;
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

            if (RootElement == null || RootElement.style.display == DisplayStyle.None) return;
            if (Time.time - _lastUpdate < 0.25f) return;
            _lastUpdate = Time.time;

            RefreshPlayers();
        }

        private void RefreshPlayers()
        {
            if (_launching || (State != ScreenState.Active && State != ScreenState.Opening)) return;
            var nm = NetworkManager.Singleton;
            bool online = nm != null && nm.IsListening;
            var players = new List<PlayerState>();
            foreach (var ps in FindObjectsByType<PlayerState>(FindObjectsSortMode.None))
                if (ps != null && (!online || ps.IsSpawned)) players.Add(ps);
            players.Sort((a,b) => a.OwnerClientId.CompareTo(b.OwnerClientId));
            _observedPlayers.RemoveWhere(ps => {
                if (ps != null && players.Contains(ps)) return false;
                if (ps != null) { ps.IsReady.OnValueChanged -= OnPlayerReadyChanged; ps.PlayerName.OnValueChanged -= OnPlayerNameChanged; ps.PlayerColor.OnValueChanged -= OnPlayerColorChanged; }
                return true;
            });
            foreach (var ps in players)
                if (_observedPlayers.Add(ps))
                {
                    ps.IsReady.OnValueChanged += OnPlayerReadyChanged;
                    ps.PlayerName.OnValueChanged += OnPlayerNameChanged;
                    ps.PlayerColor.OnValueChanged += OnPlayerColorChanged;
                }

            var local = GetLocalPlayerState();
            if (!_profileEditorSyncedOnce && local != null && _profileEditor != null)
            {
                _profileEditorSyncedOnce = true;
                _profileEditor.SetProfileValuesWithoutNotify(local.PlayerName.Value.ToString(), local.PlayerColor.Value);
                _lastProfileName = _profileEditor.PlayerName;
                _lastProfileColor = _profileEditor.SelectedColor;
            }
            if (_optimisticReadyState.HasValue && local != null && local.IsReady.Value == _optimisticReadyState.Value)
                _optimisticReadyState = null;

            bool localReady = _optimisticReadyState ?? (local != null ? local.IsReady.Value : _offlineReady);
            bool offline = !online && players.Count == 0;
            int count = offline ? 1 : players.Count;
            int ready = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                bool occupied = i < count;
                var ps = i < players.Count ? players[i] : null;
                bool me = occupied && (offline || ps == local || (ps != null && ps.IsOwner));
                bool host = occupied && (offline || (ps != null && ps.OwnerClientId == 0));
                bool isReady = occupied && (me ? localReady : ps != null && ps.IsReady.Value);
                if (isReady) ready++;
                string name = !occupied ? "Vaga livre" : me ? _profileEditor.PlayerName : ps.PlayerName.Value.ToString();
                if (string.IsNullOrWhiteSpace(name)) name = "Jogador";
                Color color = me ? _profileEditor.SelectedColor : ps != null ? ps.PlayerColor.Value : Color.gray;
                var slot = _slots[i];
                if (!slot.Initialized) continue;
                slot.NameLabel.text = name;
                slot.RoleLabel.text = !occupied ? "Aguardando jogador" : me ? (host ? "Você · Anfitrião" : "Você") : host ? "Anfitrião" : "Jogador";
                for (int k=0;k<5;k++) slot.ColorBox.EnableInClassList("paint-"+k, occupied && k == NearestPaint(color));
                slot.ColorBox.EnableInClassList("paint-free", !occupied);
                slot.ReadyBadge.text = !occupied ? "Livre" : isReady ? "Pronto" : "Preparando";
                slot.ReadyBadge.tooltip = slot.ReadyBadge.text;
                slot.ReadyBadge.EnableInClassList("status-free", !occupied);
                slot.ReadyBadge.EnableInClassList("status-ready", occupied && isReady);
                slot.ReadyBadge.EnableInClassList("status-waiting", occupied && !isReady);
                if (isReady && !slot.LastKnownReady) UIFeedbackService.Instance?.PlayReady();
                _slots[i].LastKnownReady = isReady;
            }
            // Include all connected states in the denominator, even if an invalid fifth player appears.
            for (int i = _slots.Length; i < players.Count; i++) if (players[i].IsReady.Value) ready++;
            UpdateReadinessProgress(ready, count);
            ApplyLocalReadyUI(localReady);
            bool authority = IsLocalHostAuthority();
            bool canStart = authority && count > 0 && ready == count && localReady;
            _btnStartGame.style.display = authority ? DisplayStyle.Flex : DisplayStyle.None;
            _btnReady.SetEnabled(!online || local != null);
            _btnStartGame.SetEnabled(canStart);
            RootElement.Q<Label>("StartHint").text = !authority ? "Aguardando o anfitrião iniciar." : canStart ? "Tudo pronto! Hora de abrir a pizzaria." : $"Faltam {Mathf.Max(0, count-ready)} para a equipe ficar pronta.";
        }

        private static readonly Color[] PaintColors = { ProfileEditorController.RedColor, ProfileEditorController.OrangeColor, ProfileEditorController.GreenColor, ProfileEditorController.BlueColor, ProfileEditorController.PinkColor };
        private static int NearestPaint(Color color)
        {
            int best = 0; float distance = float.MaxValue;
            for (int i=0;i<PaintColors.Length;i++)
            {
                float d = ((Vector4)color - (Vector4)PaintColors[i]).sqrMagnitude;
                if (d < distance) { distance = d; best = i; }
            }
            return best;
        }

        private void UpdateReadinessProgress(int ready, int count)
        {
            RootElement.Q<Label>("HeadCount").text = $"{count}/4 jogadores";
            RootElement.Q<Label>("ReadyCount").text = $"{ready}/{count} prontos";
            RootElement.Q<Label>("ReadyProgressText").text = $"{ready}/{count}";
            float target = count > 0 ? Mathf.Clamp01((float)ready/count) : 0f;
            if (Mathf.Approximately(target, _targetReadyRatio)) return;
            _targetReadyRatio = target;
            _readinessTween?.Kill();
            var clip = RootElement.Q("ReadyFillClip");
            _readinessTween = DOTween.To(() => _shownReadyRatio, v => {
                _shownReadyRatio = v;
                clip.style.width = Length.Percent(v * 100f);
            }, target, 0.28f).SetEase(Ease.OutCubic).SetUpdate(true);
        }

        private void ApplyLocalReadyUI(bool ready)
        {
            _offlineReady = ready;
            _btnReady.EnableInClassList("is-ready", ready);
            _btnReady.tooltip = ready ? "Cancelar" : "Estou pronto";
        }

        private void OnReadyClicked()
        {
            CommitProfileIfChanged();
            var myState = GetLocalPlayerState();
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && myState == null) return;
            bool targetReady;

            if (_optimisticReadyState.HasValue)
            {
                targetReady = !_optimisticReadyState.Value;
            }
            else if (myState != null)
            {
                targetReady = !myState.IsReady.Value;
            }
            else
            {
                targetReady = !_offlineReady;
            }

            _optimisticReadyState = targetReady;
            _offlineReady = targetReady;

            Debug.Log($"[ReadyRoomPresenter] ✅ Ready alternado: novo={targetReady}, jogador={(myState != null ? myState.OwnerClientId.ToString() : "offline")}");

            if (myState != null)
            {
                myState.SetReady(targetReady);
            }

            ApplyLocalReadyUI(targetReady);
            UIFeedbackService.Instance?.PlayReady();
            RefreshPlayers();
        }

        private void OnStartGameClicked()
        {
            var nm = NetworkManager.Singleton;
            bool isNetworkingActive = nm != null && (nm.IsListening || nm.IsClient || nm.IsServer);

            // A01: Cliente conectado NUNCA inicia carga local nem fallback de SceneManager.
            if (isNetworkingActive && !nm.IsServer)
            {
                Debug.LogWarning("[ReadyRoomPresenter] Cliente conectado não pode iniciar a partida manualmente.");
                if (_btnStartGame != null) _btnStartGame.SetEnabled(false);
                ModalPresenter.Instance?.ShowAlert("Aguarde o Líder", "Apenas o líder da sala (Host) pode iniciar o turno.");
                return;
            }

            var myState = GetLocalPlayerState();
            if (isNetworkingActive)
            {
                // Valida prontidão real no servidor antes de iniciar transição em rede
                var allPlayers = FindObjectsByType<PlayerState>(FindObjectsSortMode.None);
                bool anyNotReady = false;
                int connectedCount = 0;
                for (int i = 0; i < allPlayers.Length; i++)
                {
                    var ps = allPlayers[i];
                    if (ps == null || !ps.IsSpawned) continue;
                    connectedCount++;
                    bool ready = ps.IsReady.Value;
                    if (!ready)
                    {
                        anyNotReady = true;
                        break;
                    }
                }

                if (anyNotReady || connectedCount == 0)
                {
                    ModalPresenter.Instance?.ShowAlert("Equipe Não Pronta", "Todos os jogadores conectados precisam confirmar que estão prontos.");
                    if (_btnStartGame != null) _btnStartGame.SetEnabled(true);
                    return;
                }
            }
            else if (!_offlineReady && (myState == null || !myState.IsReady.Value))
            {
                ModalPresenter.Instance?.ShowAlert("Não Pronto", "Marque 'ESTOU PRONTO' antes de iniciar o turno offline.");
                if (_btnStartGame != null) _btnStartGame.SetEnabled(true);
                return;
            }

            if (_launching) return;
            if (_btnStartGame != null) _btnStartGame.SetEnabled(false);
            _launching = true;
            CharacterPreviewRig.Instance?.SetActive(false);

            if (RoomDiscoveryService.Instance != null) RoomDiscoveryService.Instance.StopHosting();
            UgsLobbySessionService.StopHostingLobby();

            UIFeedbackService.Instance?.PlaySuccess();

            if (myState != null && !myState.IsReady.Value)
            {
                myState.SetReady(true);
            }

            string targetScene = ScaryParty.VisualStyles.VisualStyleRuntimeConfig.GetGameplaySceneName();
            if (!Application.CanStreamedLevelBeLoaded(targetScene))
            {
                targetScene = ScaryParty.VisualStyles.VisualStyleRuntimeConfig.CanonicalGameplaySceneName;
            }

            var cfg = SessionLaunchConfig.Current;
            int initialNight = cfg.HasHostSelection && cfg.IncludeNight0Tutorial ? 0 : 1;
            var nightPreview = ScaryParty.Pizzeria.Domain.Services.NightCycleService.GetDefaultParameters(Math.Max(1, initialNight));
            var coordinator = PizzeriaSceneLoadingCoordinator.EnsureInstance();

            if (isNetworkingActive)
            {
                if (nm.SceneManager == null)
                {
                    _launching = false;
                    _profileEditor?.ActivatePreview();
                    Debug.LogError("[ReadyRoomPresenter] NetworkSceneManager indisponível no servidor.");
                    if (_btnStartGame != null) _btnStartGame.SetEnabled(true);
                    ModalPresenter.Instance?.ShowAlert("Erro de Rede", "Gerenciador de cena de rede indisponível.");
                    return;
                }

                SessionLaunchConfig.TryBroadcastToAllClients();
                var status = coordinator.BeginNetworkedTransition(targetScene, initialNight, nightPreview.RevenueGoal);
                if (status != SceneEventProgressStatus.Started)
                {
                    _launching = false;
                    _profileEditor?.ActivatePreview();
                    Debug.LogError($"[ReadyRoomPresenter] LoadScene em rede falhou com status: {status}");
                    if (_btnStartGame != null) _btnStartGame.SetEnabled(true);
                    ModalPresenter.Instance?.ShowAlert("Erro ao Iniciar", $"Não foi possível carregar a cena em rede ({status}).");
                }
            }
            else
            {
                coordinator.SetNightContext(initialNight, nightPreview.RevenueGoal);
                coordinator.TransitionToScene(targetScene);
            }
        }

        private void OnLeaveRoomClicked()
        {
            Action doLeave = () =>
            {
                _isLeavingVoluntarily = true;
                _launching = true;
                CharacterPreviewRig.Instance?.SetActive(false);
                if (RoomDiscoveryService.Instance != null) RoomDiscoveryService.Instance.StopHosting();
                UgsLobbySessionService.StopHostingLobby();
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                {
                    NetworkManager.Singleton.Shutdown();
                }
                ScaryParty.Pizzeria.Presentation.PizzeriaSceneLoadingCoordinator.EnsureInstance().TransitionToScene("LobbyScene");
            };

            _confirmExit = doLeave;
            RootElement.Q<Label>("ExitMessage").text = IsLocalHostAuthority() ? "Ao sair, a sala será encerrada." : "Você retornará ao lobby.";
            var overlay = RootElement.Q("ExitOverlay");
            overlay.AddToClassList("is-open");
            RootElement.Q<Button>("ExitNo")?.Focus();
        }

        private void HideExit()
        {
            _confirmExit = null;
            RootElement?.Q("ExitOverlay")?.RemoveFromClassList("is-open");
        }

        private PlayerState GetLocalPlayerState()
        {
            if (NetworkManager.Singleton?.SpawnManager != null)
            {
                var po = NetworkManager.Singleton.SpawnManager.GetLocalPlayerObject();
                if (po != null)
                {
                    var ps = po.GetComponent<PlayerState>();
                    if (ps != null) return ps;
                }
            }

            var all = FindObjectsByType<PlayerState>(FindObjectsSortMode.None);
            foreach (var ps in all)
            {
                if (ps != null && ps.IsOwner) return ps;
            }

            // Fallback: se houver exatamente 1 jogador e formos o Host/Server, é o jogador local
            if (all.Length == 1 && (NetworkManager.Singleton == null || NetworkManager.Singleton.IsServer))
            {
                return all[0];
            }

            return null;
        }

        public void Open(Action onComplete = null)
        {
            PizzeriaSceneLoadingCoordinator.EnsureInstance();
            EnsureInitialized();
            EnsureDisconnectHooks();
            if (RootElement == null)
            {
                onComplete?.Invoke();
                return;
            }

            _launching = false;
            State = ScreenState.Opening;
            _profileEditor?.ActivatePreview();
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            SessionLaunchConfig.EnsureNetworkHooksRegistered();
            UpdateRoomCodeDisplay();
            RefreshPlayers();
            RefreshHostLaunchConfigUi();

            UIToolkitTweenService.FadeIn(RootElement, 0.22f, () =>
            {
                State = ScreenState.Active;
                onComplete?.Invoke();
            });
        }

        public void Close(Action onComplete = null)
        {
            if (RootElement == null)
            {
                State = ScreenState.Hidden;
                CharacterPreviewRig.Instance?.SetActive(false);
                _boundPreviewSlotIndex = -1;
                onComplete?.Invoke();
                return;
            }

            HideExit();
            _readinessTween?.Kill();
            _targetReadyRatio = -1f;
            State = ScreenState.Closing;
            UIToolkitTweenService.FadeOut(RootElement, 0.18f, () =>
            {
                State = ScreenState.Hidden;
                CharacterPreviewRig.Instance?.SetActive(false);
                onComplete?.Invoke();
            });
        }
    }
}
