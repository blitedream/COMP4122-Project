using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TomatoNet
{
    public class KitchenSession : MonoBehaviour
    {
        public static KitchenSession Instance;
        public static bool Smoke;
        public static bool Simulate => Instance == null || (Instance.manager != null && Instance.manager.IsServer);
        public Vector3 spawnOrigin;
        public float spawnSpacing = 5;
        NetworkManager manager;
        string address = "127.0.0.1", status = "Choose Host or Client (4 players max)";
        readonly Dictionary<ulong,int> slots = new Dictionary<ulong,int>();
        public int SlotFor(ulong id) => slots.TryGetValue(id,out int slot) ? slot : 0;
        void Awake() { Instance=this; Application.runInBackground=true; QualitySettings.vSyncCount=0; Application.targetFrameRate=60; }
        void Start()
        {
            manager=GetComponent<NetworkManager>();
            manager.ConnectionApprovalCallback = Approve;
            manager.OnClientConnectedCallback += id => { status="Connected"; Debug.Log($"[Session] Connected {id}, players={manager.ConnectedClientsIds.Count}"); };
            manager.OnClientDisconnectCallback += id => { slots.Remove(id); status="Disconnected: " + manager.DisconnectReason; Debug.Log("[Session] Disconnected " + id + " " + manager.DisconnectReason); };
            var args=Environment.GetCommandLineArgs();
            Smoke=Array.IndexOf(args,"-smoke")>=0;
            if (Array.IndexOf(args,"-host")>=0) Connect(true);
            else if (Array.IndexOf(args,"-client")>=0) Connect(false);
        }
        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            int slot=0; while (slots.ContainsValue(slot)) slot++;
            response.Approved=slot<4;
            response.CreatePlayerObject=response.Approved;
            response.Pending=false;
            if (!response.Approved) { response.Reason="Room full (4 tomatoes maximum)"; Debug.Log("[Session] Rejected fifth player"); return; }
            slots[request.ClientNetworkId]=slot;
            response.Position=spawnOrigin+new Vector3(slot%2,0,slot/2)*spawnSpacing;
            response.Rotation=Quaternion.identity;
        }
        void Connect(bool host)
        {
            manager.GetComponent<UnityTransport>().SetConnectionData(address.Trim(),7777,"0.0.0.0");
            status="Connecting...";
            if (!(host ? manager.StartHost() : manager.StartClient())) status="Start failed (check port 7777)";
        }
        void OnGUI()
        {
            if (manager==null) return;
            // Scale down in small Game views, but never enlarge the HUD on big screens.
            float scale=Mathf.Clamp(Mathf.Min(Screen.width/960f,Screen.height/540f),.65f,1f);
            var previousMatrix=GUI.matrix;
            GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,Vector3.one*scale);
            try
            {
                bool inSession=manager.IsListening || manager.ShutdownInProgress;
                bool compact=inSession && manager.IsConnectedClient && Cursor.lockState==CursorLockMode.Locked;
                float width=Mathf.Min(compact ? 230 : 270,Screen.width/scale-16);
                var label=new GUIStyle(GUI.skin.label) { fontSize=12, wordWrap=true };
                GUILayout.BeginArea(new Rect(8,8,width,compact ? 28 : 198),GUI.skin.box);
                if (compact)
                {
                    GUILayout.Label($"{(manager.IsHost ? "Host" : "Client")}  |  {manager.ConnectedClientsIds.Count}/4  |  Esc: menu",label);
                }
                else
                {
                    GUILayout.Label("TOMATO KITCHEN",label);
                    GUILayout.Label(status,label);
                    if (!inSession)
                    {
                        GUILayout.Label("Host IP (local: 127.0.0.1)",label);
                        address=GUILayout.TextField(address);
                        if (GUILayout.Button("Start Host",GUILayout.Height(25))) Connect(true);
                        if (GUILayout.Button("Start Client",GUILayout.Height(25))) Connect(false);
                    }
                    else
                    {
                        GUILayout.Label($"Tomatoes: {manager.ConnectedClientsIds.Count}/4",label);
                        GUILayout.Label("WASD: move | Space: jump",label);
                        GUILayout.Label("Mouse: orbit | Wheel: zoom",label);
                        GUILayout.Label("Right click: close menu / resume",label);
                        if (GUILayout.Button("Disconnect",GUILayout.Height(25)))
                        { manager.Shutdown(); Cursor.lockState=CursorLockMode.None; Cursor.visible=true; Invoke(nameof(Reload),.5f); }
                    }
                }
                GUILayout.EndArea();
            }
            finally { GUI.matrix=previousMatrix; }
        }
        async void Reload()
        {
            string scene=SceneManager.GetActiveScene().name;
            Destroy(manager.gameObject);
            await System.Threading.Tasks.Task.Delay(100);
            if (Application.isPlaying) SceneManager.LoadScene(scene);
        }
        void OnDestroy() { if (Instance==this) Instance=null; }
    }
}
