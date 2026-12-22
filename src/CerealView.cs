using UnityEngine;
using UnityEngine.UI;
using static GrayplanetsDelight.WrapGuide;

namespace GrayplanetsDelight;

internal sealed partial class KitchenView
{
    readonly CerealGraphic cerealArt;
    internal void Pour(CerealPath p)
    {
        cerealArt.SetVerticesDirty();
        paw.sprite=GripSprite(hands.Stump);
        var r=paw.rectTransform;
        r.pivot=hands.Stump?StumpPivot:new Vector2(.24f,.82f);
        r.sizeDelta=new Vector2(110,271)*(1.27f*WrapPath.Scale);
        r.localRotation=native.rectTransform.localRotation*Quaternion.Euler(0,0,65);
        r.anchoredPosition=WrapPath.Screen(p.Grip);
        hint.text=p.Hint;
    }
}

internal sealed class CerealGraphic : MaskableGraphic
{
    internal CerealPath Path;
    static Color Gray(float g)=>new(g,g,g,1);
    static void Quad(VertexHelper m,Vector2 a,Vector2 b,Vector2 c,Vector2 d,float g)
    {
        int k=m.currentVertCount;
        var tint=Gray(g);
        m.AddVert(WrapPath.Screen(a),tint,Vector2.zero);m.AddVert(WrapPath.Screen(b),tint,Vector2.zero);
        m.AddVert(WrapPath.Screen(c),tint,Vector2.zero);m.AddVert(WrapPath.Screen(d),tint,Vector2.zero);
        m.AddTriangle(k,k+1,k+2);m.AddTriangle(k,k+2,k+3);
    }
    internal Vector2 Box(float x,float y)
    {
        float angle=Path.Angle*Mathf.Deg2Rad,s=Mathf.Sin(angle),c=Mathf.Cos(angle);
        return Path.Mouth+1.08f*new Vector2(x*c+y*s,y*c-x*s);
    }
    void Carton(VertexHelper m)
    {
        void Rect(float x,float y,float w,float h,float g)=>
            Quad(m,Box(x,y),Box(x+w,y),Box(x+w,y+h),Box(x,y+h),g);
        Quad(m,Box(0,0),Box(45,0),Box(52,15),Box(4,15),.75f);
        Quad(m,Box(4,15),Box(17,3),Box(42,3),Box(52,15),.88f);
        Rect(4,15,48,102,.98f);Rect(5,16,46,100,.87f);
        Rect(44,35,7,80,.77f);Rect(6,36,3,78,.94f);
        for(int j=0;j<5;j++)for(int k=0;k<2;k++)Rect(5+j*9,16+k*9,9,9,(k+j)%2==0?.4f:.67f);
        Rect(2,-2,44,5,.35f);Rect(2,-2,44,1.4f,1);Rect(-2,0,7,4,.95f);
        Line(m,Box(3,15),Box(18,4),2,Gray(.4f));
        Rect(8,39,4,33,.2f);Rect(9,71-31*Path.Stock/3,2,31*Path.Stock/3,1);
    }
    static readonly float[] noise=Seed();
    static float[] Seed(){
        var rng=new System.Random(871);var a=new float[540];
        for(int i=0;i<a.Length;i++)a[i]=(float)rng.NextDouble();
        return a;
    }
    void Bowl(VertexHelper m,int index)
    {
        var b=Path.Bowls[index];
        float x=CerealPath.Center(index),t=Path.Time,h=b.Surface;
        float Wave(float u){
            float r=(u-b.Hit)/7;
            return h+b.Wave*u/40+Mathf.Sin(u*.23f-t*11)*(.28f+1.5f*b.Impact)+b.Impact*3*Mathf.Exp(-r*r);
        }
        // Vertical strips clip the wave at the curved inner wall.
        Vector2 Edge(float u)=>new(x+u,260+52*Mathf.Sqrt(Mathf.Max(0,1-u*u/(43*43))));
        Vector2 Level(float u,Vector2 edge)=>new(x+u,Mathf.Clamp(Wave(u),260,edge.y));
        Vector2 outer=new(x-47,258);
        for(int i=1;i<=48;i++){
            float angle=Mathf.PI*i/48;
            var end=new Vector2(x-47*Mathf.Cos(angle),258+59*Mathf.Sin(angle));
            Quad(m,new Vector2(outer.x,258),new Vector2(end.x,258),end,outer,.48f);
            Line(m,outer,end,1.7f,Gray(.94f));outer=end;
        }
        for(int u=-43;u<43;u+=2){
            var a=Edge(u);var z=Edge(u+2);
            Quad(m,new Vector2(a.x,260),new Vector2(z.x,260),z,a,.12f);
            if(b.Amount<=0)continue;
            var left=Level(u,a);var right=Level(u+2,z);
            Quad(m,left,right,z,a,.87f);
            if(left.y<a.y && right.y<z.y)Line(m,left,right,1.6f,Color.white);
        }
        for(int j=0;j<36;j++){
            int n=index*180+j*5;
            float u=noise[n]*55-27.5f+b.Impact*2*Mathf.Sin(j+t*3);
            float y=300+noise[n+1]*11-5+2*Mathf.Cos(u*.2f);
            if(j<11*b.Amount*4 && j<11)y=Wave(u)+noise[n+1]*11-5;
            else if(y>=Wave(u)&&b.Amount>0)continue;
            if(y>Edge(u).y-3||y<262)continue;
            float turn=noise[n+2]*2-1+Mathf.Sin(j+5*t)*b.Impact*.4f;
            var dir=new Vector2(Mathf.Cos(turn),Mathf.Sin(turn));
            var at=new Vector2(x+u,y);var half=dir*(2+noise[n+3]*2);
            Line(m,at-half,at+half,4.5f,Gray(.25f));
            Line(m,at-half,at+half,3,Gray(.46f+.29f*noise[n+4]));
            Line(m,at-2*dir,at+dir,.85f,Gray(.9f));
        }
        Line(m,new Vector2(x-47,258),new Vector2(x+47,258),4,Gray(.68f));
        Line(m,new Vector2(x-47,256),new Vector2(x+47,256),1,Color.white);
    }
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();if(Path==null)return;
        for(int i=0;i<3;i++)Bowl(m,i);
        var milk=Gray(.94f);
        for(int i=0;i<Path.Stream.Count;i++){
            var d=Path.Stream[i];
            if(i>0){
                var prev=Path.Stream[i-1];
                if(d.Born-prev.Born<.014f&&(d.Pos-prev.Pos).sqrMagnitude<121)
                    Line(m,d.Pos,prev.Pos,2*d.Radius,milk);
            }
            Dot(m,d.Pos,d.Radius,milk);
        }
        foreach(var d in Path.Spray)Dot(m,d.Pos,d.Radius*(1-(Path.Time-d.Born)/.36f),Color.white);
        Carton(m);
    }
}