using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace KitchenRumble.Pvp
{
    // Local prompts inside a real match. Two slots stay put: finishing one fills that slot
    // with the next of Move, Jump, Dash, Swing, then the contextual E. A white floor line
    // runs along the kitchen meshes to the station, then to this player's plate.
    public sealed partial class PvpGame
    {
        sealed class GuideSlot
        {
            public RectTransform root;
            public string sig = "";
            public readonly List<RawImage> icons = new List<RawImage>();
            public readonly List<string> keys = new List<string>();
            public Text caption;
        }

        const float GuideIconHeight = 36f;
        const float GuideExitSeconds = 0.22f;
        const float GuideLift = 0.06f;
        static readonly int[] GuideDx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] GuideDz = { 0, 0, 1, -1, 1, -1, 1, -1 };
        const int StepMove = 0, StepJump = 1, StepDash = 2, StepSwing = 3, StepAct = 4;
        static readonly Color GuideLineColor = Color.white;

        bool guideFinished, guideArmed, guideBaselined, guideMove, guideJump, guideDash, guideSwing, guideIconWarned;
        bool guideW, guideA, guideS, guideD;
        bool guideWantLine, guideFloorReady, guideStationsChecked;
        long guideDashAt, guideJumpAt;
        float guideSwingAt, guidePathAt, guideCell = 0.5f, guideOriginX, guideOriginZ, guideFloorY;
        int guideBurgers, guideNx, guideNz, guideN0, guideN1, guideHeapN, guideFloorTries;
        Vector3 guideWantTarget, guidePathGoal;
        GameObject guideCanvas;
        RectTransform guideRow;
        GuideSlot[] guideSlots;
        LineRenderer guideLine;
        bool[] guidePlate = new bool[4];
        bool[] guideStationOk;
        readonly string[] guideKey0 = new string[4];
        readonly string[] guideKey1 = new string[4];
        readonly bool[] guideDown0 = new bool[4];
        readonly bool[] guideDown1 = new bool[4];
        string guideCap0 = "", guideCap1 = "", guideActCaption = "";
        int guideHold0 = -1, guideHold1 = -1;
        Transform guideOven, guideFaucet;
        bool guideOvenLooked, guideFaucetLooked;
        Texture2D guideDashTex;
        float guideExit0, guideExit1;
        bool guideActWantsLine;
        readonly Dictionary<string, Texture2D> guideIconCache = new Dictionary<string, Texture2D>();
        readonly List<Vector3> guidePoints = new List<Vector3>(64);
        readonly List<int> guideStack = new List<int>(64);
        readonly RaycastHit[] guideRayHits = new RaycastHit[24];
        bool[] guideGrounded, guideStaticOpen, guideOpen, guideClosed;
        float[] guideGround, guideG, guideHeapF;
        int[] guideCame, guideHeapCell;

        void TickMatchGuide()
        {
            if (Application.isBatchMode || matchSmoke || audioSmoke || guideFinished) return;
            if (!bound || session == null || !session.State.running || local < 0) { HideGuide(); return; }
            if (motors[local] == null) { HideGuide(); return; }
            if (intro)
            {
                HideGuide();
                var motor = motors[local];
                guideDashAt = motor.DashSerial;
                guideJumpAt = motor.JumpSerial;
                guideSwingAt = GuideKnifeDegrees();
                guideBaselined = true;
                return;
            }
            var me = GuidePlayer();
            if (me == null || world == null) { HideGuide(); return; }
            if (!guideArmed) ArmGuide(me);
            if (GuidePlated(me)) { guideFinished = true; HideGuide(); return; }
            if (session.MatchMenuOpen || session.State.aborted || world.over || world.winner >= 0) { HideGuide(); return; }
            ReadGuideInput();
            BuildGuideTips(me);
            if (guideHold0 < 0 && guideHold1 < 0) { HideGuide(); return; }
            PresentGuide();
            if (guideWantLine) ShowGuideLine(guideWantTarget);
            else if (guideLine != null) guideLine.enabled = false;
        }

        void ArmGuide(PlayerState me)
        {
            guideArmed = true;
            if (!guideBaselined && motors[local] != null)
            {
                guideDashAt = motors[local].DashSerial;
                guideJumpAt = motors[local].JumpSerial;
                guideSwingAt = GuideKnifeDegrees();
            }
            guideBurgers = me.burgers;
            for (int i = 0; i < guidePlate.Length; i++)
                guidePlate[i] = me.plate != null && i < me.plate.Length && me.plate[i];
        }

        bool GuidePlated(PlayerState me)
        {
            if (me.burgers > guideBurgers) return true;
            if (me.plate == null) return false;
            int n = Mathf.Min(guidePlate.Length, me.plate.Length);
            for (int i = 0; i < n; i++)
                if (me.plate[i] && !guidePlate[i]) return true;
            return false;
        }

        void ReadGuideInput()
        {
            var keys = Keyboard.current;
            var motor = motors[local];
            if (keys != null && !guideMove)
            {
                if (keys.wKey.isPressed) guideW = true;
                if (keys.aKey.isPressed) guideA = true;
                if (keys.sKey.isPressed) guideS = true;
                if (keys.dKey.isPressed) guideD = true;
                guideMove = guideW && guideA && guideS && guideD;
            }
            if (keys != null && !guideJump && keys.spaceKey.wasPressedThisFrame)
                guideJump = true;
            if (motor != null && motor.JumpSerial > guideJumpAt) guideJump = true;
            if (motor != null && motor.DashSerial > guideDashAt) guideDash = true;
            if (!guideSwing && GuideKnifeDegrees() >= guideSwingAt + 360f) guideSwing = true;
        }

        float GuideKnifeDegrees()
        {
            if (net != null && net.IsServer && knives[local] != null) return knives[local].TotalDegrees;
            if (world != null && world.actors != null && local >= 0 && local < world.actors.Length) return world.actors[local].knife;
            return 0f;
        }

        PlayerState GuidePlayer()
        {
            if (net != null && net.IsServer && session.Rules != null && session.Rules.Players != null && local < session.Rules.Players.Length)
                return session.Rules.Players[local];
            if (world != null && world.players != null && local >= 0 && local < world.players.Length)
                return world.players[local];
            return null;
        }

        void BuildGuideTips(PlayerState me)
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            bool act = DescribeGuideAct(me);
            FinishGuideExit(0);
            FinishGuideExit(1);
            BeginGuideExit(0, act);
            BeginGuideExit(1, act);
            if (guideHold0 < 0) guideHold0 = NextGuideStep(act, guideHold1);
            if (guideHold1 < 0) guideHold1 = NextGuideStep(act, guideHold0);
            guideWantLine = guideActWantsLine && (guideHold0 == StepAct || guideHold1 == StepAct);
            if (guideHold0 >= 0) ShowGuideStep(0, guideHold0, keys, mouse);
            if (guideHold1 >= 0) ShowGuideStep(1, guideHold1, keys, mouse);
        }

        void BeginGuideExit(int slot, bool act)
        {
            int hold = slot == 0 ? guideHold0 : guideHold1;
            float until = slot == 0 ? guideExit0 : guideExit1;
            if (hold < 0 || until > Time.unscaledTime || GuideStepOpen(hold, act)) return;
            float end = Time.unscaledTime + GuideExitSeconds;
            if (slot == 0) guideExit0 = end;
            else guideExit1 = end;
        }

        void FinishGuideExit(int slot)
        {
            float until = slot == 0 ? guideExit0 : guideExit1;
            if (until <= 0f || until > Time.unscaledTime) return;
            if (slot == 0) { guideHold0 = -1; guideExit0 = 0f; }
            else { guideHold1 = -1; guideExit1 = 0f; }
        }

        bool GuideStepOpen(int step, bool act)
        {
            switch (step)
            {
                case StepMove: return !guideMove;
                case StepJump: return !guideJump;
                case StepDash: return !guideDash;
                case StepSwing: return !guideSwing;
                case StepAct: return act;
                default: return false;
            }
        }

        int NextGuideStep(bool act, int occupied)
        {
            for (int step = StepMove; step <= StepAct; step++)
            {
                if (step == occupied || !GuideStepOpen(step, act)) continue;
                return step;
            }
            return -1;
        }

        void ShowGuideStep(int slot, int step, Keyboard keys, Mouse mouse)
        {
            switch (step)
            {
                case StepMove: SetGuideWasd(slot, keys); break;
                case StepJump: SetGuideKey(slot, "Jump", "key_space", keys != null && keys.spaceKey.isPressed); break;
                case StepDash: SetGuideKey(slot, "Dash", "key_shift", keys != null && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed)); break;
                case StepSwing: SetGuideKey(slot, "Swing", "mouse_left_click", mouse != null && mouse.leftButton.isPressed); break;
                default: SetGuideKey(slot, guideActCaption, "key_e", keys != null && keys.eKey.isPressed); break;
            }
        }

        bool DescribeGuideAct(PlayerState me)
        {
            guideActWantsLine = false;
            guideActCaption = "";
            if (me.held >= 0)
            {
                var food = GuideFood(me.held);
                if (food == null || food.charred) return false;
                if (food.cooked)
                {
                    guideActCaption = "Your plate";
                    guideWantTarget = plates[local];
                    guideActWantsLine = true;
                    return true;
                }
                guideActCaption = "Station";
                if ((uint)food.ingredient <= 3 && GuideStationOk((int)food.ingredient))
                {
                    guideWantTarget = GuideNearAppliance(GuideAppliance((int)food.ingredient));
                    float away = (guideWantTarget - tableCenter).sqrMagnitude;
                    guideActWantsLine = away > 0.04f && away < 900f;
                }
                return true;
            }
            if (me.carry >= 0 || !GuideCanPick()) return false;
            guideActCaption = "Pick up";
            return true;
        }

        void SetGuideWasd(int slot, Keyboard keys)
        {
            var names = slot == 0 ? guideKey0 : guideKey1;
            var down = slot == 0 ? guideDown0 : guideDown1;
            names[0] = "key_w"; names[1] = "key_a"; names[2] = "key_s"; names[3] = "key_d";
            down[0] = guideW;
            down[1] = guideA;
            down[2] = guideS;
            down[3] = guideD;
            if (slot == 0) { guideCap0 = "Move"; guideN0 = 4; }
            else { guideCap1 = "Move"; guideN1 = 4; }
        }

        void SetGuideKey(int slot, string caption, string key, bool down)
        {
            var names = slot == 0 ? guideKey0 : guideKey1;
            var downs = slot == 0 ? guideDown0 : guideDown1;
            names[0] = key;
            downs[0] = down;
            if (slot == 0) { guideCap0 = caption; guideN0 = 1; }
            else { guideCap1 = caption; guideN1 = 1; }
        }

        FoodState GuideFood(int id)
        {
            if (net != null && net.IsServer && session.Rules != null && session.Rules.Foods.TryGetValue(id, out var live))
                return live;
            if (world == null || world.foods == null) return null;
            for (int i = 0; i < world.foods.Length; i++)
            {
                var frame = world.foods[i];
                if (frame == null || frame.state == null || frame.state.id != id) continue;
                return frame.state;
            }
            return null;
        }

        bool GuideCanPick()
        {
            double now = WeaponPresentationTime;
            if (net != null && net.IsServer && session.Rules != null)
            {
                foreach (var food in session.Rules.Foods.Values)
                    if (GuidePickup(food, now)) return true;
                return false;
            }
            if (world == null || world.foods == null) return false;
            for (int i = 0; i < world.foods.Length; i++)
            {
                var frame = world.foods[i];
                if (frame != null && GuidePickup(frame.state, now)) return true;
            }
            return false;
        }

        static bool GuidePickup(FoodState food, double now)
        {
            if (food == null || food.charred || food.location == Location.Hand) return false;
            if (food.location == Location.Ground) return true;
            return food.readyAt > 0 && now >= food.readyAt;
        }

        bool GuideStationOk(int kind)
        {
            if (!guideStationsChecked)
            {
                guideStationOk = new[]
                {
                    GameObject.Find("Oven interaction") != null,
                    GameObject.Find("Pan interaction") != null,
                    GameObject.Find("Torch interaction") != null,
                    GameObject.Find("Sink interaction") != null
                };
                guideStationsChecked = true;
            }
            return (uint)kind < 4 && guideStationOk[kind];
        }

        void PresentGuide()
        {
            EnsureGuideUi();
            PlaceGuideSlot(0, guideHold0 >= 0, new Vector2(0f, 44f), guideCap0, guideKey0, guideDown0, guideN0, guideExit0);
            PlaceGuideSlot(1, guideHold1 >= 0, new Vector2(0f, -44f), guideCap1, guideKey1, guideDown1, guideN1, guideExit1);
            guideCanvas.SetActive(true);
        }

        void PlaceGuideSlot(int index, bool show, Vector2 rest, string caption, string[] keys, bool[] down, int count, float exitUntil)
        {
            var slot = guideSlots[index];
            slot.root.gameObject.SetActive(show);
            if (!show) return;
            LayoutGuideSlot(slot, caption, keys, down, count);
            Vector2 pos = rest;
            if (exitUntil > Time.unscaledTime)
            {
                float u = 1f - Mathf.Clamp01((exitUntil - Time.unscaledTime) / GuideExitSeconds);
                float travel = rest.x + slot.root.sizeDelta.x + 72f;
                pos.x = rest.x - travel * u * u;
                slot.root.SetAsLastSibling();
            }
            slot.root.anchoredPosition = pos;
        }

        Vector3 GuideAppliance(int kind)
        {
            switch (kind)
            {
                case 0:
                    if (!guideOvenLooked)
                    {
                        guideOvenLooked = true;
                        var found = GameObject.Find("oven");
                        if (found != null) guideOven = found.transform;
                    }
                    return guideOven != null ? guideOven.position : stationSpots[0];
                case 1:
                    return fryingPan != null ? fryingPan.position : stationSpots[1];
                case 2:
                    return torch != null ? torch.transform.position : stationSpots[2];
                default:
                    if (!guideFaucetLooked)
                    {
                        guideFaucetLooked = true;
                        if (sink != null)
                        {
                            foreach (var child in sink.GetComponentsInChildren<Transform>(true))
                            {
                                if (child.name != "水龙头" && child.name != "faucet" && child.name != "tap" && child.name != "spout") continue;
                                guideFaucet = child;
                                break;
                            }
                        }
                    }
                    if (guideFaucet != null) return guideFaucet.position;
                    return sink != null ? sink.BowlPoint : stationSpots[3];
            }
        }

        Vector3 GuideNearAppliance(Vector3 appliance)
        {
            Vector3 toward = tableCenter - appliance;
            toward.y = 0f;
            if (toward.sqrMagnitude < 0.04f) toward = Vector3.back;
            return appliance + toward.normalized * 0.85f;
        }

        void EnsureGuideUi()
        {
            if (guideCanvas != null) return;
            if (whitePixel == null)
            {
                whitePixel = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                whitePixel.SetPixel(0, 0, Color.white);
                whitePixel.Apply(false, true);
            }
            guideCanvas = new GameObject("Match guide", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            guideCanvas.hideFlags = HideFlags.HideAndDontSave;
            guideCanvas.transform.SetParent(transform, false);
            var canvas = guideCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            var scaler = guideCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            var rowObject = new GameObject("Prompts", typeof(RectTransform));
            rowObject.transform.SetParent(guideCanvas.transform, false);
            guideRow = rowObject.GetComponent<RectTransform>();
            guideRow.anchorMin = guideRow.anchorMax = new Vector2(0f, 0.5f);
            guideRow.pivot = new Vector2(0f, 0.5f);
            guideRow.anchoredPosition = new Vector2(36f, 0f);
            guideRow.sizeDelta = new Vector2(520f, 96f);
            guideSlots = new GuideSlot[2];
            for (int i = 0; i < 2; i++)
            {
                var slotObject = new GameObject(i == 0 ? "Left" : "Right", typeof(RectTransform));
                slotObject.transform.SetParent(guideRow, false);
                var rect = slotObject.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                guideSlots[i] = new GuideSlot { root = rect };
            }
            guideCanvas.SetActive(false);
        }

        float LayoutGuideSlot(GuideSlot slot, string caption, string[] keys, bool[] down, int count)
        {
            string sig = count >= 4 ? caption + "|wasd" : caption + "|" + (count > 0 ? keys[0] : "");
            int ready = 0;
            for (int i = 0; i < count; i++) if (GuideIcon(keys[i], false) != null) ready++;
            if (slot.sig != sig || slot.icons.Count != ready) RebuildGuideSlot(slot, caption, keys, count, sig);
            PaintGuideSlot(slot, keys, down, count);
            float icons = 0f;
            for (int i = 0; i < slot.icons.Count; i++)
            {
                var tex = slot.icons[i].texture;
                float w = tex != null && tex.height > 0 ? GuideIconHeight * tex.width / tex.height : GuideIconHeight;
                slot.icons[i].rectTransform.sizeDelta = new Vector2(w, GuideIconHeight);
                icons += w;
                if (i > 0) icons += 4f;
            }
            float width = Mathf.Max(icons, 48f);
            if (slot.caption != null) width = Mathf.Max(width, slot.caption.preferredWidth + 8f);
            float x = (width - icons) * 0.5f;
            for (int i = 0; i < slot.icons.Count; i++)
            {
                var rect = slot.icons[i].rectTransform;
                float w = rect.sizeDelta.x;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = new Vector2(x + w * 0.5f, 18f);
                x += w + 4f;
            }
            if (slot.caption != null)
            {
                var captionRect = slot.caption.rectTransform;
                captionRect.anchorMin = captionRect.anchorMax = new Vector2(0f, 0f);
                captionRect.pivot = new Vector2(0.5f, 0f);
                captionRect.anchoredPosition = new Vector2(width * 0.5f, 2f);
                captionRect.sizeDelta = new Vector2(width, 18f);
                slot.caption.alignment = TextAnchor.MiddleCenter;
            }
            slot.root.sizeDelta = new Vector2(width, 60f);
            return width;
        }

        void RebuildGuideSlot(GuideSlot slot, string caption, string[] keys, int count, string sig)
        {
            slot.sig = sig;
            for (int i = slot.root.childCount - 1; i >= 0; i--)
                DestroyImmediate(slot.root.GetChild(i).gameObject);
            slot.icons.Clear();
            slot.keys.Clear();
            for (int i = 0; i < count; i++)
            {
                var tex = GuideIcon(keys[i], false);
                if (tex == null) continue;
                var image = Image(slot.root, keys[i], GuideIconHeight, GuideIconHeight, Color.white);
                image.texture = tex;
                slot.icons.Add(image);
                slot.keys.Add(keys[i]);
            }
            var font = Resources.Load<Font>("LilitaOne-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            slot.caption = ScoreText(slot.root, "Caption", caption, font, 15);
            slot.caption.alignment = TextAnchor.MiddleCenter;
        }

        void PaintGuideSlot(GuideSlot slot, string[] keys, bool[] down, int count)
        {
            for (int i = 0; i < slot.icons.Count; i++)
            {
                int source = -1;
                for (int k = 0; k < count; k++) if (keys[k] == slot.keys[i]) { source = k; break; }
                bool pressed = source >= 0 && down != null && source < down.Length && down[source];
                var tex = GuideIcon(slot.keys[i], pressed);
                if (tex != null) slot.icons[i].texture = tex;
            }
        }

        Texture2D GuideIcon(string name, bool pressed)
        {
            string id = name + (pressed ? "_pressed" : "_normal");
            if (guideIconCache.TryGetValue(id, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>("PixelInputPrompts/retro_cream/" + id);
            if (tex == null && pressed) return GuideIcon(name, false);
            if (tex == null)
            {
                if (!guideIconWarned)
                {
                    guideIconWarned = true;
                    Debug.LogWarning("[PVP] Guide key art is not imported yet: " + id);
                }
                return null;
            }
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            guideIconCache[id] = tex;
            return tex;
        }

        void ShowGuideLine(Vector3 goal)
        {
            EnsureGuideLine();
            bool due = guideLine.positionCount < 2 || Time.unscaledTime >= guidePathAt || (goal - guidePathGoal).sqrMagnitude > 0.16f;
            if (due)
            {
                guidePathAt = Time.unscaledTime + 0.22f;
                guidePathGoal = goal;
                GuideRoute(motors[local].transform.position, goal);
                GuideFollowEdges(guidePoints);
                guideLine.positionCount = guidePoints.Count;
                for (int i = 0; i < guidePoints.Count; i++) guideLine.SetPosition(i, guidePoints[i]);
            }
            else if (guidePoints.Count > 0)
            {
                guidePoints[0] = GuideFloorPoint(motors[local].transform.position);
                guideLine.SetPosition(0, guidePoints[0]);
            }
            guideLine.enabled = guidePoints.Count >= 2;
        }

        void EnsureGuideLine()
        {
            if (guideLine != null) return;
            var lineObject = new GameObject("Guide line");
            lineObject.hideFlags = HideFlags.HideAndDontSave;
            lineObject.transform.SetParent(transform, false);
            guideLine = lineObject.AddComponent<LineRenderer>();
            guideLine.useWorldSpace = true;
            guideLine.loop = false;
            guideLine.shadowCastingMode = ShadowCastingMode.Off;
            guideLine.receiveShadows = false;
            guideLine.lightProbeUsage = LightProbeUsage.Off;
            guideLine.reflectionProbeUsage = ReflectionProbeUsage.Off;
            guideLine.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            guideLine.allowOcclusionWhenDynamic = false;
            guideLine.alignment = LineAlignment.View;
            guideLine.textureMode = LineTextureMode.Tile;
            guideLine.numCornerVertices = 2;
            guideLine.numCapVertices = 2;
            guideLine.widthMultiplier = 1f;
            guideLine.startWidth = guideLine.endWidth = 0.1f;
            guideLine.startColor = guideLine.endColor = GuideLineColor;
            guideLine.positionCount = 0;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) return;
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var dashes = GuideDashTexture();
            material.SetTexture("_BaseMap", dashes);
            material.SetTexture("_MainTex", dashes);
            material.SetTextureScale("_BaseMap", new Vector2(2.2f, 1f));
            material.SetTextureScale("_MainTex", new Vector2(2.2f, 1f));
            material.SetColor("_BaseColor", GuideLineColor);
            material.SetColor("_Color", GuideLineColor);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            if (material.HasProperty("_SrcBlend")) material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_Cull")) material.SetInt("_Cull", (int)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            guideLine.material = material;
        }

        Texture2D GuideDashTexture()
        {
            if (guideDashTex != null) return guideDashTex;
            var tex = new Texture2D(16, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point
            };
            var pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = i < 8 ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            guideDashTex = tex;
            return tex;
        }

        void GuideRoute(Vector3 from, Vector3 to)
        {
            GuideEnsureFloor(from, to);
            if (!guideFloorReady) { GuideStraight(from, to); return; }
            GuideRefreshOpen();
            if (!GuideCellOf(from, out int sx, out int sz) || !GuideCellOf(to, out int gx, out int gz))
            {
                GuideStraight(from, to);
                return;
            }
            int start = GuideNearestOpen(sx, sz);
            int goal = GuideNearestOpen(gx, gz);
            guidePoints.Clear();
            guidePoints.Add(GuideFloorPoint(from));
            if (start < 0 || goal < 0) { GuideStraight(from, to); return; }
            if (start != goal && !GuideSearch(start, goal)) { GuideStraight(from, to); return; }
            if (start != goal)
            {
                guideStack.Clear();
                int cursor = goal;
                int guard = 0;
                while (cursor != start && guard++ <= guideNx * guideNz)
                {
                    guideStack.Add(cursor);
                    cursor = guideCame[cursor];
                    if (cursor < 0) { GuideStraight(from, to); return; }
                }
                if (cursor != start) { GuideStraight(from, to); return; }
                for (int i = guideStack.Count - 1; i >= 0; i--) guidePoints.Add(GuideCellPoint(guideStack[i]));
            }
            Vector3 end = GuideEndPoint(to);
            if ((guidePoints[guidePoints.Count - 1] - end).sqrMagnitude > 0.04f) guidePoints.Add(end);
            GuideSimplify(guidePoints);
        }

        void GuideStraight(Vector3 from, Vector3 to)
        {
            guidePoints.Clear();
            guidePoints.Add(GuideFloorPoint(from));
            Vector3 end = new Vector3(to.x, guideFloorY + GuideLift, to.z);
            if (guideFloorReady && GuideCellOf(to, out int x, out int z) && guideGrounded[z * guideNx + x])
                end.y = guideGround[z * guideNx + x] + GuideLift;
            guidePoints.Add(end);
        }

        void GuideEnsureFloor(Vector3 from, Vector3 to)
        {
            if (guideFloorReady && GuideInside(from) && GuideInside(to)) return;
            guideFloorY = GuideSampleFloor(motors[local] != null ? motors[local].transform.position : from);
            float minX = tableCenter.x, maxX = tableCenter.x, minZ = tableCenter.z, maxZ = tableCenter.z;
            GuideGrow(ref minX, ref maxX, ref minZ, ref maxZ, from);
            GuideGrow(ref minX, ref maxX, ref minZ, ref maxZ, to);
            GuideGrow(ref minX, ref maxX, ref minZ, ref maxZ, tableCenter);
            for (int i = 0; i < 4; i++)
            {
                GuideGrow(ref minX, ref maxX, ref minZ, ref maxZ, plates[i]);
                GuideGrow(ref minX, ref maxX, ref minZ, ref maxZ, stationSpots[i]);
            }
            minX -= 3.5f; maxX += 3.5f; minZ -= 3.5f; maxZ += 3.5f;
            float spanX = Mathf.Max(4f, maxX - minX);
            float spanZ = Mathf.Max(4f, maxZ - minZ);
            guideCell = Mathf.Max(0.5f, spanX / 64f, spanZ / 64f);
            guideOriginX = minX;
            guideOriginZ = minZ;
            guideNx = Mathf.Clamp(Mathf.CeilToInt(spanX / guideCell), 8, 64);
            guideNz = Mathf.Clamp(Mathf.CeilToInt(spanZ / guideCell), 8, 64);
            guideCell = Mathf.Max(guideCell, spanX / guideNx, spanZ / guideNz);
            int n = guideNx * guideNz;
            guideGrounded = new bool[n];
            guideGround = new float[n];
            guideStaticOpen = new bool[n];
            guideOpen = new bool[n];
            guideCame = new int[n];
            guideG = new float[n];
            guideClosed = new bool[n];
            for (int z = 0; z < guideNz; z++)
            {
                for (int x = 0; x < guideNx; x++)
                {
                    float wx = guideOriginX + (x + 0.5f) * guideCell;
                    float wz = guideOriginZ + (z + 0.5f) * guideCell;
                    int index = z * guideNx + x;
                    bool grounded = GuideScanCell(wx, wz, out float gy, out bool open);
                    guideGrounded[index] = grounded;
                    guideGround[index] = gy;
                    guideStaticOpen[index] = open;
                }
            }
            int openCount = 0;
            for (int i = 0; i < n; i++) if (guideStaticOpen[i]) openCount++;
            guideFloorTries++;
            guideFloorReady = openCount >= 12 || guideFloorTries >= 3;
        }

        void GuideGrow(ref float minX, ref float maxX, ref float minZ, ref float maxZ, Vector3 p)
        {
            if ((p - tableCenter).sqrMagnitude > 1600f) return;
            minX = Mathf.Min(minX, p.x);
            maxX = Mathf.Max(maxX, p.x);
            minZ = Mathf.Min(minZ, p.z);
            maxZ = Mathf.Max(maxZ, p.z);
        }

        bool GuideInside(Vector3 p)
        {
            return p.x >= guideOriginX - 0.05f && p.z >= guideOriginZ - 0.05f
                && p.x <= guideOriginX + guideNx * guideCell + 0.05f
                && p.z <= guideOriginZ + guideNz * guideCell + 0.05f;
        }

        float GuideSampleFloor(Vector3 p)
        {
            int count = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + 3f, p.z), Vector3.down, guideRayHits, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            float y = p.y;
            for (int i = 0; i < count; i++)
            {
                var hit = guideRayHits[i];
                if (hit.normal.y < 0.55f || GuideSkip(hit.collider) || hit.point.y > p.y + 0.15f) continue;
                float dy = p.y - hit.point.y;
                if (dy < best) { best = dy; y = hit.point.y; }
            }
            return y;
        }

        bool GuideScanCell(float x, float z, out float y, out bool open)
        {
            y = guideFloorY;
            open = false;
            int count = Physics.RaycastNonAlloc(new Vector3(x, guideFloorY + 2.2f, z), Vector3.down, guideRayHits, 3.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = 0.46f;
            bool grounded = false;
            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                var hit = guideRayHits[i];
                if (GuideSkip(hit.collider)) continue;
                float height = hit.point.y - guideFloorY;
                if (hit.normal.y >= 0.55f && Mathf.Abs(height) <= best)
                {
                    best = Mathf.Abs(height);
                    y = hit.point.y;
                    grounded = true;
                }
                // Raycasts hit non-convex counter meshes. A chest-high hit closes the cell.
                if (height > 0.22f && height < 1.55f && GuideBlocks(hit.collider, guideFloorY)) blocked = true;
            }
            open = grounded && !blocked;
            return grounded;
        }

        bool GuideBlocks(Collider collider, float floor)
        {
            if (GuideSkip(collider)) return false;
            var body = collider.attachedRigidbody;
            if (body != null && !body.isKinematic) return false;
            var bounds = collider.bounds;
            if (bounds.max.y < floor + 0.22f || bounds.min.y > floor + 1.7f) return false;
            Vector3 size = bounds.size;
            if (size.x > 3f && size.z > 3f && bounds.max.y < floor + 0.45f) return false;
            return true;
        }

        bool GuideSkip(Collider collider)
        {
            if (collider == null || collider.isTrigger || collider.gameObject.layer == PortraitLayer) return true;
            if (GuideIsBin(collider)) return true;
            for (int i = 0; i < motors.Length; i++)
                if (motors[i] != null && collider.transform.IsChildOf(motors[i].transform)) return true;
            for (Transform t = collider.transform; t != null; t = t.parent)
                if (t.name.StartsWith("Food ")) return true;
            return false;
        }

        void GuideFollowEdges(List<Vector3> points)
        {
            if (points == null || points.Count < 2) return;
            int guard = 0;
            for (int i = 0; i < points.Count - 1 && guard < 18;)
            {
                Vector3 a = points[i];
                Vector3 b = points[i + 1];
                Vector3 flat = b - a;
                flat.y = 0f;
                float dist = flat.magnitude;
                if (dist < 0.4f) { i++; continue; }
                Vector3 dir = flat / dist;
                Vector3 origin = new Vector3(a.x, guideFloorY + 0.42f, a.z) + dir * 0.25f;
                float remain = dist - 0.25f;
                if (remain > 0.2f && GuideRay(origin, dir, remain, out RaycastHit hit))
                {
                    Vector3 n = hit.normal;
                    n.y = 0f;
                    if (n.sqrMagnitude < 0.01f) { i++; continue; }
                    n.Normalize();
                    Vector3 tangent = Vector3.Cross(Vector3.up, n);
                    Vector3 toGoal = b - hit.point;
                    toGoal.y = 0f;
                    if (Vector3.Dot(tangent, toGoal) < 0f) tangent = -tangent;
                    if (tangent.sqrMagnitude < 0.01f) { i++; continue; }
                    tangent.Normalize();
                    Vector3 along = hit.point + n * 0.18f + tangent * Mathf.Min(1.1f, remain * 0.55f);
                    along.y = GuideFloorPoint(along).y;
                    points.Insert(i + 1, along);
                    guard++;
                    i++;
                }
                else i++;
            }
            for (int i = 1; i < points.Count - 1; i++)
            {
                Vector3 p = points[i];
                Vector3 origin = new Vector3(p.x, guideFloorY + 0.42f, p.z);
                float best = 0.62f;
                Vector3 snapped = p;
                bool found = false;
                for (int d = 0; d < 8; d++)
                {
                    Vector3 dir = new Vector3(GuideDx[d], 0f, GuideDz[d]);
                    if (dir.sqrMagnitude < 0.01f) continue;
                    dir.Normalize();
                    if (!GuideRay(origin, dir, best, out RaycastHit hit)) continue;
                    Vector3 n = hit.normal;
                    n.y = 0f;
                    if (n.sqrMagnitude < 0.01f) continue;
                    n.Normalize();
                    best = hit.distance;
                    snapped = hit.point + n * 0.14f;
                    snapped.y = GuideFloorPoint(snapped).y;
                    found = true;
                }
                if (found) points[i] = snapped;
            }
        }

        bool GuideRay(Vector3 origin, Vector3 direction, float distance, out RaycastHit found)
        {
            found = default;
            if (distance <= 0.05f || direction.sqrMagnitude < 0.0001f) return false;
            int count = Physics.RaycastNonAlloc(origin, direction, guideRayHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = distance;
            bool hit = false;
            for (int i = 0; i < count; i++)
            {
                var candidate = guideRayHits[i];
                if (candidate.distance > best || GuideSkip(candidate.collider)) continue;
                if (candidate.collider.bounds.max.y < guideFloorY + 0.2f) continue;
                best = candidate.distance;
                found = candidate;
                hit = true;
            }
            return hit;
        }

        bool GuideIsBin(Collider collider)
        {
            for (int i = 0; i < bins.Length; i++)
            {
                if (bins[i].model != null && collider.transform.IsChildOf(bins[i].model)) return true;
                if (bins[i].art != null && collider.transform.IsChildOf(bins[i].art.transform)) return true;
            }
            return false;
        }

        void GuideRefreshOpen()
        {
            Array.Copy(guideStaticOpen, guideOpen, guideStaticOpen.Length);
            for (int i = 0; i < bins.Length; i++)
            {
                var bin = bins[i];
                if (bin.model == null) continue;
                Vector3 size = bin.homeMouth.size;
                float radius = 0.5f * Mathf.Max(size.x / 0.62f + 0.32f, size.z / 0.62f + 0.32f);
                if (radius < 0.45f) radius = 0.9f;
                GuideBlockCircle(bin.Walking ? bin.frame.feet : bin.home, radius);
            }
        }

        void GuideBlockCircle(Vector3 at, float radius)
        {
            float reach = radius + guideCell * 0.5f;
            int minX = Mathf.Max(0, Mathf.FloorToInt((at.x - reach - guideOriginX) / guideCell));
            int maxX = Mathf.Min(guideNx - 1, Mathf.FloorToInt((at.x + reach - guideOriginX) / guideCell));
            int minZ = Mathf.Max(0, Mathf.FloorToInt((at.z - reach - guideOriginZ) / guideCell));
            int maxZ = Mathf.Min(guideNz - 1, Mathf.FloorToInt((at.z + reach - guideOriginZ) / guideCell));
            float reach2 = reach * reach;
            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = guideOriginX + (x + 0.5f) * guideCell - at.x;
                    float dz = guideOriginZ + (z + 0.5f) * guideCell - at.z;
                    if (dx * dx + dz * dz <= reach2) guideOpen[z * guideNx + x] = false;
                }
            }
        }

        bool GuideCellOf(Vector3 p, out int x, out int z)
        {
            x = Mathf.FloorToInt((p.x - guideOriginX) / guideCell);
            z = Mathf.FloorToInt((p.z - guideOriginZ) / guideCell);
            return (uint)x < (uint)guideNx && (uint)z < (uint)guideNz;
        }

        int GuideNearestOpen(int x, int z)
        {
            x = Mathf.Clamp(x, 0, guideNx - 1);
            z = Mathf.Clamp(z, 0, guideNz - 1);
            if (guideOpen[z * guideNx + x]) return z * guideNx + x;
            for (int ring = 1; ring <= 12; ring++)
            {
                for (int dz = -ring; dz <= ring; dz++)
                {
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != ring) continue;
                        int xx = x + dx, zz = z + dz;
                        if ((uint)xx >= (uint)guideNx || (uint)zz >= (uint)guideNz) continue;
                        if (guideOpen[zz * guideNx + xx]) return zz * guideNx + xx;
                    }
                }
            }
            return -1;
        }

        bool GuideSearch(int start, int goal)
        {
            int n = guideNx * guideNz;
            for (int i = 0; i < n; i++)
            {
                guideG[i] = float.MaxValue;
                guideClosed[i] = false;
                guideCame[i] = -1;
            }
            guideHeapN = 0;
            guideG[start] = 0f;
            guideCame[start] = start;
            GuideHeapPush(start, GuideHeuristic(start, goal));
            int pops = 0;
            int limit = n * 8;
            while (guideHeapN > 0 && pops++ < limit)
            {
                int current = GuideHeapPop();
                if (guideClosed[current]) continue;
                guideClosed[current] = true;
                if (current == goal) return true;
                int x = current % guideNx;
                int z = current / guideNx;
                for (int dir = 0; dir < 8; dir++)
                {
                    int nx = x + GuideDx[dir];
                    int nz = z + GuideDz[dir];
                    if ((uint)nx >= (uint)guideNx || (uint)nz >= (uint)guideNz) continue;
                    int next = nz * guideNx + nx;
                    if (!guideOpen[next] || guideClosed[next]) continue;
                    if (dir >= 4 && (!guideOpen[z * guideNx + nx] || !guideOpen[nz * guideNx + x])) continue;
                    float step = dir >= 4 ? 1.41421356f : 1f;
                    float nextG = guideG[current] + step;
                    if (nextG >= guideG[next]) continue;
                    guideG[next] = nextG;
                    guideCame[next] = current;
                    GuideHeapPush(next, nextG + GuideHeuristic(next, goal));
                }
            }
            return false;
        }

        float GuideHeuristic(int cell, int goal)
        {
            float dx = cell % guideNx - goal % guideNx;
            float dz = cell / guideNx - goal / guideNx;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void GuideHeapPush(int cell, float score)
        {
            if (guideHeapCell == null || guideHeapCell.Length == 0)
            {
                guideHeapCell = new int[256];
                guideHeapF = new float[256];
            }
            if (guideHeapN >= guideHeapCell.Length)
            {
                Array.Resize(ref guideHeapCell, guideHeapCell.Length * 2);
                Array.Resize(ref guideHeapF, guideHeapF.Length * 2);
            }
            int i = guideHeapN++;
            guideHeapCell[i] = cell;
            guideHeapF[i] = score;
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (guideHeapF[parent] <= guideHeapF[i]) break;
                GuideHeapSwap(parent, i);
                i = parent;
            }
        }

        int GuideHeapPop()
        {
            int cell = guideHeapCell[0];
            guideHeapN--;
            guideHeapCell[0] = guideHeapCell[guideHeapN];
            guideHeapF[0] = guideHeapF[guideHeapN];
            int i = 0;
            while (true)
            {
                int left = i * 2 + 1;
                int right = left + 1;
                int best = i;
                if (left < guideHeapN && guideHeapF[left] < guideHeapF[best]) best = left;
                if (right < guideHeapN && guideHeapF[right] < guideHeapF[best]) best = right;
                if (best == i) break;
                GuideHeapSwap(best, i);
                i = best;
            }
            return cell;
        }

        void GuideHeapSwap(int a, int b)
        {
            int cell = guideHeapCell[a];
            guideHeapCell[a] = guideHeapCell[b];
            guideHeapCell[b] = cell;
            float score = guideHeapF[a];
            guideHeapF[a] = guideHeapF[b];
            guideHeapF[b] = score;
        }

        Vector3 GuideFloorPoint(Vector3 p)
        {
            float y = guideFloorY;
            if (guideFloorReady && GuideCellOf(p, out int x, out int z) && guideGrounded[z * guideNx + x])
                y = guideGround[z * guideNx + x];
            return new Vector3(p.x, y + GuideLift, p.z);
        }

        Vector3 GuideCellPoint(int cell)
        {
            int x = cell % guideNx;
            int z = cell / guideNx;
            float y = guideGrounded[cell] ? guideGround[cell] : guideFloorY;
            return new Vector3(guideOriginX + (x + 0.5f) * guideCell, y + GuideLift, guideOriginZ + (z + 0.5f) * guideCell);
        }

        Vector3 GuideEndPoint(Vector3 target)
        {
            if (!GuideCellOf(target, out int x, out int z)) return GuideFloorPoint(target);
            int cell = z * guideNx + x;
            if (guideOpen[cell]) return GuideFloorPoint(target);
            int near = GuideNearestOpen(x, z);
            return near < 0 ? GuideFloorPoint(target) : GuideCellPoint(near);
        }

        static void GuideSimplify(List<Vector3> points)
        {
            int i = 1;
            while (i < points.Count - 1)
            {
                Vector3 a = points[i] - points[i - 1];
                Vector3 b = points[i + 1] - points[i];
                a.y = 0f;
                b.y = 0f;
                float am = a.sqrMagnitude;
                float bm = b.sqrMagnitude;
                if (am < 0.0004f || bm < 0.0004f)
                {
                    points.RemoveAt(i);
                    continue;
                }
                Vector3 cross = Vector3.Cross(a / Mathf.Sqrt(am), b / Mathf.Sqrt(bm));
                if (cross.sqrMagnitude < 0.002f) points.RemoveAt(i);
                else i++;
            }
        }

        void HideGuide()
        {
            if (guideCanvas != null) guideCanvas.SetActive(false);
            if (guideLine != null) guideLine.enabled = false;
        }

        void ReleaseMatchGuide()
        {
            if (guideCanvas != null) Destroy(guideCanvas);
            if (guideLine != null) Destroy(guideLine.gameObject);
            if (guideDashTex != null) Destroy(guideDashTex);
            guideCanvas = null;
            guideLine = null;
            guideSlots = null;
            guideIconCache.Clear();
        }
    }
}
