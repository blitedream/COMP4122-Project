using System;
using Unity.Netcode;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpSession
    {
        const float RoomWidth = 900;
        static readonly Color RoomInk = new Color32(37, 57, 49, 255);
        static readonly Color RoomPaper = new Color32(255, 243, 215, 255);
        static readonly Color RoomMuted = new Color32(83, 96, 81, 255);
        static readonly Color RoomMint = new Color32(201, 230, 196, 255);
        static readonly Color RoomGold = new Color32(255, 191, 77, 255);
        static readonly Color[] SeatColors = {
            new Color32(239,205,151,255),new Color32(215,184,163,255),
            new Color32(255,221,119,255),new Color32(245,180,157,255)
        };
        GUIStyle roomTitle, roomName, roomBody, roomSmall, roomKey, roomField;
        PvpAssets roomAssets;
        PvpLoadoutPreview loadoutPreview;

        Coroutine startFlourish;

        void ConfirmStart(bool solo)
        {
            if (startFlourish == null)
                startFlourish = StartCoroutine(StartAfterFlourish(solo));
        }

        System.Collections.IEnumerator StartAfterFlourish(bool solo)
        {
            loadoutPreview?.Celebrate();
            yield return new WaitForSecondsRealtime(.57f);
            startFlourish = null;
            if (leaving || OverlayOpen || State.aborted || State.running) yield break;
            if (!solo) { StartMatch(); yield break; }
            if (!soloSetup || manager.IsListening) yield break;
            preferredRole = soloRole;
            quickSolo = true;
            State.aiCount = 3;
            Connect(true);
            if (manager.IsListening) soloSetup = false;
        }

        void PrepareRoom()
        {
            if (roomTitle != null) return;
            roomAssets = Resources.Load<PvpAssets>("PvpAssets");
            var heading = Resources.Load<Font>("LilitaOne-Regular") ?? lobbyFont;
            roomTitle = RoomType(heading, 45, RoomPaper);
            roomName = RoomType(heading, 26, RoomInk);
            roomBody = RoomType(lobbyFont, 20, RoomInk);
            roomSmall = RoomType(lobbyFont, 17, RoomMuted);
            roomKey = RoomType(heading, 20, RoomInk);
            roomKey.alignment = TextAnchor.MiddleCenter;
            roomField = new GUIStyle(GUI.skin.textField) { font = lobbyFont, fontSize = 26, alignment = TextAnchor.MiddleLeft };
        }

        static GUIStyle RoomType(Font font, int size, Color color)
        {
            var style = new GUIStyle {font = font, fontSize = size, alignment = TextAnchor.MiddleLeft, wordWrap = false};
            style.normal.textColor = color;
            return style;
        }

        static void PaperBox(Rect area, Color color, float line = 2)
        {
            Fill(area, RoomInk);
            Fill(new Rect(area.x + line, area.y + line, area.width - line * 2, area.height - line * 2), color);
        }

        bool RoomButton(Rect area, string label, bool primary = false, bool enabled = true, Rect? hitArea = null)
        {
            enabled &= startFlourish == null;
            Rect hit = hitArea ?? area;
            bool over = enabled && hit.Contains(Event.current.mousePosition);
            // Draw a keycap to match the game's Esc key. Use the same hit box for artwork and text.
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && enabled;
            bool pressed = GUI.Button(hit, GUIContent.none, GUIStyle.none);
            GUI.enabled = wasEnabled;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool down = over && GUIUtility.hotControl != 0 && mouse != null && mouse.leftButton.isPressed;
            Fill(area, RoomInk);
            var face = new Rect(area.x+2, area.y+(down?4:2), area.width-4, area.height-(down?6:7));
            Fill(face, !enabled ? new Color32(206,204,185,255) : over ? new Color32(255,218,133,255) : primary ? RoomGold : RoomPaper);
            GUI.Label(face, label, roomKey);
            if (pressed) KitchenAudio.PlayUiClick();
            return pressed;
        }

        void DrawRoomPage(float width, float height)
        {
            PrepareRoom();
            bool joining = State.aborted || (joinForm && State.clients.Length == 0);
            float panelHeight = joining ? 302 : creditsOpen ? 478 : 566;
            float panelWidth = joining ? 680 : RoomWidth;
            var panel = new Rect(Mathf.Round((width-panelWidth)*.5f), Mathf.Round((height-panelHeight)*.5f), panelWidth, panelHeight);
            Fill(new Rect(0,0,width,height), new Color(.06f,.10f,.10f,.46f));
            Fill(new Rect(panel.x+6,panel.y+8,panel.width,panel.height),new Color(.04f,.07f,.05f,.45f));
            GUI.BeginGroup(panel);
            PaperBox(new Rect(0,0,panelWidth,panelHeight), RoomPaper, 3);
            Fill(new Rect(0,0,panelWidth,71), RoomInk);
            string heading = joining ? (State.aborted ? "Connection closed" : "Join a kitchen") : creditsOpen ? "Credits" : "Kitchen lobby";
            GUI.Label(new Rect(25,4,panelWidth-255,59), heading, roomTitle);
            if (joining)
            {
                if (RoomButton(new Rect(panelWidth-112,17,87,37),"Back")) ReturnHome();
                DrawJoinPanel(panelWidth);
            }
            else if (creditsOpen)
            {
                if (RoomButton(new Rect(panelWidth-120,17,95,37),"Close")) creditsOpen = false;
                GUI.Label(new Rect(29,91,panelWidth-58,355),PvpCredits.FullText,roomBody);
            }
            else
            {
                if (RoomButton(new Rect(panelWidth-239,17,96,37),"Settings")) OpenOverlay();
                if (RoomButton(new Rect(panelWidth-134,17,108,37),"Leave room")) ReturnHome();
                DrawCrew();
            }
            GUI.EndGroup();
        }

        void DrawJoinPanel(float width)
        {
            if (State.aborted || manager.IsListening)
            {
                var copy = new Rect(28,94,width-56,110);
                bool wrap = roomBody.wordWrap;
                roomBody.wordWrap = true;
                GUI.Label(copy,State.aborted ? State.message : "Connecting to " + address + "…",roomBody);
                roomBody.wordWrap = wrap;
                return;
            }
            GUI.Label(new Rect(28,87,410,38),"Host IPv4 address",roomName);
            GUI.SetNextControlName("HostIPv4");
            address = GUI.TextField(new Rect(28,134,width-216,54),address,32,roomField);
            if (focusAddress && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl("HostIPv4");
                focusAddress = false;
            }
            bool connect = RoomButton(new Rect(width-174,134,146,54),"Connect",true,!string.IsNullOrWhiteSpace(address));
            var input = Event.current;
            if (input.type == EventType.KeyDown && (input.keyCode == KeyCode.Return || input.keyCode == KeyCode.KeypadEnter)
                && GUI.GetNameOfFocusedControl() == "HostIPv4" && !string.IsNullOrWhiteSpace(address))
            {
                input.Use();
                connect = true;
            }
            if (connect) Connect(false);
            roomSmall.wordWrap = true;
            GUI.Label(new Rect(28,201,width-56,67),connectionError ?? "Ask the host to copy the IP from their kitchen lobby.",roomSmall);
            roomSmall.wordWrap = false;
        }

        void DrawCrew()
        {
            bool host = manager.IsServer;
            GUI.Label(new Rect(26,80,154,43),host ? "Your room IP" : "Host address",roomName);
            string shownAddress = host ? roomAddress : address;
            GUI.Label(new Rect(187,80,395,43),string.IsNullOrEmpty(shownAddress) ? "Waiting for network…" : shownAddress,roomBody);
            if (RoomButton(new Rect(RoomWidth-162,83,136,38),Time.unscaledTime < copiedUntil ? "Copied!" : "Copy IP",false,!string.IsNullOrEmpty(shownAddress)))
            {
                GUIUtility.systemCopyBuffer = shownAddress;
                copiedUntil = Time.unscaledTime + 2f;
            }
            Fill(new Rect(26,132,RoomWidth-52,2), RoomInk);
            GUI.Label(new Rect(26,138,198,37),"Kitchen crew",roomName);
            GUI.Label(new Rect(221,138,335,37),State.clients.Length+" human   /   "+State.aiCount+" AI",roomSmall);
            int localRole = RoleOf(manager.LocalClientId);
            int ownIndex = Array.IndexOf(State.clients,manager.LocalClientId);
            int bots = State.aiCount;
            for (int role=0;role<4;role++)
            {
                int seat = Array.IndexOf(State.roles,role);
                bool ai = seat < 0 && bots > 0;
                if (ai) bots--;
                DrawSeat(new Rect(26,185+role*58,515,53),role,seat,ai,localRole,ownIndex);
            }
            DrawLoadout(Mathf.Clamp(localRole,0,3), new Rect(568,138,306,284));
            if (host)
            {
                GUI.Label(new Rect(26,428,172,38),"AI opponents",roomName);
                if (RoomButton(new Rect(200,428,107,38),"+ Add AI",false,State.aiCount+State.clients.Length<4))
                { State.aiCount++; Publish(); }
                if (RoomButton(new Rect(317,428,126,38),"Remove AI",false,State.aiCount>0))
                { State.aiCount--; Publish(); }
            }
            else GUI.Label(new Rect(26,426,816,38),"Choose an open seat or offer another player a swap.",roomSmall);

            Fill(new Rect(26,487,RoomWidth-52,2), RoomInk);
            if (RoomButton(new Rect(26,507,92,40),"Credits")) creditsOpen=true;
            if (host)
            {
                bool ready = State.clients.Length > 0 && State.ready.Length == State.clients.Length && Array.TrueForAll(State.ready,r => r);
                GUI.Label(new Rect(136,501,465,50),ready ? "Everyone is ready." : "Waiting for players to ready up.",roomSmall);
                if (RoomButton(new Rect(RoomWidth-228,500,202,52),"Start match",true,ready)) ConfirmStart(false);
            }
            else
            {
                bool ready = ownIndex >= 0 && State.ready[ownIndex];
                GUI.Label(new Rect(136,501,465,50),ready ? "Waiting for the host to start." : "Ready up when you have your seat.",roomSmall);
                if (RoomButton(new Rect(RoomWidth-228,500,202,52),ready ? "Ready" : "Ready up",true,ownIndex>=0 && !ready))
                { loadoutPreview?.Celebrate(); KitchenAudio.PlayUiReady(); SetReady(); }
            }
        }

        void DrawLoadout(int role, Rect area)
        {
            GUI.Label(new Rect(area.x,area.y,area.width,37),"Your loadout",roomName);
            var frame=new Rect(area.x,area.y+47,area.width,194);
            PaperBox(frame, RoomPaper);
            if (Event.current.type==EventType.Repaint)
            {
                if (loadoutPreview == null) loadoutPreview=gameObject.AddComponent<PvpLoadoutPreview>();
                var preview=loadoutPreview.Show(role,PreferredWeapon);
                if (preview != null) GUI.DrawTexture(new Rect(frame.x+2,frame.y+2,frame.width-4,frame.height-4),preview,ScaleMode.StretchToFill,false);
            }
            var y=frame.yMax+10;
            if (RoomButton(new Rect(area.x,y,43,44),"<"))
                ChooseWeapon((PreferredWeapon+PvpWeaponCatalog.Count-1)%PvpWeaponCatalog.Count);
            var nameRect=new Rect(area.x+46,y,area.width-92,44);
            GUI.Label(nameRect,PvpWeaponCatalog.Name(PreferredWeapon),roomKey);
            if (RoomButton(new Rect(area.xMax-43,y,43,44),">"))
                ChooseWeapon((PreferredWeapon+1)%PvpWeaponCatalog.Count);
        }

        void DrawSeat(Rect card, int role, int seat, bool ai, int localRole, int ownIndex)
        {
            bool own = role == localRole;
            PaperBox(card,own ? RoomMint : new Color32(255,250,232,255),own ? 3 : 2);
            var portrait = new Rect(card.x+3,card.y+3,52,card.height-6);
            Fill(portrait, SeatColors[role]);
            var icon = roomAssets != null && roomAssets.portraits != null && roomAssets.portraits.Length > role ? roomAssets.portraits[role] : null;
            if (icon != null) GUI.DrawTexture(portrait,icon,ScaleMode.ScaleToFit,true);
            GUI.Label(new Rect(card.x+65,card.y,118,card.height),((Ingredient)role).ToString(),roomName);
            string status = seat < 0 ? (ai ? "AI opponent" : "Open seat") : (own ? "You" : State.clients[seat] == NetworkManager.ServerClientId ? "Host" : "Player")
                + (State.ready[seat] ? " · Ready" : " · Waiting");
            if (seat < 0)
                GUI.Label(new Rect(card.x+187,card.y,175,card.height),status,roomSmall);
            else
            {
                GUI.Label(new Rect(card.x+187,card.y+3,175,22),status,roomSmall);
                GUI.Label(new Rect(card.x+187,card.y+26,175,23),PvpWeaponCatalog.Name(WeaponOf(State.clients[seat])),roomSmall);
            }
            if (own || ownIndex < 0) return;
            bool incoming = seat >= 0 && State.swapTargets[seat] == localRole;
            bool offered = seat >= 0 && State.swapTargets[ownIndex] == role;
            string action = seat < 0 ? "Choose" : incoming ? "Accept swap" : offered ? "Cancel offer" : "Offer swap";
            if (RoomButton(new Rect(card.xMax-133,card.y+8,122,37),action,incoming,true,card))
                RequestRole(offered && !incoming ? localRole : role);
        }
    }
}
