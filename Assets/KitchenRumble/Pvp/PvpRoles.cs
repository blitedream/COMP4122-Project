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
        const string WeaponMessage = "pvp/choose-weapon";
        readonly Dictionary<ulong, int> lobbyWeapons = new Dictionary<ulong, int>();
        public int PreferredWeapon { get; private set; }

        public int WeaponOf(ulong client)
        {
            int seat = Array.IndexOf(State.clients, client);
            return seat >= 0 && State.weapons != null && seat < State.weapons.Length && PvpWeaponCatalog.IsValid(State.weapons[seat])
                ? State.weapons[seat] : 0;
        }

        public void ChooseWeapon(int weapon)
        {
            if (State.running || State.aborted || !PvpWeaponCatalog.IsValid(weapon)) return;
            PreferredWeapon = weapon;
            if (!manager.IsListening) return;
            if (manager.IsServer) { SetLobbyWeapon(manager.LocalClientId, weapon); return; }
            using (var writer = new FastBufferWriter(1, Allocator.Temp))
            {
                writer.WriteValueSafe((byte)weapon);
                manager.CustomMessagingManager.SendNamedMessage(WeaponMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
            }
        }

        void ReceiveWeapon(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer || !reader.TryBeginRead(1)) return;
            reader.ReadValueSafe(out byte weapon);
            SetLobbyWeapon(sender, weapon);
        }

        void SetLobbyWeapon(ulong client, int weapon)
        {
            if (State.running || State.aborted || !readiness.ContainsKey(client) || !PvpWeaponCatalog.IsValid(weapon) || WeaponOf(client) == weapon) return;
            lobbyWeapons[client] = weapon;
            readiness[client] = client == manager.LocalClientId || autoReady;
            Publish();
        }
        readonly Dictionary<ulong, int> requestedRoles = new Dictionary<ulong, int>();
        readonly Dictionary<ulong, int> assignedRoles = new Dictionary<ulong, int>();
        readonly Dictionary<ulong, ulong> swapOffers = new Dictionary<ulong, ulong>();
        int preferredRole;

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
