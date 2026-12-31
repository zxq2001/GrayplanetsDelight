using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GrayplanetsDelight;

// Keep each visible run of the equipped game's idle wrench at its own UVs.
// Both the jaw and the exposed steel between the fingers render at 1:1.
internal sealed class MountedWrench:RawImage
{
    internal IReadOnlyList<(int y,int left,int right)> Edges;
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if(Edges==null)return;
        void Row(int l,int r,int top,int bottom){
            if(l>=r)return;
            int start=mesh.currentVertCount;
            void Corner(int x,int y)=>mesh.AddVert(new Vector3(x-128,315-y),color,
                new Vector2(x/256f,1-y/630f));
            Corner(l,top);Corner(r,top);Corner(r,bottom);Corner(l,bottom);
            mesh.AddTriangle(start,start+1,start+2);
            mesh.AddTriangle(start,start+2,start+3);
        }
        Row(0,256,0,Edges[0].y);
        for(int i=0;i<Edges.Count;i++){
            var (y,l,r)=Edges[i];
            Row(l,r,y,i+1<Edges.Count?Edges[i+1].y:266);
        }
    }
}

// No complete tool texture is stored. Shade only the gaps under the fingers
// in the two native 256 x 630 grip variants, in the same space as the arm.
internal sealed class WrenchInlay:MaskableGraphic
{
    internal List<(int x,int y,Color32 color)> Pixels;
    internal static List<(int,int,Color32)> Shade(IReadOnlyList<(int y,int left,int right)> rows,Func<int,int,Color32> at)
    {
        var pixels=new List<(int,int,Color32)>(1800);
        int band=0;
        for(int y=151;y<=252;y++){
            while(band+1<rows.Count && rows[band+1].y<=y)band++;
            var (_,l,r)=rows[band];
            float t=InverseLerp(151,230,y);
            int left=y<160?49:y<211?50:49;
            int right=RoundToInt(95-SmoothStep(0,1,t)-.039f*Pow(Max(0,y-241),2));
            // The pale edge and the inset groove reappear below the thumb.
            for(int x=left;y<229&&x<Min(l,64);x++){
                float u=(x-left)/(61f-left);
                int upper=RoundToInt(50+11*u),lower=RoundToInt(49+12*u);
                Color c=y<183
                    ?Color.Lerp(at(upper,149),at(upper,183),SmoothStep(0,1,InverseLerp(166,183,y)))
                    :Color.Lerp(at(upper,183),at(lower,230),SmoothStep(0,1,InverseLerp(183,229,y)));
                if(x==left)c=at(49,230);
                pixels.Add((x,y,c));
            }
            // Follow the dark outside bevel down the shaft and round it
            // toward the visible rim of the heel.
            for(int x=Max(77,r);x<=right;x++){
                int border=RoundToInt(86+SmoothStep(0,1,t)-.065f*Pow(Max(0,y-241),2));
                int salt=x*1597+y*3137+x*y*7;
                Color c;
                if(x>=right-1)c=at(94,149);
                else if(x>border)c=at(88+salt%3,147+salt%4);
                else if(x>=border-1)c=at(86,148);
                else{
                    float bevel=InverseLerp(border-1,border-6,x);
                    c=Color.Lerp(at(84,144),at(80,149),bevel);
                    // Feather the cast light next to the hand without extending
                    // the hot fringe along the rest of the bevel.
                    if(r>=78)c=Color.Lerp(c,at(r-1,y),.82f*bevel*Exp(-.56f*(x-r)));
                }
                pixels.Add((x,y,c));
            }
        }
        return pixels;
    }
    protected override void OnPopulateMesh(VertexHelper mesh){
        mesh.Clear();
        if(Pixels==null)return;
        foreach(var (x,y,tint) in Pixels){
            int i=mesh.currentVertCount;
            int l=x-128,top=315-y;
            mesh.AddVert(new Vector3(l,top),tint,Vector2.zero);
            mesh.AddVert(new Vector3(l+1,top),tint,Vector2.zero);
            mesh.AddVert(new Vector3(l+1,top-1),tint,Vector2.zero);
            mesh.AddVert(new Vector3(l,top-1),tint,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
        }
    }
}
