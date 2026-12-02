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
            public int[] weapons = new int[0];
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
        PvpGame game;
        bool backKeyHeld;
        int backFrame = -1;
        float connectDeadline;
        readonly System.Collections.Generic.Dictionary<ulong,bool> readiness = new System.Collections.Generic.Dictionary<ulong,bool>();
        bool handlers, smoke, autoReady, smokeSucceeded; float smokeEnd;
        Font lobbyFont; PvpLobbyView lobbyView; EventSystem uiEvents; bool creditsOpen;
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
            game = gameObject.AddComponent<PvpGame>();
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
            if (response.Approved && request.Payload != null && request.Payload.Length >= 1)
            {
                requestedRoles[request.ClientNetworkId] = request.Payload[0];
                if (request.Payload.Length >= 2 && PvpWeaponCatalog.IsValid(request.Payload[1]))
                    lobbyWeapons[request.ClientNetworkId] = request.Payload[1];
            }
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
            manager.CustomMessagingManager.RegisterNamedMessageHandler(WeaponMessage, ReceiveWeapon);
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
            manager.NetworkConfig.ConnectionData = new byte[] { (byte)preferredRole, (byte)PreferredWeapon };
            connectDeadline = Time.realtimeSinceStartup + 12f;
            bool success = host ? manager.StartHost() : manager.StartClient();
            Register();
            if (!success) connectionError = "Could not start session. Check the address and port 7777.";
        }
        void Connected(ulong id)
        {
            Register();
            if (manager.IsServer)
            {
                AssignRole(id);
                if (id == manager.LocalClientId) lobbyWeapons[id] = PreferredWeapon;
                readiness[id] = id == manager.LocalClientId || autoReady;
                Publish();
            }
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
                lobbyWeapons.Remove(id);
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
            State.weapons = ids.Select(id => lobbyWeapons.TryGetValue(id, out int value) ? value : 0).ToArray();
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
            if (keyboard != null && keyboard.escapeKey.wasReleasedThisFrame) backKeyHeld = false;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) HandleBack();
            var args=Environment.GetCommandLineArgs();
            if(manager.IsServer&&!State.running&&!State.aborted&&Array.IndexOf(args,"-pvpAiTest")>=0&&Time.realtimeSinceStartup>3){int expected=1;int at=Array.IndexOf(args,"-pvpHumans");if(at>=0&&at+1<args.Length)int.TryParse(args[at+1],out expected);if(State.clients.Length==expected){State.aiCount=4-expected;StartMatch();}}
            smokeSucceeded |= State.running;
            if(smoke && Array.IndexOf(Environment.GetCommandLineArgs(),"-pvpMatchSmoke")<0 && (Time.realtimeSinceStartup>smokeEnd || smokeSucceeded && Time.realtimeSinceStartup>12))
            {Debug.Log(smokeSucceeded?"[PVP] SESSION SMOKE PASS":"[PVP] SESSION SMOKE FAIL");Application.Quit(smokeSucceeded?0:2);}
        }
        public void SetAddress(string value) { address = value; }
        void HandleBack()
        {
            if (leaving || backKeyHeld || backFrame == Time.frameCount) return;
            backKeyHeld = true;
            backFrame = Time.frameCount;
            if (OverlayOpen) { CloseOverlay(); return; }
            if (lobbyView != null && lobbyView.CreditsVisible) { lobbyView.CloseCredits(); return; }
            if (creditsOpen) { creditsOpen = false; return; }
            if (soloSetup) { soloSetup = false; connectionError = null; return; }
            bool connecting = joinForm && State.clients.Length == 0;
            if (State.aborted || connecting || (tutorial != null && tutorial.Complete) || (game != null && game.RoundOver))
            {
                ReturnHome();
                return;
            }
            OpenOverlay();
        }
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
            PrepareRoom();
            const float panelHeight=482;
            var panel=new Rect((width-RoomWidth)*.5f,(height-panelHeight)*.5f,RoomWidth,panelHeight);
            Fill(new Rect(0,0,width,height),new Color(.06f,.10f,.10f,.46f));
            GUI.BeginGroup(panel);
            PaperBox(new Rect(0,0,RoomWidth,panelHeight),RoomPaper,3);
            Fill(new Rect(0,0,RoomWidth,71),RoomInk);
            GUI.Label(new Rect(26,4,550,60),"Solo vs AI",roomTitle);
            if (RoomButton(new Rect(RoomWidth-119,17,93,37),"Back")) soloSetup=false;
            GUI.Label(new Rect(26,85,512,37),"Choose your character",roomName);
            for(int role=0;role<4;role++)
            {
                var tile=new Rect(26+role%2*256,138+role/2*111,244,100);
                bool selected=role==soloRole;
                if(GUI.Button(tile,GUIContent.none,GUIStyle.none)) {soloRole=role;KitchenAudio.PlayUiClick();}
                PaperBox(tile,selected?RoomMint:RoomPaper,selected?3:2);
                var icon=new Rect(tile.x+4,tile.y+4,90,tile.height-8);
                Fill(icon,SeatColors[role]);
                if(roomAssets.portraits[role]!=null)GUI.DrawTexture(icon,roomAssets.portraits[role],ScaleMode.ScaleToFit,true);
                GUI.Label(new Rect(tile.x+105,tile.y+8,135,tile.height-16),((Ingredient)role).ToString(),roomName);
            }
            DrawLoadout(soloRole,new Rect(568,85,306,282));
            Fill(new Rect(26,404,RoomWidth-52,2),RoomInk);
            GUI.Label(new Rect(26,420,570,43),connectionError??"Solo against three AI opponents",roomSmall);
            if(RoomButton(new Rect(RoomWidth-228,418,202,48),"Start match",true))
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
        void OnGUI()
        {
            if(leaving || Application.isBatchMode)return;
            var key = Event.current;
            if (key.keyCode == KeyCode.Escape && (key.type == EventType.KeyDown || key.type == EventType.KeyUp))
            {
                if (key.type == EventType.KeyDown) HandleBack(); else backKeyHeld = false;
                key.Use();
                return;
            }
            if (lobbyView != null && lobbyView.CreditsVisible) return;
            if (lobbyFont == null) lobbyFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Arial" }, 28);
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
            if (soloSetup || joinForm || manager.IsListening || State.aborted)
            {
                float roomScale = Mathf.Min(Screen.width / 952f, Screen.height / 634f, Mathf.Max(1f, Screen.height / 1000f));
                GUI.matrix = Matrix4x4.Scale(new Vector3(roomScale, roomScale, 1));
                if(soloSetup) DrawSoloSetup(Screen.width/roomScale,Screen.height/roomScale);
                else DrawRoomPage(Screen.width / roomScale, Screen.height / roomScale);
                GUI.matrix = previous;
                return;
            }
            if(PanelButton(new Rect(right,16,205,52),"Quit game"))QuitGame();
            if(PanelButton(new Rect(20,16,78,48),"ESC"))OpenOverlay();
            if(PanelButton(new Rect(right,80,205,52),"Settings"))OpenOverlay();
            if(connectionError!=null)GUI.Box(new Rect(410,740,600,44),connectionError);
            GUI.matrix = previous;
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
