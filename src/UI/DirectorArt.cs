using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorusMod.UI
{
    internal enum Mark
    {
        Eye, Wing, Gear, Back, Down, Plane, Target, Factory, Flag, Find, Filter, Star, Favorite,
        History, Layers, Compass, Formation, Case, Mouse, Tick, Dot, Close, Info
    }

    // A single monochrome atlas of original line drawings. No fonts, files or web requests.
    internal static class DirectorArt
    {
        const int Cell = 68;
        private static Texture2D atlas;
        private static readonly Dictionary<Mark, Rect> uv = new Dictionary<Mark, Rect>();

        internal static void Clear()
        {
            if (atlas != null) UnityEngine.Object.Destroy(atlas);
            atlas = null;
            uv.Clear();
        }

        internal static void Draw(Mark mark, Rect box, Color tint)
        {
            if (Event.current.type != EventType.Repaint || box.width <= 0 || box.height <= 0) return;
            if (atlas == null) Build();
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(box, atlas, uv[mark], true);
            GUI.color = old;
        }

        internal static bool Button(Rect box, Mark mark, string tip, bool active = false, float size = 21)
        {
            bool hit = GUI.Button(box, new GUIContent("", tip), GUIStyle.none);
            Draw(mark, new Rect(box.center.x - size/2, box.center.y - size/2, size, size),
                active || box.Contains(Event.current.mousePosition) ? HorusTheme.Accent : HorusTheme.TextHi);
            return hit;
        }

        private static void Build()
        {
            var marks = (Mark[])Enum.GetValues(typeof(Mark));
            int width = Cell * 6, height = Cell * ((marks.Length + 5) / 6);
            atlas = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[width*height];
            foreach (Mark m in marks)
            {
                int x0 = ((int)m%6)*Cell+2, y0 = ((int)m/6)*Cell+2;
                uv[m] = new Rect((float)x0/width,(float)y0/height,64f/width,64f/height);
                void Ink(int x, int y, float a)
                {
                    int i = x0+x+(y0+63-y)*width;
                    byte b = (byte)(Mathf.Clamp01(a)*255);
                    if (b > pixels[i].a) pixels[i] = new Color32(255,255,255,b);
                }
                void Line(float x, float y, float u, float v, float radius = .82f)
                {
                    float dx=u-x, dy=v-y, len=Mathf.Max(.00001f,dx*dx+dy*dy);
                    for(int j=Math.Max(0,(int)((Math.Min(y,v)-radius-1)*3.2f)); j<64 && j<(Math.Max(y,v)+radius+1)*3.2f; j++)
                    for(int i=Math.Max(0,(int)((Math.Min(x,u)-radius-1)*3.2f)); i<64 && i<(Math.Max(x,u)+radius+1)*3.2f; i++)
                    {
                        float px=(i+.5f)/3.2f-x, py=(j+.5f)/3.2f-y;
                        float t=Mathf.Clamp01((px*dx+py*dy)/len);
                        px-=t*dx; py-=t*dy;
                        Ink(i,j,.5f+3.2f*(radius-Mathf.Sqrt(px*px+py*py)));
                    }
                }
                void Path(params float[] p)
                {
                    for (int i=2;i<p.Length;i+=2) Line(p[i-2],p[i-1],p[i],p[i+1]);
                }
                void Fill(params float[] p)
                {
                    for(int j=0;j<64;j++) for(int i=0;i<64;i++)
                    {
                        float x=(i+.5f)/3.2f, y=(j+.5f)/3.2f;
                        bool inside=false;
                        for (int k=0,h=p.Length-2;k<p.Length;h=k,k+=2)
                            if ((p[k+1]>y)!=(p[h+1]>y) && x < (p[h]-p[k])*(y-p[k+1])/(p[h+1]-p[k+1])+p[k])
                                inside=!inside;
                        if (inside) Ink(i,j,1);
                    }
                }
                void Arc(float x, float y, float radius, int from = 0, int to = 360)
                {
                    float u=x+radius*Mathf.Cos(from*Mathf.Deg2Rad), v=y+radius*Mathf.Sin(from*Mathf.Deg2Rad);
                    for(int i=from+10;i<=to;i+=10)
                    {
                        float a=x+radius*Mathf.Cos(i*Mathf.Deg2Rad), b=y+radius*Mathf.Sin(i*Mathf.Deg2Rad);
                        Line(u,v,a,b); u=a; v=b;
                    }
                }
                switch(m)
                {
                    case Mark.Wing:
                        Fill(0,20,6,4,20,1,15,6,6,9);
                        Fill(4,13,15,8,8,19); Line(8,12,8,12,1.8f); break;
                    case Mark.Eye: Path(1,10,5,5,10,3,15,5,19,10,15,15,10,17,5,15,1,10); Arc(10,10,3); break;
                    case Mark.Gear:
                        Arc(10,10,3.5f); Arc(10,10,7.4f);
                        for(int k=0;k<10;k++){float u=Mathf.Cos(k*.62832f),v=Mathf.Sin(k*.62832f);Line(10+7*u,10+7*v,10+9*u,10+9*v,1.2f);} break;
                    case Mark.Back: Path(13,3,6,10,13,17); break;
                    case Mark.Down: Path(4,7,10,13,16,7); break;
                    case Mark.Plane: Path(10,1,11.5f,3,11.5f,8,19,13,19,15,11,12,11,16,13,18,13,19,10,18,7,19,7,18,9,16,9,12,1,15,1,13,8.5f,8,8.5f,3,10,1); break;
                    case Mark.Target: Arc(10,10,7); Path(1,10,5,10);Path(15,10,19,10);Path(10,1,10,5);Path(10,15,10,19);break;
                    case Mark.Factory: Path(2,17,2,9,8,5,8,9,14,5,14,9,16,9,16,3,19,3,19,17,2,17); for(int k=5;k<16;k+=4) Line(k,13,k,14);break;
                    case Mark.Flag: Line(3,2,3,19);Fill(3,2,8,1,14,3,18,2,18,13,13,14,8,12,3,13);break;
                    case Mark.Find: Arc(8,8,6.5f);Line(13,13,19,19);break;
                    case Mark.Filter: for(int i=0;i<3;i++){int y=4+i*6,x=i==1?7:13; Line(1,y,x-3,y); Line(x,y-2,x,y+2); Line(x,y,19,y);}break;
                    case Mark.Favorite: case Mark.Star:
                        float[] star={10,1,13,7,19,8,14.5f,12.5f,16,19,10,16,4,19,5.5f,12.5f,1,8,7,7,10,1};
                        Path(star); if(m==Mark.Favorite) Fill(star); break;
                    case Mark.History: Arc(10,10,8,-140,120); Path(1,2,1,7,6,7); Path(10,5,10,10,14,12); break;
                    case Mark.Layers: Path(1,7,10,2,19,7,10,12,1,7);Path(1,11,10,16,19,11);Path(1,14,10,19,19,14);break;
                    case Mark.Compass: Arc(10,10,9);Path(14,5,11,12,6,15,9,8,14,5);break;
                    case Mark.Formation: Arc(10,5,2.5f); Arc(4,15,2.5f); Arc(16,15,2.5f);break;
                    case Mark.Case: Path(2,6,18,6,18,18,2,18,2,6);Path(7,6,7,3,13,3,13,6);Line(2,10,18,10);Line(10,10,10,12);break;
                    case Mark.Mouse: Arc(10,7,6,180,360);Arc(10,13,6,0,180);Line(4,7,4,13);Line(16,7,16,13);Line(10,1,10,9);Line(4,9,16,9);break;
                    case Mark.Tick: Fill(1,4,19,4,10,16);break;
                    case Mark.Dot: Line(10,10,10,10,9);break;
                    case Mark.Close: Line(4,4,16,16);Line(4,16,16,4);break;
                    case Mark.Info: Arc(10,10,8);Line(10,6,10,6,1);Line(10,10,10,14);break;
                }
            }
            atlas.SetPixels32(pixels);
            atlas.Apply(false,true);
        }
    }
}
