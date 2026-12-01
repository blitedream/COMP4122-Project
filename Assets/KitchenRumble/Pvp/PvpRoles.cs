using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpSession
    {
        const string RoleMessage = "pvp/choose-role";
        readonly Dictionary<ulong, int> requestedRoles = new Dictionary<ulong, int>();
        readonly Dictionary<ulong, int> assignedRoles = new Dictionary<ulong, int>();
        readonly Dictionary<ulong, ulong> swapOffers = new Dictionary<ulong, ulong>();
        int preferredRole;
        GUIStyle roleButton;

        int SwapTarget(ulong client)
        {
            return swapOffers.TryGetValue(client, out ulong target) && assignedRoles.TryGetValue(target, out int role) ? role : -1;
        }

        void ClearOffers(ulong client)
        {
            swapOffers.Remove(client);
            foreach (var sender in swapOffers.Where(entry => entry.Value == client).Select(entry => entry.Key).ToArray())
                swapOffers.Remove(sender);
        }

        void TakeRole(ulong client, int role)
        {
            ClearOffers(client);
            assignedRoles[client] = role;
            readiness[client] = client == manager.LocalClientId || autoReady;
        }

        public int RoleOf(ulong client)
        {
            int index = Array.IndexOf(State.clients, client);
            return index >= 0 && index < State.roles.Length ? State.roles[index] : -1;
        }

        void AssignRole(ulong client)
        {
            if (assignedRoles.ContainsKey(client)) return;
            int requested = client == manager.LocalClientId ? preferredRole : 0;
            if (requestedRoles.TryGetValue(client, out int fromClient))
                requested = fromClient;
            requestedRoles.Remove(client);
            if (requested >= 0 && requested < 4 && !assignedRoles.ContainsValue(requested))
            {
                assignedRoles[client] = requested;
                return;
            }
            for (int role = 0; role < 4; role++)
            {
                if (assignedRoles.ContainsValue(role)) continue;
                assignedRoles[client] = role;
                return;
            }
        }

        void ChangeRole(ulong client, int role)
        {
            if (State.running || State.aborted || role < 0 || role > 3) return;
            if (!assignedRoles.TryGetValue(client, out int ownRole)) return;
            if (role == ownRole) swapOffers.Remove(client);
            else
            {
                int index = Array.IndexOf(State.roles, role);
                if (index < 0) TakeRole(client, role);
                else
                {
                    ulong owner = State.clients[index];
                    if (swapOffers.TryGetValue(owner, out ulong requested) && requested == client)
                    {
                        TakeRole(owner, ownRole);
                        TakeRole(client, role);
                    }
                    else swapOffers[client] = owner;
                }
            }
            Publish();
        }

        void ReceiveRole(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer || !reader.TryBeginRead(1)) return;
            reader.ReadValueSafe(out byte role);
            ChangeRole(sender, role);
        }

        void DrawRoomRoster()
        {
            int botsLeft = State.aiCount;
            int localRole = RoleOf(manager.LocalClientId);
            int ownIndex = Array.IndexOf(State.clients, manager.LocalClientId);
            if (roleButton == null)
                roleButton = new GUIStyle(lobbyButton) { fontSize = 20, fixedHeight = 38 };
            for (int role = 0; role < 4; role++)
            {
                int i = Array.IndexOf(State.roles, role);
                bool own = localRole == role;
                string status, action;
                int targetRole = role;
                if (i >= 0)
                {
                    status = (own ? "You / " : "") + (State.ready[i] ? "Ready" : "Waiting");
                    bool incoming = State.swapTargets[i] == localRole;
                    bool offered = ownIndex >= 0 && State.swapTargets[ownIndex] == role;
                    action = own ? "" : incoming ? "Accept swap" : offered ? "Cancel offer" : "Offer swap";
                    if (offered && !incoming) targetRole = localRole;
                }
                else
                {
                    status = botsLeft-- > 0 ? "AI opponent" : "Open";
                    action = "Choose";
                }
                GUILayout.BeginHorizontal();
                GUILayout.Label((Ingredient)role + "  /  " + status, lobbyLabel, GUILayout.ExpandWidth(true));
                if (action.Length > 0 && LayoutKey(action, roleButton, GUILayout.Width(152)))
                {
                    KitchenAudio.PlayUiClick();
                    RequestRole(targetRole);
                }
                GUILayout.EndHorizontal();
            }
        }

        void RequestRole(int next)
        {
            if (manager.IsServer)
            {
                ChangeRole(manager.LocalClientId, next);
                return;
            }
            using (var writer = new FastBufferWriter(1, Allocator.Temp))
            {
                writer.WriteValueSafe((byte)next);
                manager.CustomMessagingManager.SendNamedMessage(RoleMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
            }
        }
    }
}
