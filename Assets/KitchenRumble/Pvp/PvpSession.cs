using System;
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
    public sealed class PvpSession : MonoBehaviour
    {
        [Serializable] public sealed class LobbyState
        {
            public ulong[] clients = new ulong[0];
            public bool[] ready = new bool[0];
            public bool running, aborted;
            public bool[] bots = new bool[4];
            public int aiCount;
            public string message = "1-4 human players. Host starts when everyone is ready.";
        }
        public static PvpSession Instance { get; private set; }
        public event Action<LobbyState> SessionChanged;
        public LobbyState State { get; private set; } = new LobbyState();
        public MatchRules Rules { get; private set; }
        public RulesConfig settings = new RulesConfig();
        NetworkManager manager;
        public NetworkManager Manager => manager;
        bool quickSolo;
        string address = "127.0.0.1";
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
            quickSolo=Array.IndexOf(args,"-pvpSolo")>=0;
            if(quickSolo)State.aiCount=3;
            autoReady=quickSolo || Array.IndexOf(args,"-pvpAiTest")>=0 || smoke || Array.IndexOf(args,"-pvpReady")>=0;
            if (PvpGame.EditorMatchRequested || PvpGame.EditorSoloRequested) { quickSolo=true; autoReady=true; State.aiCount=3; }
            if (quickSolo || Array.IndexOf(args,"-pvpHost") >= 0) Connect(true);
            if (Array.IndexOf(args,"-pvpClient") >= 0) Connect(false);
        }
        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.Approved = !State.running && !State.aborted && manager.ConnectedClientsIds.Count < 4;
            response.CreatePlayerObject = false;
            response.Reason = response.Approved ? "" : "Room full or round already started";
            response.Pending = false;
        }
        void Register()
        {
            if (handlers || manager.CustomMessagingManager == null) return;
            manager.CustomMessagingManager.RegisterNamedMessageHandler(Snapshot, ReceiveState);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(Ready, ReceiveReady);
            handlers = true;
        }
        void Connect(bool host)
        {
            if (manager.IsListening) return;
            manager.GetComponent<UnityTransport>().SetConnectionData(address.Trim(),7777,"0.0.0.0");
            bool success = host ? manager.StartHost() : manager.StartClient();
            Register();
            if (!success) State.message = "Could not start session";
        }
        void Connected(ulong id)
        {
            Register();
            if (manager.IsServer) { readiness[id] = id==manager.LocalClientId || autoReady; Publish(); }
            if (autoReady && id == manager.LocalClientId) SetReady();
            if(quickSolo && manager.IsServer && !State.running)StartMatch();
        }
        void Disconnected(ulong id)
        {
            if (manager.IsServer)
            {
                readiness.Remove(id);
                if (State.running) { State.running=false; State.aborted=true; State.message="Player disconnected. Round stopped."; }
                Publish();
            }
            else { State.running=false;State.aborted=true;State.message="Host disconnected / connection failed";SessionChanged?.Invoke(State); }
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
            State.clients=ids.ToArray();State.aiCount=Mathf.Clamp(State.aiCount,0,4-ids.Count);State.ready=new bool[ids.Count];bool all=ids.Count==4;
            for(int i=0;i<ids.Count;i++){State.ready[i]=readiness[ids[i]];all &= State.ready[i];}
            if(all&&!State.running&&!State.aborted)BeginMatch();
            SessionChanged?.Invoke(State);
            if(manager.ShutdownInProgress || manager.CustomMessagingManager==null)return;
            string json=JsonUtility.ToJson(State);
            using(var writer=new FastBufferWriter(4096,Allocator.Temp))
            {writer.WriteValueSafe(json);foreach(ulong id in ids)if(id!=manager.LocalClientId)manager.CustomMessagingManager.SendNamedMessage(Snapshot,id,writer,NetworkDelivery.ReliableSequenced);}
        }
        void BeginMatch()
        {
            bool soloTomato=quickSolo&&State.clients.Length==1;
            for(int i=0;i<4;i++)State.bots[i]=soloTomato?i!=3:i>=State.clients.Length&&i<State.clients.Length+State.aiCount;
            State.running=true;Rules=new MatchRules(settings);Rules.Start();State.message="Match started";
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
                bool show = !manager.IsListening && !State.aborted;
                if (uiEvents == null) uiEvents = FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);
                if (uiEvents != null && uiEvents.gameObject.activeSelf != show)
                {
                    if (!show) uiEvents.SetSelectedGameObject(null);
                    uiEvents.gameObject.SetActive(show);
                }
                if (lobbyView.gameObject.activeSelf != show)
                {
                    if (!show && lobbyView.address != null) lobbyView.address.DeactivateInputField();
                    lobbyView.gameObject.SetActive(show);
                }
            }
            var args=Environment.GetCommandLineArgs();
            if(manager.IsServer&&!State.running&&!State.aborted&&Array.IndexOf(args,"-pvpAiTest")>=0&&Time.realtimeSinceStartup>3){int expected=1;int at=Array.IndexOf(args,"-pvpHumans");if(at>=0&&at+1<args.Length)int.TryParse(args[at+1],out expected);if(State.clients.Length==expected){State.aiCount=4-expected;StartMatch();}}
            smokeSucceeded |= State.running;
            if(smoke && Array.IndexOf(Environment.GetCommandLineArgs(),"-pvpMatchSmoke")<0 && (Time.realtimeSinceStartup>smokeEnd || smokeSucceeded && Time.realtimeSinceStartup>12))
            {Debug.Log(smokeSucceeded?"[PVP] SESSION SMOKE PASS":"[PVP] SESSION SMOKE FAIL");Application.Quit(smokeSucceeded?0:2);}
        }
        public void SetAddress(string value) { address = value; }
        public int PlayerSlot(ulong clientId){int index=System.Array.IndexOf(State.clients,clientId);if(index<0)return -1;if(quickSolo&&State.clients!=null&&State.clients.Length==1)return 3;return index;}
        public void StartSolo() { quickSolo = true; State.aiCount = 3; Connect(true); }
        public void EnterPractice()
        {
            quickSolo = true;
            State.aiCount = 0;
            Connect(true);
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
            if(State.running || (!manager.IsListening && !State.aborted))return;
            EnsureLobbyStyles();
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            GUILayout.BeginArea(new Rect(28, 28, 620, 650));
            {
                GUILayout.Label(State.message, lobbyLabel);
                for(int i=0;i<State.clients.Length;i++)GUILayout.Label("Player "+(i+1)+" / "+(Ingredient)i+" / "+(State.ready[i]?"READY":"waiting"), lobbyLabel);
                if(!State.running&&!State.aborted&&GUILayout.Button("Ready", lobbyButton)){KitchenAudio.PlayUiReady();SetReady();}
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
        void OnDestroy()
        {
            if(manager!=null){manager.OnClientConnectedCallback-=Connected;manager.OnClientDisconnectCallback-=Disconnected;manager.OnServerStarted-=Register;}
            if (lobbyFont != null) Destroy(lobbyFont);
            if (lobbyView != null) Destroy(lobbyView.gameObject);
            if(Instance==this)Instance=null;
        }
    }
}
