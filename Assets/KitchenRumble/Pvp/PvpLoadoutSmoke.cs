using System;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpSession
    {
        bool loadoutSmoke, requestedTestRole, verifiedLoadout;
        float closeTestAt;

        bool rosterSmoke, rosterRequest, rosterStart;
        float rosterFullAt;

        void RosterSmokeTick()
        {
            if (verifiedLoadout)
            {
                if (Time.realtimeSinceStartup >= closeTestAt) Application.Quit();
                return;
            }
            if (Time.realtimeSinceStartup >= smokeEnd)
            {
                Debug.LogError("[PVP] ROSTER SMOKE FAIL: timeout");
                Application.Quit(7);
                return;
            }
            if (State.clients.Length != 4 || Array.IndexOf(State.ready, false) >= 0) return;
            int own = Array.IndexOf(State.clients, manager.LocalClientId);
            if (State.running)
            {
                if ((manager.IsServer && !rosterStart) || State.roles[0] != 0 || State.roles[1] != 3)
                {
                    Debug.LogError("[PVP] ROSTER SMOKE FAIL: incorrect start or exchange");
                    Application.Quit(7);
                    return;
                }
                Debug.Log("[PVP] ROSTER SMOKE PASS client="+own+" role="+State.roles[own]);
                verifiedLoadout = true;
                closeTestAt = Time.realtimeSinceStartup + (manager.IsServer ? 1.5f : .8f);
                return;
            }
            if (rosterFullAt == 0) rosterFullAt = Time.realtimeSinceStartup;
            if (Time.realtimeSinceStartup < rosterFullAt + .7f) return;
            if (!rosterRequest && (manager.IsServer || (own == 1 && State.swapTargets[0] == State.roles[1])))
            {
                rosterRequest = true;
                RequestRole(manager.IsServer ? State.roles[1] : State.roles[0]);
            }
            if (manager.IsServer && State.roles[0] == 0 && State.roles[1] == 3)
            {
                rosterStart = true;
                StartMatch();
            }
        }

        void LoadoutSmokeTick()
        {
            if (verifiedLoadout)
            {
                if (Time.realtimeSinceStartup >= closeTestAt) Application.Quit(0);
                return;
            }
            if (Time.realtimeSinceStartup >= smokeEnd)
            {
                Debug.LogError("[PVP] LOADOUT SMOKE FAIL: timeout");
                Application.Quit(7);
                return;
            }
            if (State.clients.Length != 2) return;
            const int hostRole = (int)Ingredient.Tomato;
            const int guestRole = (int)Ingredient.Cheese;
            if (State.roles[0] != hostRole)
            {
                Debug.LogError("[PVP] LOADOUT SMOKE FAIL: host selection lost");
                Application.Quit(7);
                return;
            }
            if (!State.running)
            {
                if (manager.IsServer && PreferredWeapon != 2) ChooseWeapon(2);
                if (!manager.IsServer && !requestedTestRole)
                {
                    requestedTestRole = true;
                    RequestRole(guestRole);
                    ChooseWeapon(3);
                }
                if (manager.IsServer && State.roles[1] == guestRole && State.ready[1] && WeaponOf(State.clients[1]) == 3) StartMatch();
                return;
            }
            if (!GetComponent<PvpGame>().ExerciseLoadout(hostRole, guestRole)) return;
            Debug.Log("[PVP] LOADOUT SMOKE PASS " + (manager.IsServer ? "host" : "client"));
            verifiedLoadout = true;
            closeTestAt = Time.realtimeSinceStartup + (manager.IsServer ? 1.5f : .8f);
        }
    }

    public sealed partial class PvpGame
    {
        int loadoutStep;

        internal bool ExerciseLoadout(int hostRole, int guestRole)
        {
            if (!bound || world == null) return false;
            if (local != (net.IsServer ? hostRole : guestRole)) throw new InvalidOperationException("Unexpected local ingredient");
            if (net.IsServer)
            {
                if (loadoutStep == 0 && equippedWeapons[guestRole] == 1)
                {
                    selectedWeapon = 1;
                    loadoutStep++;
                }
                if (loadoutStep == 1 && equippedWeapons[hostRole] == 1 && equippedWeapons[guestRole] == 0)
                {
                    selectedWeapon = 0;
                    loadoutStep++;
                }
            }
            else
            {
                if (loadoutStep == 0 && equippedWeapons[hostRole] == 2 && equippedWeapons[guestRole] == 3)
                {
                    selectedWeapon = 1;
                    loadoutStep++;
                }
                if (loadoutStep == 1 && equippedWeapons[guestRole] == 1 && equippedWeapons[hostRole] == 1)
                {
                    selectedWeapon = 0;
                    loadoutStep++;
                }
            }
            return loadoutStep == 2 && equippedWeapons[hostRole] == 0 && equippedWeapons[guestRole] == 0;
        }
    }
}
