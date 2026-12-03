using UnityEngine;
using UnityEngine.UI;

namespace KitchenRumble.Pvp
{
    // Coordinates are in a 100-unit dial. Twelve o'clock is the origin of both sweeps.
    public sealed class KitchenEventDial : MaskableGraphic
    {
        public enum Face { Idle, Warning, Event, Extinguish, Respawn, Announcement }
        Face face;
        KitchenEventKind kind;
        float progress;
        Color32 accent;
        static readonly Color32 Ink = new Color32(35, 48, 43, 255);
        static readonly Color32 Cream = new Color32(251, 237, 202, 255);
        public void SetFace(Face mode, KitchenEventKind element, Color32 tint, float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (mode == face && element == kind && tint.Equals(accent) && Mathf.Abs(progress - amount) < .001f) return;
            face = mode;
            kind = element;
            accent = tint;
            progress = amount;
            SetVerticesDirty();
        }

        Vector2 At(Vector2 p) => rectTransform.rect.center + p * (rectTransform.rect.width / 100f);
        void Vertex(VertexHelper v, Vector2 p, Color32 c) => v.AddVert(At(p), c, Vector2.zero);
        static Vector2 Bearing(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        }
        void Arc(VertexHelper v, Vector2 center, float inner, float outer, float sweep, Color32 c, float start=0)
        {
            if (Mathf.Abs(sweep) < .01f) return;
            int n = Mathf.CeilToInt(Mathf.Abs(sweep) / 5f);
            int i = v.currentVertCount;
            for (int k = 0; k <= n; k++)
            {
                Vector2 axis = Bearing(start + sweep * k / n);
                Vertex(v, center + axis * inner, c);
                Vertex(v, center + axis * outer, c);
                if (k == 0) continue;
                int j = i + 2*k;
                v.AddTriangle(j-2, j-1, j);
                v.AddTriangle(j, j-1, j+1);
            }
        }
        void Polygon(VertexHelper v, Color32 c, params Vector2[] points)
        {
            int start = v.currentVertCount;
            foreach (var p in points) Vertex(v,p,c);
            for (int i=2; i<points.Length; i++) v.AddTriangle(start,start+i-1,start+i);
        }
        void Stroke(VertexHelper v, Vector2 a, Vector2 b, float width, Color32 c)
        {
            Vector2 d = b - a;
            var off = new Vector2(-d.y,d.x).normalized * (width*.5f);
            int i = v.currentVertCount;
            Vertex(v,a-off,c); Vertex(v,a+off,c); Vertex(v,b+off,c); Vertex(v,b-off,c);
            v.AddTriangle(i,i+1,i+2);
            v.AddTriangle(i,i+2,i+3);
        }
        void Exclamation(VertexHelper v, Vector2 origin, float scale, Color32 c)
        {
            Polygon(v, c,
                origin + new Vector2(-4f, 17f) * scale,
                origin + new Vector2(4f, 17f) * scale,
                origin + new Vector2(2.6f, -5f) * scale,
                origin + new Vector2(-2.6f, -5f) * scale);
            Arc(v, origin + new Vector2(0f, -13f) * scale, 0, 3.7f * scale, 360, c);
        }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            Vector2 center = Vector2.zero;
            if (face == Face.Announcement)
            {
                Arc(v, center, 0, 49, 360, Ink);
                Arc(v, center, 41, 46, 360, accent);
                Exclamation(v, center, 1.65f, Cream);
                return;
            }
            bool qte = face == Face.Extinguish;
            Arc(v, center, 0, 49, 360, qte ? new Color32(22,30,29,208) : Ink);
            Arc(v, center, 46, 48, 360, qte ? Color.white : Cream);
            Arc(v, center, 37, 43, 360, new Color32(94,105,91,255));
            if (face != Face.Idle)
                Arc(v, center, 37, 43, (face == Face.Warning ? -360 : 360)*progress, qte ? Color.white : accent);
            if (qte) return;
            // Keep the markers out of the icon and number's shared reading area.
            for (int i=0; i<12; i++)
            {
                var direction = Bearing(i * 30);
                Stroke(v, direction * (i % 3 == 0 ? 32f : 34f), direction * 35f, 1.3f, Cream);
            }
            if (face == Face.Respawn) return;
            if (face == Face.Idle)
            {
                Exclamation(v, center, 1f, Cream);
                return;
            }
            Vector2 at = new Vector2(0,13);
            if (face == Face.Warning)
            {
                Exclamation(v, at, .62f, accent);
                return;
            }
            switch (kind)
            {
                case KitchenEventKind.Flood:
                    Polygon(v,accent,at+new Vector2(0,12),at+new Vector2(-7,0),at+new Vector2(7,0));
                    Arc(v,at,0,7,180,accent,90);
                    break;
                case KitchenEventKind.PanFire:
                    Polygon(v,accent,at+new Vector2(-8,-4),at+new Vector2(-7,5),at+new Vector2(-3,1),at+new Vector2(1,12),at+new Vector2(8,2),at+new Vector2(9,-4),at+new Vector2(3,-8),at+new Vector2(-3,-8));
                    Polygon(v,Cream,at+new Vector2(-3,-6),at+new Vector2(1,2),at+new Vector2(4,-6));
                    break;
                case KitchenEventKind.HauntedBin:
                    Polygon(v,accent,at+new Vector2(-7,5),at+new Vector2(7,5),at+new Vector2(5,-8),at+new Vector2(-5,-8));
                    Stroke(v,at+new Vector2(-10,7),at+new Vector2(9,9),2.5f,accent);
                    Stroke(v,at+new Vector2(-4,2),at+new Vector2(-1,0),1.6f,Ink);
                    Stroke(v,at+new Vector2(4,2),at+new Vector2(1,0),1.6f,Ink);
                    break;
                case KitchenEventKind.LowGravity:
                    for(int i=0;i<2;i++)
                    {
                        var tip=at+Vector2.up*(6-8*i);
                        Stroke(v,tip+new Vector2(-8,-6),tip,3,accent);
                        Stroke(v,tip,tip+new Vector2(8,-6),3,accent);
                    }
                    break;
                case KitchenEventKind.Ice:
                    for(int i=0;i<6;i++)
                    {
                        Vector2 axis=Bearing(i*60), side=new Vector2(-axis.y,axis.x);
                        Stroke(v,at,at+axis*10,1.8f,accent);
                        Stroke(v,at+axis*4,at+axis*7+side*3,1.5f,accent);
                        Stroke(v,at+axis*4,at+axis*7-side*3,1.5f,accent);
                    }
                    break;
            }
        }
    }
}
