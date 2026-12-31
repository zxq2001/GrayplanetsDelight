using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UI;

namespace GrayplanetsDelight;

// The open fingers in the stock wrench pose are part of the same sprite as the tool.
// Clip the live sprite around its handle. Cache the grip edges and the small
// unobserved part of the handle once per coat variant.
internal sealed class DessertGrip : Image
{
    const int Width=256,Height=630,Top=120,Bottom=266,Handle=68;
    internal sealed class Aperture
    {
        internal readonly List<(int y,int left,int right)> Rows=new();
        internal List<(int x,int y,Color32 color)> Missing;
        internal bool Valid;
    }
    static readonly ConditionalWeakTable<Texture2D,Aperture> masks=new();
    Aperture mask;

    internal bool Hold(Sprite idle)
    {
        if(mask!=null)return true;
        if(!idle||!idle.texture||idle.texture.width!=Width||idle.texture.height!=Height)return false;
        var edges=masks.GetValue(idle.texture,Measure);
        if(!edges.Valid)return false;
        mask=edges;
        sprite=idle;
        SetVerticesDirty();
        return true;
    }

    internal static Aperture HandleShape(Texture2D texture)
    {
        if(!texture||texture.width!=Width||texture.height!=Height)return null;
        var aperture=masks.GetValue(texture,Measure);
        return aperture.Valid?aperture:null;
    }

    static Aperture Measure(Texture2D texture)
    {
        const int span=136,lines=Bottom-Top;
        var edges=new Aperture();
        var previous=RenderTexture.active;
        RenderTexture rt=null;
        Texture2D sample=null;
        try{
            rt=RenderTexture.GetTemporary(Width,Height,0,RenderTextureFormat.ARGB32);
            Graphics.Blit(texture,rt);
            RenderTexture.active=rt;
            sample=new Texture2D(span,lines,TextureFormat.RGBA32,false);
            sample.ReadPixels(new Rect(0,Height-Bottom,span,lines),0,0,false);
            var pixels=sample.GetPixels32();
            // The fingers and outline are black and white. Search outwards
            // from the metal shaft until the first skin or outline texel.
            bool Finger(int offset){
                var c=pixels[offset];
                return c.a>64 && (c.r>230 || (c.r<12&&c.g<12&&c.b<12));
            }
            int lastLeft=-1,lastRight=-1,openRows=0;
            for(int y=Top;y<Bottom;y++){
                int row=(Bottom-1-y)*span,l=Handle,r=Handle;
                while(l>0&&!Finger(row+l-1))l--;
                while(r<span&&!Finger(row+r))r++;
                // Off-white fringe of the outlined fingertips in the idle pose.
                if(y>=151&&r<span&&r>Handle&&pixels[row+r-1].r>=218)r--;
                if(l>0&&r<span&&r-l>10)openRows++;
                if(l==lastLeft&&r==lastRight)continue;
                edges.Rows.Add((y,l,r));lastLeft=l;lastRight=r;
            }
            edges.Valid=openRows>=60;
            if(edges.Valid)edges.Missing=WrenchInlay.Shade(edges.Rows,(x,y)=>pixels[(Bottom-1-y)*span+x]);
        }catch(Exception ex){
            Plugin.Trace("Could not measure wrench grip: "+ex.Message);
        }finally{
            RenderTexture.active=previous;
            if(rt)RenderTexture.ReleaseTemporary(rt);
            if(sample)Destroy(sample);
        }
        return edges;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        if(mask==null){base.OnPopulateMesh(mesh);return;}
        mesh.Clear();
        var bounds=rectTransform.rect;
        void Band(float x0,float y0,float x1,float y1,bool palm=false){
            if(x0>=x1||y0>=y1)return;
            int start=mesh.currentVertCount;
            void Corner(float x,float y){
                var uv=new Vector2(x/Width,1-y/Height);
                var point=bounds.min+Vector2.Scale(uv,bounds.size);
                // Under the curled fingers the handle would leave a hole in
                // the palm. Continue the palm surface behind that section.
                mesh.AddVert(point,color,palm?new Vector2(80f/Width,1-278f/Height):uv);
            }
            Corner(x0,y0);Corner(x1,y0);Corner(x1,y1);Corner(x0,y1);
            mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start,start+2,start+3);
        }
        Band(44,229,94,Bottom,true);
        for(int i=0;i<mask.Rows.Count;i++){
            var row=mask.Rows[i];
            int end=i+1<mask.Rows.Count?mask.Rows[i+1].y:Bottom;
            Band(0,row.y,row.left,end);
            if(row.right<136)Band(row.right,row.y,Width,end);
        }
        Band(0,Bottom,Width,Height);
    }
}
