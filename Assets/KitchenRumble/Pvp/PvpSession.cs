using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using KitchenRumble.Vfx;
namespace KitchenRumble.Pvp
{
    // Four-client LAN session. Gameplay adapters subscribe to SessionChanged and use stable slots.
    public sealed partial class PvpSession : MonoBehaviour
    {
        [Serializable] public sealed class LobbyState
        {
            public ulong[] clients = new ulong[0];
            public bool[] ready = new bool[0];
            public int[] roles = new int[0];
            public int[] swapTargets = new int[0];
            public bool running, aborted;
            public bool[] bots = new bool[4];
            public int aiCount;
            public bool IsParticipant(int role) => Array.IndexOf(roles, role) >= 0 || bots[role];
            public string message = "1-4 human players. Host starts when everyone is ready.";
        }
        public static PvpSession Instance { get; private set; }
        public event Action<LobbyState> SessionChanged;
        public LobbyState State { get; private set; } = new LobbyState();
        public MatchRules Rules { get; private set; }
        public RulesConfig settings = new RulesConfig();
        NetworkManager manager;
        public NetworkManager Manager => manager;
        bool quickSolo, soloSetup;
        int soloRole;
        string roomAddress, connectionError;
        float nextAddressCheck, copiedUntil;
        string address = "";
        bool joinForm, focusAddress, leaving;
        public bool MatchMenuOpen { get; private set; }
        SaladTutorial tutorial;
        float connectDeadline;
        readonly System.Collections.Generic.Dictionary<ulong,bool> readiness = new System.Collections.Generic.Dictionary<ulong,bool>();
        bool handlers, smoke, autoReady, smokeSucceeded; float smokeEnd;
        GUIStyle lobbyLabel, lobbyButton, lobbyField, creditsLabel; Font lobbyFont; PvpLobbyView lobbyView; EventSystem uiEvents; bool creditsOpen;
        const string Snapshot = "pvp/lobby", Ready = "pvp/ready";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (SceneManager.GetActiveScene().name == "1" && Instance == null)
                new GameObject("PVP LAN Session").AddComponent<PvpSession>();
        }
        void Awake()
        {
            Instance = this; Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            InitializePreferences();
            var sky = Resources.Load<Material>("PaperSky");
            if (sky != null) { RenderSettings.skybox = sky; DynamicGI.UpdateEnvironment(); }
            KitchenAudio.Verbose = Array.IndexOf(Environment.GetCommandLineArgs(), "-pvpAudioSmoke") >= 0 || PvpGame.EditorPlaytest;
            KitchenAudio.Boot(gameObject);
            KitchenVfx.Verbose = KitchenAudio.Verbose;
            KitchenVfx.Boot(gameObject);
            var transport = gameObject.AddComponent<UnityTransport>();
            manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = false, ConnectionApproval = true };
            manager.ConnectionApprovalCallback = Approve;
            manager.OnClientConnectedCallback += Connected;
            manager.OnClientDisconnectCallback += Disconnected;
            manager.OnServerStarted += Register;
            // Prevent the handoff scene's multiple local controllers from reading the same keyboard in the lobby.
            foreach (var controller in FindObjectsByType<ThirdPersonController>(FindObjectsSortMode.None)) controller.enabled = false;
            foreach (var knife in FindObjectsByType<SideKnife>(FindObjectsSortMode.None)) knife.enabled = false;
            foreach(var controller in FindObjectsByType<FirstPersonController>(FindObjectsSortMode.None))controller.enabled=false;
            foreach(var prop in FindObjectsByType<UfoFloat>(FindObjectsSortMode.None))prop.enabled=false;
            foreach(var t in FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(t.name=="fire"){var hover=t.GetComponent<CheeseTorch>()??t.gameObject.AddComponent<CheeseTorch>();hover.Bind();break;}
            gameObject.AddComponent<PvpGame>();
            LobbyCast.Show();
            var lobbyPrefab = Resources.Load<PvpLobbyView>("PvpLobby");
            lobbyView = lobbyPrefab != null ? Instantiate(lobbyPrefab) : PvpLobbyView.Create();
            lobbyView.Bind(this);
            if(!Application.isBatchMode){Cursor.lockState = CursorLockMode.None; Cursor.visible = true;}
        }
        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            smoke = Array.IndexOf(args,"-pvpSmoke") >= 0 || Array.IndexOf(args,"-pvpMatchSmoke") >= 0; smokeEnd = Time.realtimeSinceStartup + 25;
            loadoutSmoke=Array.IndexOf(args,"-pvpLoadoutSmoke")>=0;
            rosterSmoke=Array.IndexOf(args,"-pvpRosterSmoke")>=0;
            if((loadoutSmoke||rosterSmoke) && Array.IndexOf(args,"-pvpHost")>=0) preferredRole=(int)Ingredient.Tomato;
            quickSolo=Array.IndexOf(args,"-pvpSolo")>=0;
            if(quickSolo)State.aiCount=3;
            autoReady=rosterSmoke || loadoutSmoke || quickSolo || Array.IndexOf(args,"-pvpAiTest")>=0 || smoke || Array.IndexOf(args,"-pvpReady")>=0;
            if (PvpGame.EditorMatchRequested || PvpGame.EditorSoloRequested) { quickSolo=true; autoReady=true; State.aiCount=3; }
            if(quickSolo)Connect(true);
            else if(Array.IndexOf(args,"-pvpHost")>=0)lobbyView.hostButton.onClick.Invoke();
            if(Array.IndexOf(args,"-pvpClient")>=0){lobbyView.joinButton.onClick.Invoke();address="127.0.0.1";Connect(false);}
        }
        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.Approved = !State.running && !State.aborted && manager.ConnectedClientsIds.Count < 4;
            if (response.Approved && request.Payload != null && request.Payload.Length == 1)
                requestedRoles[request.ClientNetworkId] = request.Payload[0];
            response.CreatePlayerObject = false;
            response.Reason = response.Approved ? "" : "Room full or round already started";
            response.Pending = false;
        }
        void Register()
        {
            if (handlers || manager.CustomMessagingManager == null) return;
            manager.CustomMessagingManager.RegisterNamedMessageHandler(Snapshot, ReceiveState);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(Ready, ReceiveReady);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RoleMessage, ReceiveRole);
            handlers = true;
        }
        void Connect(bool host)
        {
            if (manager.IsListening) return;
            connectionError=null;
            string endpoint=host ? "127.0.0.1" : address.Trim();
            if(!IPAddress.TryParse(endpoint,out var ip)||ip.AddressFamily!=AddressFamily.InterNetwork)
            {
                connectionError="Enter the host computer's IPv4 address.";
                return;
            }
            ushort port=7777;
            if(Application.isBatchMode && ushort.TryParse(Environment.GetEnvironmentVariable("KITCHEN_PLAYTEST_PORT"),out ushort testPort) && testPort>0)
                port=testPort;
            manager.GetComponent<UnityTransport>().SetConnectionData(endpoint,port,"0.0.0.0");
            manager.NetworkConfig.ConnectionData = new byte[] { (byte)preferredRole };
            connectDeadline = Time.realtimeSinceStartup + 12f;
            bool success = host ? manager.StartHost() : manager.StartClient();
            Register();
            if (!success) connectionError = "Could not start session. Check the address and port 7777.";
        }
        void Connected(ulong id)
        {
            Register();
            if (manager.IsServer) { AssignRole(id); readiness[id] = id==manager.LocalClientId || autoReady; Publish(); }
            if (autoReady && id == manager.LocalClientId) SetReady();
            if(quickSolo && manager.IsServer && !State.running)StartMatch();
        }
        void Disconnected(ulong id)
        {
            if(leaving || State.aborted)return;
            if (manager.IsServer)
            {
                readiness.Remove(id);
                ClearOffers(id);
                assignedRoles.Remove(id);
                requestedRoles.Remove(id);
                if (State.running) { State.running=false; State.aborted=true; State.message="Player disconnected. Round stopped."; }
                Publish();
            }
            else { State.running=false;State.aborted=true;State.message=string.IsNullOrEmpty(manager.DisconnectReason) ? "Connection lost. Check the host IP and make sure the room is open." : manager.DisconnectReason;SessionChanged?.Invoke(State); }
        }
        void SetReady()
        {
            if (manager.IsServer) { readiness[manager.LocalClientId]=true;Publish();return; }
            using(var writer=new FastBufferWriter(1,Allocator.Temp))
            {writer.WriteValueSafe((byte)1);manager.CustomMessagingManager.SendNamedMessage(Ready,NetworkManager.ServerClientId,writer,NetworkDelivery.ReliableSequenced);}
        }
        void ReceiveReady(ulong sender,FastBufferReader reader)
        {
            if(!manager.IsServer || State.running || State.aborted || !readiness.ContainsKey(sender))return;
            if(!reader.TryBeginRead(1))return;reader.ReadValueSafe(out byte value);
            readiness[sender]=value==1;Publish();
        }
        void Publish()
        {
            var ids=new System.Collections.Generic.List<ulong>(readiness.Keys);ids.Sort();
            State.clients=ids.ToArray();State.roles=ids.Select(id=>assignedRoles[id]).ToArray();State.swapTargets=ids.Select(SwapTarget).ToArray();State.aiCount=Mathf.Clamp(State.aiCount,0,4-ids.Count);State.ready=new bool[ids.Count];bool all=ids.Count==4;
            for(int i=0;i<ids.Count;i++){State.ready[i]=readiness[ids[i]];all &= State.ready[i];}
            if(smoke&&all&&!State.running&&!State.aborted)BeginMatch();
            SessionChanged?.Invoke(State);
            if(manager.ShutdownInProgress || manager.CustomMessagingManager==null)return;
            string json=JsonUtility.ToJson(State);
            using(var writer=new FastBufferWriter(4096,Allocator.Temp))
            {writer.WriteValueSafe(json);foreach(ulong id in ids)if(id!=manager.LocalClientId)manager.CustomMessagingManager.SendNamedMessage(Snapshot,id,writer,NetworkDelivery.ReliableSequenced);}
        }
        void BeginMatch()
        {
            int remainingBots=State.aiCount;
            for(int i=0;i<4;i++){
                State.bots[i]=remainingBots>0 && Array.IndexOf(State.roles,i)<0;
                if(State.bots[i])remainingBots--;
            }
            var participants = new bool[4];
            for (int role = 0; role < participants.Length; role++) participants[role] = State.IsParticipant(role);
            var config = settings;
            var args = Environment.GetCommandLineArgs();
            if (Application.isBatchMode && (Array.IndexOf(args, "-pvpMatchSmoke") >= 0 || Array.IndexOf(args, "-pvpAiTest") >= 0))
                config = new RulesConfig { hitsToDrop = 3, ovenSeconds = 1.5f, panSeconds = 1.5f, torchSeconds = 1.5f, sinkSeconds = 1.5f };
            Rules = new MatchRules(config);
            Rules.Start(participants);
            State.running = true;
            State.message = "Match started";
            Debug.Log("[PVP] MATCH START humans="+State.clients.Length+" AI="+State.aiCount);
        }
        void StartMatch()
        {
            if(!manager.IsServer||State.running||State.aborted||readiness.Count<1)return;
            foreach(var ready in readiness.Values)if(!ready){State.message="Waiting for connected players to ready";Publish();return;}
            BeginMatch();Publish();
        }
        void ReceiveState(ulong sender,FastBufferReader reader)
        {
            if(manager.IsServer||sender!=NetworkManager.ServerClientId)return;
            reader.ReadValueSafe(out string json);State=JsonUtility.FromJson<LobbyState>(json);
            SessionChanged?.Invoke(State);
            if(State.running)Debug.Log("[PVP] CLIENT RECEIVED FOUR-PLAYER START");
        }
        void Update()
        {
            if (lobbyView != null)
            {
                bool show = tutorial == null && !OverlayOpen && !soloSetup && !joinForm && !leaving && !manager.IsListening && !State.aborted;
                bool enableEvents = show || (tutorial != null && !OverlayOpen && !leaving);
                if (uiEvents == null) uiEvents = FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);
                if (uiEvents != null && uiEvents.gameObject.activeSelf != enableEvents)
                {
                    if (!enableEvents) uiEvents.SetSelectedGameObject(null);
                    uiEvents.gameObject.SetActive(enableEvents);
                }
                if (lobbyView.gameObject.activeSelf != show)
                {
                    if (!show && lobbyView.address != null) lobbyView.address.DeactivateInputField();
                    lobbyView.gameObject.SetActive(show);
                }
            }
            if(leaving)return;
            if (!Application.isBatchMode && manager.IsServer && !State.running && !State.aborted && Time.unscaledTime >= nextAddressCheck)
            {
                nextAddressCheck = Time.unscaledTime + 5f;
                string current = LanHostAddress.Find();
                if (current != roomAddress) copiedUntil = 0f;
                roomAddress = current;
            }
            if(loadoutSmoke)LoadoutSmokeTick();
            if(rosterSmoke)RosterSmokeTick();
            if(joinForm && manager.IsListening && State.clients.Length==0 && !State.aborted && Time.realtimeSinceStartup >= connectDeadline)
            {
                State.aborted=true; State.message="No reply from "+address+". Check the host address and LAN or VPN connection.";
                manager.Shutdown();
            }
            var keyboard=UnityEngine.InputSystem.Keyboard.current;
            if(keyboard!=null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if(OverlayOpen)CloseOverlay();
                else OpenOverlay();
            }
            var args=Environment.GetCommandLineArgs();
            if(manager.IsServer&&!State.running&&!State.aborted&&Array.IndexOf(args,"-pvpAiTest")>=0&&Time.realtimeSinceStartup>3){int expected=1;int at=Array.IndexOf(args,"-pvpHumans");if(at>=0&&at+1<args.Length)int.TryParse(args[at+1],out expected);if(State.clients.Length==expected){State.aiCount=4-expected;StartMatch();}}
            smokeSucceeded |= State.running;
            if(smoke && Array.IndexOf(Environment.GetCommandLineArgs(),"-pvpMatchSmoke")<0 && (Time.realtimeSinceStartup>smokeEnd || smokeSucceeded && Time.realtimeSinceStartup>12))
            {Debug.Log(smokeSucceeded?"[PVP] SESSION SMOKE PASS":"[PVP] SESSION SMOKE FAIL");Application.Quit(smokeSucceeded?0:2);}
        }
        public void SetAddress(string value) { address = value; }
        public void StartSaladTutorial()
        {
            if (tutorial != null || leaving || OverlayOpen || soloSetup || joinForm || manager.IsListening || State.aborted) return;
            lobbyView.gameObject.SetActive(false);
            KitchenAudio.PlayUiStart();
            KitchenAudio.Instance?.FadeMusicOut();
            tutorial = new GameObject("Salad school").AddComponent<SaladTutorial>();
            tutorial.Begin(this);
        }

        internal void ExitSaladTutorial()
        {
            if (tutorial != null) ReturnHome();
        }

        public void StartSolo()
        {
            connectionError=null;
            soloRole=preferredRole;
            soloSetup=true;
        }

        void DrawSoloSetup(float width, float height)
        {
            PrepareOverlayStyles();
            GUI.BeginGroup(new Rect((width-756f)*.5f,(height-382f)*.5f,756,382));
            Fill(new Rect(0,0,756,382), Ink);
            Fill(new Rect(0,0,756,6), Gold);
            GUI.Label(new Rect(32,24,690,56),"Choose your character",overlayTitle);
            GUI.Label(new Rect(32,82,690,40),"Solo against three AI opponents",overlayText);
            for(int role=0;role<4;role++)
            {
                float x=32+role*176;
                var icon = new Rect(x+32,142,97,55);
                var nameBar = new Rect(x,206,162,48);
                var tile = Rect.MinMaxRect(nameBar.xMin,icon.yMin,nameBar.xMax,nameBar.yMax);
                GUI.DrawTexture(icon,KitchenUi.Icon(role,true,97,55));
                if(PanelButton(nameBar,((Ingredient)role).ToString(),role==soloRole,tile))
                {
                    soloRole=role;
                    KitchenAudio.PlayUiClick();
                }
            }
            if(connectionError!=null)GUI.Label(new Rect(32,263,690,38),connectionError,overlayText);
            if(PanelButton(new Rect(32,307,156,48),"Back"))soloSetup=false;
            if(PanelButton(new Rect(510,307,214,48),"Start match",true))
            {
                preferredRole=soloRole;
                quickSolo=true;
                State.aiCount=3;
                Connect(true);
                if(manager.IsListening)soloSetup=false;
            }
            GUI.EndGroup();
        }
        public void OpenRoom(bool host) { quickSolo=false; State.aiCount=0; if(host)Connect(true);else {joinForm=true;focusAddress=true;} }
        public void EnterPractice()
        {
            quickSolo = true;
            State.aiCount = 0;
            Connect(true);
        }
        void ReturnHome()
        {
            if(!leaving)StartCoroutine(ReloadMenu());
        }
        System.Collections.IEnumerator ReloadMenu()
        {
            leaving=true;
            Cursor.lockState=CursorLockMode.None; Cursor.visible=true;
            if(manager.IsListening)manager.Shutdown();
            while(manager.ShutdownInProgress || manager.IsListening)yield return null;
            SceneManager.sceneLoaded+=MenuLoaded;
            SceneManager.LoadSceneAsync("1");
            Destroy(gameObject);
        }
        static void MenuLoaded(Scene scene,LoadSceneMode mode)
        {
            SceneManager.sceneLoaded-=MenuLoaded;
            Bootstrap();
        }
        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
        void EnsureLobbyStyles()
        {
            if (lobbyLabel != null) return;

            lobbyFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Arial" }, 28);
            lobbyLabel = new GUIStyle(GUI.skin.label) { font = lobbyFont, fontSize = 28, wordWrap = true };
            lobbyButton = new GUIStyle(GUI.skin.button) { font = lobbyFont, fontSize = 26, fixedHeight = 52 };
            lobbyField = new GUIStyle(GUI.skin.textField) { font = lobbyFont, fontSize = 26, fixedHeight = 44 };
            creditsLabel = new GUIStyle(lobbyLabel) { fontSize = 18 };
        }
        void OnGUI()
        {
            if(leaving || Application.isBatchMode)return;
            EnsureLobbyStyles();
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            float right=Screen.width/scale-225;
            if(OverlayOpen){
                DrawOverlay(Screen.width / scale, Screen.height / scale);
                GUI.matrix=previous;return;
            }
            if (tutorial != null) { GUI.matrix=previous;return; }
            if(State.running && !MatchMenuOpen)
            {
                if(Cursor.lockState==CursorLockMode.Locked)GUI.Box(new Rect(right,16,205,42),"Esc - Settings");
                else if(PanelButton(new Rect(right,16,205,52),"Settings"))OpenOverlay();
                GUI.matrix=previous;return;
            }
            if(PanelButton(new Rect(right,16,205,52),"Quit game"))QuitGame();
            bool home = !soloSetup && !joinForm && !manager.IsListening && !State.aborted && !State.running;
            if(home && PanelButton(new Rect(20,16,78,48),"ESC"))OpenOverlay();
            if(PanelButton(new Rect(right,home?80:144,205,52),"Settings"))OpenOverlay();
            if(soloSetup){DrawSoloSetup(Screen.width/scale,Screen.height/scale);GUI.matrix=previous;return;}
            if(joinForm || manager.IsListening || State.aborted || State.running)
                if(PanelButton(new Rect(right,80,205,52),"Main menu"))ReturnHome();
            if(State.aborted || (joinForm && State.clients.Length==0)){
                GUI.Box(new Rect(20,20,680,320),GUIContent.none);
                GUILayout.BeginArea(new Rect(36,32,648,290));
                GUILayout.Label("JOIN GAME",lobbyLabel);
                if(State.aborted)GUILayout.Label(State.message,lobbyLabel);
                else if(manager.IsListening)GUILayout.Label("Connecting to "+address+" ...",lobbyLabel);
                else {
                    GUILayout.Label("Host IPv4 address",lobbyLabel);
                    GUI.SetNextControlName("HostIPv4");
                    address=GUILayout.TextField(address,32,lobbyField);
                    if(focusAddress && Event.current.type==EventType.Repaint){GUI.FocusControl("HostIPv4");focusAddress=false;}
                    if(LayoutKey("Connect",lobbyButton))Connect(false);
                    if(connectionError!=null)GUILayout.Label(connectionError,lobbyLabel);
                }
                GUILayout.EndArea();GUI.matrix=previous;return;
            }
            if(!manager.IsListening){
                if(connectionError!=null)GUI.Box(new Rect(410,740,600,44),connectionError);
                GUI.matrix=previous;return;
            }
            GUI.Box(new Rect(20,20,680,730),GUIContent.none);
            GUILayout.BeginArea(new Rect(36, 32, 648, 702));
            {
                GUILayout.Label("KITCHEN RUMBLE   /   LAN ROOM",lobbyLabel);
                if (manager.IsServer) DrawHostAddress();
                GUILayout.Label(State.message, lobbyLabel);
                DrawRoomRoster();
                int ownSlot=Array.IndexOf(State.clients,manager.LocalClientId);
                if(!State.running&&!State.aborted&&ownSlot>=0&&!State.ready[ownSlot]&&GUILayout.Button("Ready", lobbyButton)){KitchenAudio.PlayUiReady();SetReady();}
                if(manager.IsServer&&!State.aborted){
                    GUILayout.BeginHorizontal();
                    GUI.enabled=State.clients.Length+State.aiCount<4;
                    if(GUILayout.Button("+ Add AI", lobbyButton)){KitchenAudio.PlayUiClick();State.aiCount++;Publish();}
                    GUI.enabled=State.aiCount>0;
                    if(GUILayout.Button("- Remove AI", lobbyButton)){KitchenAudio.PlayUiClick();State.aiCount--;Publish();}
                    GUI.enabled=true;
                    GUILayout.EndHorizontal();
                    GUILayout.Label("Humans: "+State.clients.Length+" / 4    AI: "+State.aiCount, lobbyLabel);
                    if(State.clients.Length+State.aiCount<4)GUILayout.Label("Unused ingredient roles are non-competing practice dummies.", lobbyLabel);
                    if(GUILayout.Button("Start match now", lobbyButton))StartMatch();
                }else GUILayout.Label("Ready up, then wait for the host to start.", lobbyLabel);
                if(GUILayout.Button(creditsOpen?"Hide credits":"Credits", lobbyButton)){creditsOpen=!creditsOpen;KitchenAudio.PlayUiClick();}
                if(creditsOpen)GUILayout.Label(PvpCredits.FullText, creditsLabel);
            }
            GUILayout.EndArea();

            GUI.matrix = previous;
        }
        void DrawHostAddress()
        {
            if (string.IsNullOrEmpty(roomAddress))
            {
                GUILayout.Label("Connect to Wi-Fi or Ethernet to share your LAN IP.", lobbyLabel);
                return;
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("LAN IP: " + roomAddress, lobbyLabel);
            if (LayoutKey(Time.unscaledTime < copiedUntil ? "Copied!" : "Copy IP", lobbyButton, GUILayout.Width(150)))
            {
                GUIUtility.systemCopyBuffer = roomAddress;
                copiedUntil = Time.unscaledTime + 2f;
                KitchenAudio.PlayUiClick();
            }
            GUILayout.EndHorizontal();
        }
        void OnDestroy()
        {
            ReleasePreferences();
            if(manager!=null){manager.OnClientConnectedCallback-=Connected;manager.OnClientDisconnectCallback-=Disconnected;manager.OnServerStarted-=Register;}
            if (lobbyFont != null) Destroy(lobbyFont);
            if (lobbyView != null) Destroy(lobbyView.gameObject);
            if(Instance==this)Instance=null;
        }
    }
}
