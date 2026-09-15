using System;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace TomatoNet
{
    [DefaultExecutionOrder(100)]
    public class KitchenWorldSync : NetworkBehaviour
    {
        public struct Pose : INetworkSerializable, IEquatable<Pose>
        {
            public Vector3 Position, Scale;
            public Quaternion Rotation;
            public float Timer;
            public void NetworkSerialize<T>(BufferSerializer<T> s) where T:IReaderWriter
            { s.SerializeValue(ref Position); s.SerializeValue(ref Scale); s.SerializeValue(ref Rotation); s.SerializeValue(ref Timer); }
            public bool Equals(Pose p) => Position==p.Position && Scale==p.Scale && Rotation==p.Rotation && Timer==p.Timer;
        }
        NetworkList<Pose> poses;
        MonoBehaviour[] props;
        float nextSend;
        bool receivedWorld;
        void Awake() { poses=new NetworkList<Pose>(); }
        void Start()
        {
            props=FindObjectsOfType<MonoBehaviour>().Where(p=>p is FryingPanMover || p is ChopperKnife || p is SquashableBottle || p is OvenDoor).OrderBy(p=>p.GetType().Name+"/"+p.name).ToArray();
            Debug.Log("[World] props="+props.Length);
        }
        Transform Target(MonoBehaviour p) => p is ChopperKnife knife ? knife.NetworkTarget : p is OvenDoor door ? door.NetworkTarget : p.transform;
        void FixedUpdate()
        {
            if (!IsSpawned || props==null || !IsServer || Time.unscaledTime<nextSend) return;
            nextSend=Time.unscaledTime+.05f;
            for(int i=0;i<props.Length;i++)
            {
                var t=Target(props[i]);
                var pose=new Pose { Position=t.position,Rotation=t.rotation,Scale=t.localScale,Timer=props[i] is OvenDoor d ? d.NetworkTimer : 0 };
                if(i>=poses.Count) poses.Add(pose); else poses[i]=pose;
            }
        }
        void LateUpdate()
        {
            if(!IsSpawned || IsServer || props==null) return;
            if (!receivedWorld && poses.Count==props.Length && poses.Count>0)
            { receivedWorld=true; Debug.Log("[World] Client received all prop states="+poses.Count); }
            for(int i=0;i<Mathf.Min(props.Length,poses.Count);i++)
            {
                var t=Target(props[i]);var p=poses[i];
                t.SetPositionAndRotation(p.Position,p.Rotation);t.localScale=p.Scale;
                if(props[i] is OvenDoor d) d.NetworkTimer=p.Timer;
            }
        }
    }
}
