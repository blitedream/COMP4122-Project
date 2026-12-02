using System;
using Unity.Netcode;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpSession
    {
        const float RoomWidth = 812;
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
            float panelHeight = joining ? 302 : creditsOpen ? 478 : 516;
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
            if (RoomButton(new Rect(650,83,136,38),Time.unscaledTime < copiedUntil ? "Copied!" : "Copy IP",false,!string.IsNullOrEmpty(shownAddress)))
            {
                GUIUtility.systemCopyBuffer = shownAddress;
                copiedUntil = Time.unscaledTime + 2f;
            }
            Fill(new Rect(26,132,760,2), RoomInk);
            GUI.Label(new Rect(26,138,198,37),"Kitchen crew",roomName);
            GUI.Label(new Rect(224,138,500,37),State.clients.Length+" human   /   "+State.aiCount+" AI",roomSmall);
            int localRole = RoleOf(manager.LocalClientId);
            int ownIndex = Array.IndexOf(State.clients,manager.LocalClientId);
            int bots = State.aiCount;
            for (int role=0;role<4;role++)
            {
                int seat = Array.IndexOf(State.roles,role);
                bool ai = seat < 0 && bots > 0;
                if (ai) bots--;
                DrawSeat(new Rect(26+(role%2)*385,179+(role/2)*92,375,83),role,seat,ai,localRole,ownIndex);
            }
            if (host)
            {
                GUI.Label(new Rect(26,365,192,38),"AI opponents",roomName);
                if (RoomButton(new Rect(212,366,107,38),"+ Add AI",false,State.aiCount+State.clients.Length<4))
                { State.aiCount++; Publish(); }
                if (RoomButton(new Rect(328,366,126,38),"Remove AI",false,State.aiCount>0))
                { State.aiCount--; Publish(); }
            }
            else GUI.Label(new Rect(26,365,760,38),"Choose an open seat or offer another player a swap.",roomSmall);

            Fill(new Rect(26,418,760,2), RoomInk);
            if (RoomButton(new Rect(26,446,92,40),"Credits")) creditsOpen=true;
            if (host)
            {
                bool ready = State.clients.Length > 0 && State.ready.Length == State.clients.Length && Array.TrueForAll(State.ready,r => r);
                GUI.Label(new Rect(136,439,434,55),ready ? "Everyone is ready." : "Waiting for players to ready up.",roomSmall);
                if (RoomButton(new Rect(584,434,202,59),"Start match",true,ready)) StartMatch();
            }
            else
            {
                bool ready = ownIndex >= 0 && State.ready[ownIndex];
                GUI.Label(new Rect(136,439,434,55),ready ? "Waiting for the host to start." : "Ready up when you have your seat.",roomSmall);
                if (RoomButton(new Rect(584,434,202,59),ready ? "Ready" : "Ready up",true,ownIndex>=0 && !ready))
                { KitchenAudio.PlayUiReady(); SetReady(); }
            }
        }

        void DrawSeat(Rect card, int role, int seat, bool ai, int localRole, int ownIndex)
        {
            bool own = role == localRole;
            PaperBox(card,own ? RoomMint : new Color32(255,250,232,255),own ? 3 : 2);
            var portrait = new Rect(card.x+3,card.y+3,75,card.height-6);
            Fill(portrait, SeatColors[role]);
            var icon = roomAssets != null && roomAssets.portraits != null && roomAssets.portraits.Length > role ? roomAssets.portraits[role] : null;
            if (icon != null) GUI.DrawTexture(portrait,icon,ScaleMode.ScaleToFit,true);
            GUI.Label(new Rect(card.x+87,card.y+8,150,31),((Ingredient)role).ToString(),roomName);
            string status = seat < 0 ? (ai ? "AI opponent" : "Open seat") : (own ? "You" : State.clients[seat] == NetworkManager.ServerClientId ? "Host" : "Player")
                + (State.ready[seat] ? " · Ready" : " · Waiting");
            GUI.Label(new Rect(card.x+87,card.y+44,180,26),status,roomSmall);
            if (own || ownIndex < 0) return;
            bool incoming = seat >= 0 && State.swapTargets[seat] == localRole;
            bool offered = seat >= 0 && State.swapTargets[ownIndex] == role;
            string action = seat < 0 ? "Choose" : incoming ? "Accept swap" : offered ? "Cancel offer" : "Offer swap";
            if (RoomButton(new Rect(card.xMax-128,card.y+22,117,40),action,incoming,true,card))
                RequestRole(offered && !incoming ? localRole : role);
        }
    }
}
