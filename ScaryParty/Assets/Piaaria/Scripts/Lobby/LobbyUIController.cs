using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public class LobbyUIController : MonoBehaviour
{
    public LobbyManager LobbyManager;
    private UIDocument _document;

    // Elementos da UI
    private TextField _playerNameInput;
    private VisualElement _colorPreview;
    private Button _btnColor1, _btnColor2, _btnColor3, _btnColor4;
    private Button _btnSaveProfile;
    
    private ScrollView _roomList;
    private Button _btnRefreshRooms;

    private TextField _roomNameInput;
    private Button _btnCreateRoom;

    private TextField _manualIpInput;
    private Button _btnJoinManual;

    // LAN
    private TextField _lanIpInput;
    private Button _btnCreateLAN;
    private Button _btnJoinLAN;

    private List<RoomInfo> _latestLANRooms = new List<RoomInfo>();

    private void OnEnable()
    {
        if (FindFirstObjectByType<ScaryParty.UI.Piaria.Presenters.LobbyPresenter>() != null ||
            FindFirstObjectByType<ScaryParty.UI.Piaria.Presenters.MainMenuPresenter>() != null)
        {
            // O novo sistema de interface P.I.A.R.I.A gerencia a cena
            enabled = false;
            return;
        }

        _document = GetComponent<UIDocument>();
        if (_document == null)
        {
            // Busca na cena caso o UIDocument esteja em outro GameObject (ex: --- UI ---)
            _document = FindObjectOfType<UIDocument>();
        }

        if (_document == null || LobbyManager == null)
        {
            Debug.LogError("[LobbyUI] UIDocument or LobbyManager missing!");
            return;
        }

        var root = _document.rootVisualElement;

        // Perfil
        _playerNameInput = root.Q<TextField>("PlayerNameInput");
        _colorPreview = root.Q<VisualElement>("ColorPreview");
        _btnColor1 = root.Q<Button>("BtnColor1");
        _btnColor2 = root.Q<Button>("BtnColor2");
        _btnColor3 = root.Q<Button>("BtnColor3");
        _btnColor4 = root.Q<Button>("BtnColor4");
        _btnSaveProfile = root.Q<Button>("BtnSaveProfile");

        // Lista de Salas
        _roomList = root.Q<ScrollView>("RoomList");
        _btnRefreshRooms = root.Q<Button>("BtnRefreshRooms");

        // Criar Sala
        _roomNameInput = root.Q<TextField>("RoomNameInput");
        _btnCreateRoom = root.Q<Button>("BtnCreateRoom");

        // Entrada Manual
        _manualIpInput = root.Q<TextField>("ManualIpInput");
        _btnJoinManual = root.Q<Button>("BtnJoinManual");

        // LAN
        _lanIpInput = root.Q<TextField>("LanIpInput");
        _btnCreateLAN = root.Q<Button>("BtnCreateLAN");
        _btnJoinLAN = root.Q<Button>("BtnJoinLAN");

        if (_lanIpInput != null && string.IsNullOrEmpty(_lanIpInput.value))
        {
            _lanIpInput.value = RoomDiscoveryService.GetLocalIPAddress();
        }

        if (RoomDiscoveryService.Instance != null)
        {
            RoomDiscoveryService.Instance.OnRoomsUpdated += OnLANRoomsDiscovered;
            OnLANRoomsDiscovered(RoomDiscoveryService.Instance.GetDiscoveredRooms());
        }

        Debug.Log("[LobbyUI] Elements queried, registering callbacks...");
        RegisterCallbacks();
        LoadProfileData();
    }

    private void OnDisable()
    {
        if (RoomDiscoveryService.Instance != null)
        {
            RoomDiscoveryService.Instance.OnRoomsUpdated -= OnLANRoomsDiscovered;
        }
    }

    private void OnLANRoomsDiscovered(List<RoomInfo> rooms)
    {
        _latestLANRooms = rooms ?? new List<RoomInfo>();

        if (_latestLANRooms.Count > 0)
        {
            if (_lanIpInput != null && (string.IsNullOrEmpty(_lanIpInput.value) || _lanIpInput.value == "127.0.0.1" || _lanIpInput.value == RoomDiscoveryService.GetLocalIPAddress()))
            {
                _lanIpInput.value = _latestLANRooms[0].HostIP;
            }
        }
    }

    private void RegisterCallbacks()
    {
        _btnColor1.clicked += () => SetPlayerColor(new Color(1f, 0.4f, 0f)); // Laranja
        _btnColor2.clicked += () => SetPlayerColor(new Color(0.2f, 0.8f, 0.2f)); // Verde
        _btnColor3.clicked += () => SetPlayerColor(new Color(0.2f, 0.4f, 1f)); // Azul
        _btnColor4.clicked += () => SetPlayerColor(new Color(0.8f, 0.2f, 0.8f)); // Roxo

        _btnSaveProfile.clicked += SaveProfileData;

        _btnRefreshRooms.clicked += async () => 
        { 
            Debug.Log("[LobbyUI] Refresh clicked.");
            _roomList.Clear(); 
            var noRoomsLabel = new Label("Buscando salas...");
            noRoomsLabel.AddToClassList("no-rooms-label");
            _roomList.Add(noRoomsLabel);

            var lobbies = await LobbyManager.QueryLobbiesAsync();
            UpdateLobbyList(lobbies);
        };

        _btnCreateRoom.clicked += OnCreateRoomClicked;
        _btnJoinManual.clicked += OnJoinManualClicked;

        _btnCreateLAN.clicked += OnCreateLANClicked;
        _btnJoinLAN.clicked += OnJoinLANClicked;
    }

    private void LoadProfileData()
    {
        if (LobbyManager.PlayerData != null)
        {
            _playerNameInput.value = LobbyManager.PlayerData.PlayerName;
            SetPlayerColor(LobbyManager.PlayerData.PlayerColor);
        }
    }

    private void SaveProfileData()
    {
        if (LobbyManager.PlayerData != null)
        {
            LobbyManager.PlayerData.PlayerName = _playerNameInput.value;
            LobbyManager.PlayerData.Save();
            Debug.Log($"[LobbyUI] Profile Saved: {_playerNameInput.value}");
        }
    }

    private void SetPlayerColor(Color color)
    {
        _colorPreview.style.backgroundColor = color;
        if (LobbyManager.PlayerData != null)
        {
            LobbyManager.PlayerData.PlayerColor = color;
            LobbyManager.PlayerData.Save();
        }
    }

    private void UpdateLobbyList(List<Unity.Services.Lobbies.Models.Lobby> lobbies)
    {
        _roomList.Clear();

        int totalRooms = 0;

        // Primeiro, adiciona as salas LAN encontradas
        if (_latestLANRooms != null && _latestLANRooms.Count > 0)
        {
            foreach (var lanRoom in _latestLANRooms)
            {
                totalRooms++;
                var roomElement = new VisualElement();
                roomElement.AddToClassList("room-entry");

                var roomNameLabel = new Label($"🌐 [LAN] {lanRoom.RoomName}");
                roomNameLabel.AddToClassList("room-name");

                var roomDetailsLabel = new Label($"IP: {lanRoom.HostIP}:{lanRoom.Port}");
                roomDetailsLabel.AddToClassList("room-details");

                var joinBtn = new Button(() => {
                    Debug.Log($"[LobbyUI] Entrando na sala LAN {lanRoom.RoomName} ({lanRoom.HostIP})");
                    SaveProfileData();
                    LobbyManager.JoinLANClient(lanRoom.HostIP);
                });
                joinBtn.text = "ENTRAR LAN";
                joinBtn.AddToClassList("join-btn");

                var infoContainer = new VisualElement();
                infoContainer.Add(roomNameLabel);
                infoContainer.Add(roomDetailsLabel);

                roomElement.Add(infoContainer);
                roomElement.Add(joinBtn);

                _roomList.Add(roomElement);
            }
        }

        // Em seguida, adiciona as salas Relay / Unity Lobby
        if (lobbies != null && lobbies.Count > 0)
        {
            foreach (var lobby in lobbies)
            {
                totalRooms++;
                var roomElement = new VisualElement();
                roomElement.AddToClassList("room-entry");

                var roomNameLabel = new Label($"🎃 {lobby.Name}");
                roomNameLabel.AddToClassList("room-name");

                int players = lobby.MaxPlayers - lobby.AvailableSlots;
                var roomDetailsLabel = new Label($"Players: {players}/{lobby.MaxPlayers}");
                roomDetailsLabel.AddToClassList("room-details");

                string joinCode = "";
                if (lobby.Data != null && lobby.Data.ContainsKey("JoinCode"))
                {
                    joinCode = lobby.Data["JoinCode"].Value;
                }

                var joinBtn = new Button(() => {
                    Debug.Log($"[LobbyUI] Clicked Join on {lobby.Name} with Code {joinCode}");
                    SaveProfileData();
                    LobbyManager.JoinRelayRoom(joinCode);
                });
                joinBtn.text = "ENTRAR";
                joinBtn.AddToClassList("join-btn");
                if (string.IsNullOrEmpty(joinCode)) joinBtn.SetEnabled(false);

                var infoContainer = new VisualElement();
                infoContainer.Add(roomNameLabel);
                infoContainer.Add(roomDetailsLabel);

                roomElement.Add(infoContainer);
                roomElement.Add(joinBtn);

                _roomList.Add(roomElement);
            }
        }

        if (totalRooms == 0)
        {
            var noRoomsLabel = new Label("Nenhuma sala encontrada...");
            noRoomsLabel.AddToClassList("no-rooms-label");
            _roomList.Add(noRoomsLabel);
        }
    }

    private void OnCreateRoomClicked()
    {
        Debug.Log("[LobbyUI] Create Room clicked.");
        string roomName = _roomNameInput.value;
        if (string.IsNullOrEmpty(roomName)) roomName = $"{_playerNameInput.value}'s Party";
        
        SaveProfileData();
        LobbyManager.CreateRelayRoom(roomName);
    }

    private void OnJoinManualClicked()
    {
        Debug.Log("[LobbyUI] Join Manual clicked.");
        
        // Vamos usar o campo que antes era o IP Manual para receber o Join Code do Relay!
        string joinCode = _manualIpInput.value;
        
        if (string.IsNullOrEmpty(joinCode))
        {
            Debug.LogError("[LobbyUI] Join Code está vazio!");
            return;
        }

        SaveProfileData();
        LobbyManager.JoinRelayRoom(joinCode);
    }

    private void OnCreateLANClicked()
    {
        Debug.Log("[LobbyUI] Create LAN clicked.");
        string roomName = _roomNameInput.value;
        if (string.IsNullOrEmpty(roomName)) roomName = $"{_playerNameInput.value}'s LAN Party";
        
        SaveProfileData();
        LobbyManager.StartLANHost(roomName);
    }

    private void OnJoinLANClicked()
    {
        Debug.Log("[LobbyUI] Join LAN clicked.");
        string ip = _lanIpInput.value;
        if (string.IsNullOrEmpty(ip))
        {
            Debug.LogError("[LobbyUI] IP está vazio!");
            return;
        }

        SaveProfileData();
        if (_btnJoinLAN != null)
        {
            _btnJoinLAN.text = "CONECTANDO...";
            _btnJoinLAN.SetEnabled(false);
        }

        LobbyManager.JoinLANClient(ip);
    }
}
