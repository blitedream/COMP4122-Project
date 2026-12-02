using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpSession
    {
        const string Pref = "KitchenRumble.Settings.";
        const float MinSensitivity = .25f, MaxSensitivity = 3f;
        public float MouseSensitivity { get; private set; } = 1f;
        static readonly int[] FrameLimits = { 30, 60, 120, -1 };
        static readonly float[] RenderScales = { .7f, .85f, 1f };
        static readonly string[] FrameNames = { "30", "60", "120", "Uncapped" };
        static readonly string[] DetailNames = { "Performance", "Balanced", "Full detail" };
        bool OverlayOpen, guidePage, cursorWasLocked, openedDuringRound;
        int detail, frameLimit;
        bool wasFullscreen;
        float volume, originalScale;
        UniversalRenderPipelineAsset pipeline;
        GUIStyle overlayTitle, overlayText, overlayCaption, overlayAction;
        static readonly Color Ink = new Color(.08f,.12f,.13f);
        static readonly Color Cream = new Color(1f,.97f,.87f);
        static readonly Color Gold = new Color(1f,.76f,.29f);

        void InitializePreferences()
        {
            if(Application.isBatchMode) return;
            volume = Mathf.Clamp01(PlayerPrefs.GetFloat(Pref+"Volume",1f));
            AudioListener.volume = volume;
            frameLimit = Mathf.Clamp(PlayerPrefs.GetInt(Pref+"Frames",3),0,3);
            Application.targetFrameRate = FrameLimits[frameLimit];
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(pipeline != null) originalScale = pipeline.renderScale;
            detail = Mathf.Clamp(PlayerPrefs.GetInt(Pref+"Detail",2),0,2);
            if(pipeline != null) pipeline.renderScale = RenderScales[detail];
            InitializeDisplayMode();
            MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(Pref+"MouseSensitivity",1f),MinSensitivity,MaxSensitivity);
        }

        void InitializeDisplayMode()
        {
            wasFullscreen = Screen.fullScreen;
            if (Application.isEditor) return;
            bool useLaunchMode = false;
            foreach (string arg in System.Environment.GetCommandLineArgs())
            {
                switch (arg.ToLowerInvariant())
                {
                    case "-screen-width":
                    case "-screen-height":
                        return;
                    case "-screen-fullscreen":
                    case "-window-mode":
                        useLaunchMode = true;
                        break;
                }
            }

            if (useLaunchMode)
            {
                if (Screen.fullScreenMode == FullScreenMode.FullScreenWindow) ApplyDisplayMode(true);
                return;
            }
            bool fullscreen = PlayerPrefs.GetInt(Pref + "Fullscreen", Screen.fullScreen ? 1 : 0) == 1;
            if (fullscreen || Screen.fullScreen)
                ApplyDisplayMode(fullscreen);
        }

        static void ApplyDisplayMode(bool fullscreen)
        {
            var monitor = Screen.mainWindowDisplayInfo;
            if (fullscreen)
            {
                int width = monitor.width > 0 ? monitor.width : Screen.currentResolution.width;
                int height = monitor.height > 0 ? monitor.height : Screen.currentResolution.height;
                if (Screen.fullScreenMode != FullScreenMode.FullScreenWindow || Screen.width != width || Screen.height != height)
                    Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
                return;
            }

            int windowWidth = Mathf.Max(1, PlayerPrefs.GetInt(Pref + "WindowWidth", 960));
            int windowHeight = Mathf.Max(1, PlayerPrefs.GetInt(Pref + "WindowHeight", 600));
            // Leave room for the window frame when returning on a smaller monitor.
            var workArea = monitor.workArea;
            if (workArea.width > 16 && workArea.height > 40)
            {
                windowWidth = Mathf.Min(windowWidth, workArea.width - 16);
                windowHeight = Mathf.Min(windowHeight, workArea.height - 40);
            }
            Screen.SetResolution(windowWidth, windowHeight, FullScreenMode.Windowed);
        }

        void ReleasePreferences()
        {
            if(pipeline != null) pipeline.renderScale = originalScale;
        }

        void OpenOverlay()
        {
            guidePage=false;
            OverlayOpen=true;
            MatchMenuOpen=true;
            openedDuringRound=State.running;
            cursorWasLocked=Cursor.lockState==CursorLockMode.Locked;
            if (tutorial != null) tutorial.SetControls(false);
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }

        void LateUpdate()
        {
            if (Application.isBatchMode) return;
            bool fullscreen = Screen.fullScreen;
            if (!Application.isEditor && fullscreen != wasFullscreen)
            {
                // Alt+Enter also changes the mode, without going through the settings buttons.
                wasFullscreen = fullscreen;
                if (fullscreen) ApplyDisplayMode(true);
                PlayerPrefs.SetInt(Pref + "Fullscreen", fullscreen ? 1 : 0);
            }
            if(!OverlayOpen)return;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }

        void CloseOverlay()
        {
            OverlayOpen=MatchMenuOpen=false;
            bool lockCursor=State.running && (cursorWasLocked || !openedDuringRound);
            Cursor.lockState=lockCursor?CursorLockMode.Locked:CursorLockMode.None;
            Cursor.visible=!lockCursor;
            if (tutorial != null) tutorial.SetControls(true);
            PlayerPrefs.Save();
        }

        static void Fill(Rect area, Color color)
        {
            Color previous=GUI.color;
            GUI.color=color;
            GUI.DrawTexture(area,Texture2D.whiteTexture);
            GUI.color=previous;
        }

        void PrepareOverlayStyles()
        {
            if(overlayTitle!=null)return;
            overlayText=new GUIStyle(GUI.skin.label){font=lobbyFont,fontSize=22,alignment=TextAnchor.MiddleLeft,wordWrap=true};
            overlayText.normal.textColor=Cream;
            overlayCaption=new GUIStyle(overlayText){fontSize=20,fontStyle=FontStyle.Bold};
            overlayCaption.normal.textColor=Gold;
            overlayTitle=new GUIStyle(overlayText){fontSize=42,fontStyle=FontStyle.Bold};
            overlayAction=new GUIStyle(overlayText){fontSize=21,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
        }

        bool PanelButton(Rect area,string label,bool selected=false,Rect? hitArea=null)
        {
            PrepareOverlayStyles();
            Rect target = hitArea ?? area;
            bool hover = GUI.enabled && target.Contains(Event.current.mousePosition);
            bool clicked = GUI.Button(target,GUIContent.none,GUIStyle.none);
            if(Event.current.type != EventType.Repaint)return clicked;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool pressed = hover && GUIUtility.hotControl != 0 && mouse != null && mouse.leftButton.isPressed;
            float depth = pressed ? 2f : Mathf.Min(8f,area.height*.16f);
            Fill(area,Ink);
            Fill(new Rect(area.x+2,area.y+2,area.width-4,area.height-4),new Color(.67f,.56f,.38f));
            Rect face = new Rect(area.x+3,area.y+(pressed?6:3),area.width-6,area.height-depth-(pressed?8:5));
            Color surface = !GUI.enabled ? new Color(.68f,.66f,.60f) : selected ? Gold : hover ? new Color(1f,.85f,.54f) : Cream;
            Fill(face,surface);
            overlayAction.normal.textColor=Ink;
            GUI.Label(face,label,overlayAction);
            return clicked;
        }

        bool LayoutKey(string label, GUIStyle layout, params GUILayoutOption[] options)
        {
            Rect area = GUILayoutUtility.GetRect(new GUIContent(label),layout,options);
            return PanelButton(area,label);
        }

        void DrawOverlay(float width,float height)
        {
            GUI.depth=-100;
            PrepareOverlayStyles();
            Fill(new Rect(0,0,width,height), new Color(.03f,.04f,.05f,.78f));
            GUI.BeginGroup(new Rect((width-866f)*.5f,(height-644f)*.5f,866f,644f));
            Fill(new Rect(0,0,866,644),Ink);
            Fill(new Rect(0,0,866,6),Gold);
            GUI.Label(new Rect(38,20,770,60),guidePage?"How to play":"System settings",overlayTitle);
            if(PanelButton(new Rect(38,96,195,46),"How to play",guidePage))guidePage=true;
            if(PanelButton(new Rect(239,96,195,46),"Settings",!guidePage))guidePage=false;
            if(guidePage) DrawControls(); else DrawPreferences();
            if(PanelButton(new Rect(38,563,222,53),State.running || tutorial != null?"Resume game":"Continue",true))CloseOverlay();
            if((manager.IsListening || State.aborted || joinForm || tutorial != null) && PanelButton(new Rect(284,563,222,53),"Main menu"))ReturnHome();
            if(PanelButton(new Rect(644,563,184,53),"Quit game"))QuitGame();
            GUI.EndGroup();
        }

        void Row(float y,string label,string value)
        {
            GUI.Label(new Rect(38,y,200,42),label,overlayCaption);
            GUI.Label(new Rect(247,y,581,42),value,overlayText);
        }

        void DrawControls()
        {
            if (tutorial != null)
            {
                GUI.Label(new Rect(38,148,790,72),"Make a lettuce and tomato salad with the chef.",overlayText);
                Row(222,"WASD + mouse","Move and look around the teaching kitchen.");
                Row(265,"E","Pick up the vegetable or put it on the board.");
                Row(308,"Left click","Chop three times while standing at the board.");
                Row(351,"E","Lift the chopped pieces, then add them to the bowl.");
                Row(394,"Esc","Pause the lesson or return to the main menu.");
                return;
            }
            GUI.Label(new Rect(38,148,790,72),"Bake the bun, fry the patty, torch the cheese and wash the tomato. Serve all four on your plate to earn a credit.",overlayText);
            Row(222,"WASD + mouse","Move and look around.");
            Row(265,"Space  /  Shift","Jump. Hold Shift and release to dash.");
            Row(308,"LMB  /  1 · 2","Hold LMB to swing. Use 1 or 2 to change weapons.");
            Row(351,"E","Pick up food, lift rivals, cook, or add to your plate.");
            Row(394,"Q","Throw food or rivals. A binned rival returns after 5s.");
            Row(437,"Esc","Open settings or return to play.");
            GUI.Label(new Rect(38,489,790,52),"Choose your ingredient character before the round.",overlayCaption);
        }

        void DrawPreferences()
        {
            GUI.Label(new Rect(38,165,265,44),"Mouse sensitivity",overlayCaption);
            GUI.Label(new Rect(730,165,100,44),MouseSensitivity.ToString("0.00")+"×",overlayText);
            float sensitivity=GUI.HorizontalSlider(new Rect(292,182,408,24),MouseSensitivity,MinSensitivity,MaxSensitivity);
            sensitivity=Mathf.Round(sensitivity*100f)/100f;
            if(!Mathf.Approximately(sensitivity,MouseSensitivity))
            {
                MouseSensitivity=sensitivity;
                PlayerPrefs.SetFloat(Pref+"MouseSensitivity",sensitivity);
            }
            GUI.Label(new Rect(38,219,240,42),"Master volume",overlayCaption);
            GUI.Label(new Rect(730,219,100,42),Mathf.RoundToInt(volume*100)+"%",overlayText);
            float value=GUI.HorizontalSlider(new Rect(292,235,408,24),volume,0,1);
            if(!Mathf.Approximately(value,volume))
            {
                AudioListener.volume=volume=value;
                PlayerPrefs.SetFloat(Pref+"Volume",volume);
            }
            GUI.Label(new Rect(38,271,200,48),"Render quality",overlayCaption);
            for(int i=0;i<DetailNames.Length;i++)
                if(PanelButton(new Rect(239+i*197,271,189,48),DetailNames[i],detail==i))
                {
                    detail=i;
                    if(pipeline!=null)pipeline.renderScale=RenderScales[i];
                    PlayerPrefs.SetInt(Pref+"Detail",i);
                }
            GUI.Label(new Rect(38,348,200,48),"Frame limit",overlayCaption);
            for(int i=0;i<FrameNames.Length;i++)
                if(PanelButton(new Rect(239+i*147,348,139,48),FrameNames[i],frameLimit==i))
                {
                    frameLimit=i;
                    Application.targetFrameRate=FrameLimits[i];
                    PlayerPrefs.SetInt(Pref+"Frames",i);
                }
            GUI.Label(new Rect(38,425,200,48),"Display",overlayCaption);
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && !Application.isEditor;
            for (int i = 0; i < 2; i++)
            {
                bool fullscreen = i == 1;
                if (!PanelButton(new Rect(239+i*197,425,189,48), fullscreen ? "Fullscreen" : "Windowed", Screen.fullScreen == fullscreen))
                    continue;
                if (fullscreen && !Screen.fullScreen)
                {
                    PlayerPrefs.SetInt(Pref + "WindowWidth", Screen.width);
                    PlayerPrefs.SetInt(Pref + "WindowHeight", Screen.height);
                }
                if (fullscreen || Screen.fullScreen)
                    ApplyDisplayMode(fullscreen);
                PlayerPrefs.SetInt(Pref + "Fullscreen", i);
                PlayerPrefs.Save();
            }
            GUI.enabled = previousEnabled;
        }
    }
}
