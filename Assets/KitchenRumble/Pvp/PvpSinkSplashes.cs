using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        const string SinkSplashMessage = "pvp/sink-splash";
        [Serializable] struct SinkSplashState { public Vector3 position; public bool player; }
        HashSet<int> wetLastFrame = new HashSet<int>(), wetThisFrame = new HashSet<int>();

        void TickSinkEntries()
        {
            if (world == null || world.over || sink == null) return;
            wetThisFrame.Clear();
            for (int i = 0; i < motors.Length; i++)
            {
                if (motors[i] == null || Binned(i)) continue;
                var body = motors[i].GetComponent<BoxCollider>();
                if (!body.enabled) continue;
                Vector3 point = body.bounds.center;
                point.y = body.bounds.min.y;
                // Inside the basin the authored hover gap would leave the actor above the water.
                bool aboveWater = sink.AboveWater(point, out float level) && !sink.Frozen;
                motors[i].SinkFloatLevel = aboveWater ? level - .06f - (point.y-motors[i].transform.position.y) : float.NaN;
                if (net.IsServer) CheckSinkEntry(~i, point, true);
            }
            if (!net.IsServer) return;
            foreach (var pair in foodObjects)
            {
                if (!session.Rules.Foods.TryGetValue(pair.Key, out var food) ||
                    (food.location != Location.Ground && food.location != Location.Hand && food.location != Location.Sink)) continue;
                // Ground food uses a common 0.16m sphere, also when its art changes during cooking.
                CheckSinkEntry(pair.Key, pair.Value.transform.position + Vector3.down * .16f, false);
            }
            var temp = wetLastFrame; wetLastFrame = wetThisFrame; wetThisFrame = temp;
        }

        void CheckSinkEntry(int id, Vector3 bottom, bool player)
        {
            bool before = wetLastFrame.Contains(id);
            if (!sink.InWater(bottom, before, out Vector3 impact)) return;
            wetThisFrame.Add(id);
            if (before || sink.Frozen) return;
            var splash = new SinkSplashState { position = impact, player = player };
            if (!Application.isBatchMode) sink.Splash(impact, player);
            foreach (var client in session.State.clients)
                if (client != net.LocalClientId) Send(SinkSplashMessage, client, splash);
        }

        void ReceiveSinkSplash(ulong from, FastBufferReader reader)
        {
            if (net.IsServer || from != NetworkManager.ServerClientId || !bound || !session.State.running || sink == null) return;
            reader.ReadValueSafe(out string json);
            var splash = JsonUtility.FromJson<SinkSplashState>(json);
            if (!Application.isBatchMode) sink.Splash(splash.position, splash.player);
        }
    }
}
