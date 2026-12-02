using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KitchenRumble.Pvp
{
    public sealed class TutorialPanFire : MonoBehaviour
    {
        enum Phase { Off, Approach, Forecast, Contact, Douse, Evade, Retry, Done }
        Phase phase;
        SaladTutorial lesson;
        ThirdPersonController motor;
        ThirdPersonController[] actors;
        BoxCollider playerBox;
        Transform pan, marker;
        Vector3 lookout;
        PanFireField field;
        readonly PvpGame.FireFrame fire = new PvpGame.FireFrame();
        PanFireDisplay display;
        KitchenHazardArt flare;
        double now, endsAt, safeUntil, lastTap, dousedAt;
        bool eventLive;
        Canvas canvas;
        KitchenEventDial clock, ring;
        Text seconds, clockTitle;
        float visibleDouse;

        public bool Complete => phase == Phase.Done;
        public int StageIndex => phase switch {
            Phase.Approach => 0, Phase.Forecast => 1, Phase.Contact or Phase.Retry => 2, _ => 3
        };
        public Transform Target => phase switch {
            Phase.Approach or Phase.Contact => marker, Phase.Forecast => pan, _ => null
        };
        public string Instruction => phase switch {
            Phase.Approach => "Meet at the stove",
            Phase.Forecast => "Watch the event timer",
            Phase.Contact => "Try a burning tile",
            Phase.Douse => "Put out the flames",
            Phase.Evade => "Stay clear of the fire",
            Phase.Retry => "Replay the fire drill",
            _ => ""
        };
        public string CoachLine => phase switch {
            Phase.Approach => "Follow the marker to the open aisle beside the skillet.",
            Phase.Forecast => "The timer warns you 15 seconds before a kitchen event. Watch the skillet.",
            Phase.Contact => "Each fireball ignites four tiles. Step onto a burning patch to practise putting yourself out.",
            Phase.Douse => "Fire slows your movement and jump. Keep tapping H to fill the white ring.",
            Phase.Evade => "You're clear! Step off the fire and dodge new patches until the event ends.",
            Phase.Retry => "You avoided every patch. Run it again and try putting out the flames.",
            _ => ""
        };
        public string Prompt => phase switch {
            Phase.Approach => "WASD   Move to the marker",
            Phase.Forecast => "Event in " + Seconds + "s",
            Phase.Contact => "WASD   Step onto the marked fire",
            Phase.Douse => "H   Tap repeatedly",
            Phase.Evade => "WASD   Stay on clear tiles",
            Phase.Retry => "E   Repeat the drill",
            _ => ""
        };
        int Seconds => Mathf.Max(0, Mathf.CeilToInt((float)(endsAt - now)));

        public void Begin(SaladTutorialWorld world)
        {
            ResetDrill();
            lesson = GetComponent<SaladTutorial>();
            motor = world.Motor;
            playerBox = motor.GetComponent<BoxCollider>();
            actors = new[] {motor};
            pan = GameObject.Find("pan_B").transform;
            var floor = PvpGame.FindKitchenFloor(world.Board.position);
            Vector3 aisle = Vector3.ProjectOnPlane(world.Board.position - pan.position, Vector3.up).normalized;
            Vector3 focus = pan.position + aisle * 4f;
            // Use the match's checkerboard origin; constrain the exercise to the aisles near the stove.
            Vector3 min = floor.min, max = floor.max;
            min.x += Mathf.Max(0, Mathf.Floor(focus.x - 5f - min.x));
            min.z += Mathf.Max(0, Mathf.Floor(focus.z - 5f - min.z));
            max.x = Mathf.Min(max.x, min.x + 11f);
            max.z = Mathf.Min(max.z, min.z + 11f);
            Bounds practiceArea = default;
            practiceArea.SetMinMax(min,max);
            field = new PanFireField(fire);
            field.Map(practiceArea,c => c.GetComponentInParent<ThirdPersonController>() == null && c.attachedRigidbody == null);
            lookout = field.ClosestOpenPatch(new Vector3(focus.x, floor.max.y, focus.z));
            marker = new GameObject("Stove practice marker").transform;
            marker.SetParent(transform, false);
            marker.position = lookout;
            now = 0;
            phase = Phase.Approach;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                BuildHud();
                var fx = new GameObject("Practice fire patches");
                fx.transform.SetParent(transform,false);
                display = fx.AddComponent<PanFireDisplay>();
            }
        }

        void Update()
        {
            if (phase == Phase.Off || phase == Phase.Done) return;
            if (canvas != null) canvas.enabled = !lesson.Paused;
            if (lesson.Paused) return;
            now += Time.deltaTime;
            if (phase == Phase.Approach)
            {
                if (Vector3.ProjectOnPlane(motor.transform.position-lookout,Vector3.up).sqrMagnitude > 2.2f*2.2f ||
                    Mathf.Abs(motor.transform.position.y-lookout.y)>1.8f) return;
                phase = Phase.Forecast;
                endsAt = now + MatchRules.WarningSeconds;
            }
            var keyboard = Keyboard.current;
            if ((phase == Phase.Forecast && now >= endsAt) ||
                (phase == Phase.Retry && keyboard != null && keyboard.eKey.wasPressedThisFrame))
                StartFire();

            if (eventLive && now >= endsAt)
            {
                EndEruption();
                if (phase == Phase.Contact) phase = Phase.Retry;
                if (phase == Phase.Evade) Finish();
            }
            if (eventLive)
            {
                field.Tick(now,pan.position);
                if (phase == Phase.Contact || phase == Phase.Evade) CheckContact();
            }
            if (phase == Phase.Douse && keyboard != null && keyboard.hKey.wasPressedThisFrame)
            {
                lastTap = now;
                if (fire.PressDouse(0,now))
                {
                    safeUntil = now+1.5;
                    dousedAt = now;
                    motor.OnFire = false;
                    if (eventLive) phase = Phase.Evade;
                    else Finish();
                }
            }
            if (display != null) display.Present(fire,actors,now);
            if (canvas != null) DrawHud();
        }

        void StartFire()
        {
            phase = Phase.Contact;
            endsAt = now + MatchRules.EventDuration;
            eventLive = true;
            field.Start(now);
            if (display == null) return;
            var root = new GameObject("Practice grease fire");
            root.transform.SetParent(transform,false);
            flare = root.AddComponent<KitchenHazardArt>();
            flare.Build(KitchenEventKind.PanFire,default,default,default,0,pan,pan.position,null,actors);
        }

        void CheckContact()
        {
            float best = float.PositiveInfinity;
            foreach (var patch in fire.cells)
            {
                if (patch.serial == 0 || now < patch.lands || now >= patch.expires) continue;
                if (now >= safeUntil && patch.Touches(playerBox.bounds,motor.hoverHeight,now))
                {
                    phase = Phase.Douse;
                    fire.douse[0] = 0;
                    fire.pressedAt[0] = now;
                    visibleDouse = 0;
                    motor.OnFire = true;
                    return;
                }
                float distance = (patch.center - motor.transform.position).sqrMagnitude;
                if (distance < best)
                {
                    marker.position = patch.center;
                    best = distance;
                }
            }
            if (!float.IsPositiveInfinity(best)) return;
            foreach (var shot in fire.incoming)
            {
                if (shot.serial == 0) continue;
                marker.position = shot.center;
                return;
            }
        }

        void EndEruption()
        {
            eventLive = false;
            fire.cells = fire.incoming = Array.Empty<PvpGame.FireCell>();
            if (flare != null) Destroy(flare.gameObject);
            flare = null;
        }

        void Finish()
        {
            phase = Phase.Done;
            if (canvas != null) canvas.enabled = false;
        }

        void BuildHud()
        {
            var ui = new GameObject("Fire drill HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            ui.transform.SetParent(transform,false);
            canvas = ui.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;
            var scaler = ui.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.matchWidthOrHeight = .5f;
            var font = Resources.Load<Font>("LilitaOne-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            clock = PvpGame.MakeDial(ui.transform,"Event timer",90);
            var face = clock.rectTransform;
            face.anchorMin = face.anchorMax = Vector2.up;
            face.anchoredPosition = new Vector2(65,-60);
            seconds = PvpGame.DialText(face,"Time remaining",font,28,new Vector2(0,-10),new Vector2(62,35));
            clockTitle = PvpGame.DialText(face,"Event",font,19,new Vector2(4,-56),new Vector2(145,26));
            ring = PvpGame.MakeDial(ui.transform,"Extinguish prompt",84);
            PvpGame.DialText(ring.transform,"Tap key",font,34,Vector2.zero,new Vector2(52,40)).text = "H";
            canvas.enabled = false;
            clock.gameObject.SetActive(false);
            ring.gameObject.SetActive(false);
        }

        void DrawHud()
        {
            bool warning = phase == Phase.Forecast;
            bool showClock = warning || eventLive;
            clock.gameObject.SetActive(showClock);
            if (showClock)
            {
                float duration = warning ? MatchRules.WarningSeconds : MatchRules.EventDuration;
                clock.SetFace(warning ? KitchenEventDial.Face.Warning : KitchenEventDial.Face.Event,
                    warning ? KitchenEventKind.None : KitchenEventKind.PanFire,
                    warning ? new Color32(255,201,91,255) : new Color32(255,160,83,255),
                    1f - (float)(endsAt - now) / duration);
                seconds.text = Seconds.ToString();
                clockTitle.text = warning ? "Incoming" : "Grease fire";
            }
            bool burning = phase == Phase.Douse;
            ring.gameObject.SetActive(burning || now-dousedAt < .17);
            if (!ring.gameObject.activeSelf) return;
            visibleDouse = burning ? Mathf.MoveTowards(visibleDouse,fire.DouseProgress(0,now),Time.deltaTime*1.35f) : 1f;
            ring.SetFace(KitchenEventDial.Face.Extinguish,KitchenEventKind.None,Color.white,visibleDouse);
            PvpGame.ShakeDouseDial(ring.rectTransform,(float)(now-lastTap));
        }

        public void ResetDrill()
        {
            phase = Phase.Off;
            EndEruption();
            fire.douse[0] = -1;
            safeUntil = 0;
            lastTap = dousedAt = -10;
            if (motor != null) motor.OnFire = false;
            if (display != null) Destroy(display.gameObject);
            if (marker != null) Destroy(marker.gameObject);
            if (canvas != null) Destroy(canvas.gameObject);
            display = null;
            marker = null;
            canvas = null;
        }

        void OnDestroy()
        {
            if (motor != null) motor.OnFire = false;
        }
    }
}
