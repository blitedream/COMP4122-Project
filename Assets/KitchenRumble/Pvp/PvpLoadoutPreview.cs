using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace KitchenRumble.Pvp
{
    // Render the lobby's authored character meshes and face with the selected in-game weapon.
    public sealed class PvpLoadoutPreview : MonoBehaviour
    {
        static readonly string[] Names = { "bun", "steak", "cheese", "tomato" };
        const int Layer = 8;
        int shownRole = -1, shownWeapon = -1, requestedRole = -1, requestedWeapon;
        int lastRequestFrame = -5;
        float lastRendered, celebrateAt = -10;
        GameObject stage;
        Transform pose, grip;
        Vector3 gripHome;
        Camera previewCamera;
        Text expression;
        FoodFace faceStyle;
        RenderTexture portrait;

        public Texture Show(int role, int weapon)
        {
            requestedRole=role; requestedWeapon=weapon;
            lastRequestFrame=Time.frameCount;
            return portrait;
        }

        public void Celebrate() => celebrateAt = Time.unscaledTime;

        void LateUpdate()
        {
            if (Time.frameCount - lastRequestFrame > 2 || requestedRole < 0)
            {
                if (stage != null) ReleaseStage();
                return;
            }
            bool changed = requestedRole != shownRole || requestedWeapon != shownWeapon;
            if (changed || stage == null)
            {
                bool switching = stage != null;
                ReleaseStage();
                BuildStage(requestedRole,requestedWeapon);
                if (stage == null) return;
                if (switching) Celebrate();
            }

            float now = Time.unscaledTime;
            if (!changed && now-lastRendered < 1f/30f) return;
            lastRendered = now;
            float t = Mathf.Clamp01((now-celebrateAt)/.64f);
            float leap = Mathf.Sin(t*Mathf.PI);
            float beat = Mathf.Sin(now*3.4f);
            pose.localPosition = Vector3.up * (.018f*beat + .20f*leap);
            pose.localScale = new Vector3(1f-.014f*beat,1f+.025f*beat,1f);
            pose.localRotation = Quaternion.Euler(0,Mathf.Sin(now*1.3f)*5f,leap*-7f);
            var restRotation = Quaternion.Euler(6,-10,42+beat*3);
            PvpWeaponMotion.Sample(shownWeapon, t, false, out var offset, out var rotation);
            grip.localPosition = gripHome + restRotation * offset;
            grip.localRotation = restRotation * rotation;
            if (expression != null && faceStyle != null)
                expression.text = t < .78f ? faceStyle.jump : Mathf.Repeat(now+shownRole*.4f,3.2f)<.15f ? faceStyle.blink : faceStyle.idle;
            Canvas.ForceUpdateCanvases();
            previewCamera.Render();
        }

        void BuildStage(int role, int weapon)
        {
            var cast = GameObject.Find("大厅人物");
            if (cast == null) return;
            Transform source = null;
            foreach (Transform actor in cast.transform)
                if (actor.name.IndexOf(Names[role], StringComparison.OrdinalIgnoreCase) >= 0) {source=actor;break;}
            if (source == null) return;
            var face = source.GetComponentInChildren<Canvas>();
            if (face == null) return;
            if (portrait == null)
            {
                portrait = new RenderTexture(640, 400, 24, RenderTextureFormat.ARGB32);
                portrait.name = "Loadout portrait";
                portrait.antiAliasing = 2;
                portrait.Create();
            }

            stage = new GameObject("Loadout photo");
            stage.transform.position = new Vector3(120, 20, 120);
            pose = new GameObject("Pose").transform;
            pose.SetParent(stage.transform, false);
            var actorRoot = new GameObject("Chef");
            actorRoot.transform.SetParent(pose, false);
            var rotation = Quaternion.Inverse(face.transform.rotation);
            foreach (var original in source.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = original.GetComponent<MeshFilter>();
                if (!original.enabled || filter == null || filter.sharedMesh == null) continue;
                var part = new GameObject(original.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.layer = Layer;
                part.transform.SetParent(actorRoot.transform, false);
                SetPose(part.transform, original.transform, source.position, rotation);
                part.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = part.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = original.sharedMaterials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            var bounds = MeshBounds(actorRoot);
            var card = Instantiate(face.gameObject, actorRoot.transform);
            foreach (var child in card.GetComponentsInChildren<Transform>(true)) child.gameObject.layer=Layer;
            SetPose(card.transform, face.transform, source.position, rotation);
            expression = card.GetComponentInChildren<Text>();
            faceStyle = source.GetComponentInParent<FoodFace>() ?? source.GetComponentInChildren<FoodFace>();
            float scale = 1.14f / Mathf.Max(.001f, Mathf.Max(bounds.size.x, bounds.size.y));
            actorRoot.transform.localScale = Vector3.one * scale;
            actorRoot.transform.localPosition = -(bounds.center-stage.transform.position)*scale;

            var weaponRoot = new GameObject("Grip");
            grip = weaponRoot.transform;
            grip.SetParent(pose,false);
            weaponRoot.transform.localPosition = new Vector3(bounds.extents.x*scale*.83f,-.16f,-bounds.extents.z*scale*.72f);
            gripHome = grip.localPosition;
            weaponRoot.transform.localRotation = Quaternion.Euler(6,-10,42);
            var model = PvpWeaponCatalog.CreateModel(weapon, weaponRoot.transform);
            if (model != null)
                foreach (var child in weaponRoot.GetComponentsInChildren<Transform>(true)) child.gameObject.layer=Layer;

            Bounds framing=MeshBounds(stage);
            var cameraObject = new GameObject("Loadout camera",typeof(Camera));
            cameraObject.transform.SetParent(stage.transform,false);
            var cam=cameraObject.GetComponent<Camera>();
            cam.enabled=false;
            cam.orthographic=true;
            cam.aspect=(float)portrait.width/portrait.height;
            cam.orthographicSize=Mathf.Max(framing.extents.y+.19f, (framing.extents.x+.10f)/cam.aspect)*1.15f;
            cam.nearClipPlane=.05f;
            cam.farClipPlane=12;
            cam.cullingMask=1<<Layer;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color32(241,224,187,255);
            cam.allowHDR=false;
            cam.transform.position=framing.center+Vector3.up*.08f+Vector3.back*5f;
            cam.transform.rotation=Quaternion.identity;
            cam.targetTexture=portrait;
            var worldCanvas=card.GetComponent<Canvas>();
            worldCanvas.worldCamera=cam;
            previewCamera=cam;
            shownRole=role;shownWeapon=weapon;
        }

        static void SetPose(Transform copy, Transform source, Vector3 origin, Quaternion rotation)
        {
            copy.localPosition=rotation*(source.position-origin);
            copy.localRotation=rotation*source.rotation;
            copy.localScale=source.lossyScale;
        }

        static Bounds MeshBounds(GameObject root)
        {
            var renderers=root.GetComponentsInChildren<MeshRenderer>();
            if(renderers.Length==0) return new Bounds(root.transform.position,Vector3.one);
            var bounds=renderers[0].bounds;
            for(int i=1;i<renderers.Length;i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        void ReleaseStage()
        {
            if (stage == null) return;
            previewCamera.targetTexture = null;
            stage.SetActive(false);
            Destroy(stage);
            stage = null;
            shownRole = shownWeapon = -1;
        }

        void OnDestroy()
        {
            ReleaseStage();
            if (portrait != null) {portrait.Release();Destroy(portrait);}
        }
    }
}
