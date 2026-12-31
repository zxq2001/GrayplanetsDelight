using System;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
namespace GrayplanetsDelight;

// Bend the ribbed strip along the path of the falling cream. The head lands
// on the last delivered sample, not the cursor's current position.
internal sealed class CreamJet : MaskableGraphic
{
    internal Texture texture;
    public override Texture mainTexture=>texture;
    Vector2 from,to;
    float open,cut,radius,curl,phase;
    internal void Flow(Vector2 start,Vector2 end,float fed,float released,float width,float bend,float time)
    {
        from=start;to=end;open=fed;cut=released;radius=width;curl=bend;phase=time;
        SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if(open<=0||cut>=1||radius<=0)return;
        for(int i=0;i<=28;i++){
            float t=Lerp(cut,open,i/28f);
            var c=Vector2.Lerp(from,to,t);
            // Even when pulling a fold sideways the neck leaves the die vertically.
            float bend=InverseLerp(.19f,1,t);
            c.x=from.x+(to.x-from.x)*bend*bend+curl*Sin(bend*PI)*bend;
            float r=radius*(1+.025f*Sin(phase*19-t*9)+.12f*t)*(1-.75f*cut);
            if(open<.99f&&i>25)r*=Sqrt((28-i)/3f);
            int n=mesh.currentVertCount;
            for(int side=-1;side<=1;side+=2)
                mesh.AddVert(c+Vector2.right*r*side,Color.white,new Vector2(side>0?1:0,1-.93f*t));
            if(i>0){mesh.AddTriangle(n-2,n-1,n);mesh.AddTriangle(n,n-1,n+1);}
        }
    }
}

internal sealed class IceGraphic:MaskableGraphic
{
    internal Texture frost;
    internal CrushedIce Ice;
    internal SoftServe Cream;
    internal bool Powder,Pouring;
    internal ServingPose Bowl;
    public override Texture mainTexture=>Powder?frost:base.mainTexture;
    static Color Gray(float v,float a=1)=>new(v,v,v,a);
    static Vector2 Screen(Vector2 p)=>KitchenView.Cold(p.x,p.y+314);
    static void Line(VertexHelper m,Vector2 a,Vector2 b,float w,Color c)
    {
        var v=b-a;
        var side=new Vector2(v.y,-v.x).normalized*w*.5f;
        int i=m.currentVertCount;
        m.AddVert(a-side,c,Vector2.zero);m.AddVert(a+side,c,Vector2.zero);
        m.AddVert(b+side,c,Vector2.zero);m.AddVert(b-side,c,Vector2.zero);
        m.AddTriangle(i,i+1,i+2);m.AddTriangle(i,i+2,i+3);
    }
    static void Ring(VertexHelper m,Vector2 at,float r,bool dashed)
    {
        Vector2 previous=at+Vector2.right*r;
        for(int i=1;i<=36;i++){
            float a=i*(PI/18);var next=at+new Vector2(Cos(a),Sin(a))*r;
            if(!dashed||i%6<4){
                Line(m,previous,next,5,Gray(.07f));
                Line(m,previous,next,2.4f,Color.white);
            }
            previous=next;
        }
    }
    static void Face(VertexHelper m,CrushedIce.Plate q,bool powder)
    {
        int start=m.currentVertCount;
        if(powder){
            var snow=Gray(1-q.Wet*.55f);
            foreach(var p in q.Edges)m.AddVert(Screen(p),snow,new Vector2(.5f+p.x/448,.5f-p.y/316));
            for(int i=2;i<q.Edges.Count;i++)m.AddTriangle(start,start+i-1,start+i);
            return;
        }
        float fade=Clamp01(q.Crushed/.13f);
        float scale=(1-fade)*(1-.4f*Clamp01(q.Work));
        float u=Cos(q.Angle)*scale,v=Sin(q.Angle)*scale;
        var tint=Gray(.35f+Round(q.Shade*2)*.085f,1-fade);
        var center=q.Position;
        Vector2 Project(Vector2 p)=>Screen(new Vector2(
            Clamp(center.x+p.x*u-p.y*v,-CrushedIce.X,CrushedIce.X),
            Clamp(center.y+p.y*u+p.x*v,-CrushedIce.Y,CrushedIce.Y)));
        // A fan about the mass center also handles notched edges.
        m.AddVert(Project(Vector2.zero),tint,Vector2.zero);
        var a=Project(q.Outline[^1]);
        foreach(var point in q.Outline){
            var b=Project(point);
            int first=m.currentVertCount;
            m.AddVert(a,tint,Vector2.zero);
            m.AddVert(b,tint,Vector2.zero);
            m.AddTriangle(start,first,first+1);
            if(b.x-a.x>5)Line(m,a,b,2.5f,Gray(.95f,1-fade));
            a=b;
        }
    }
    static void Crack(VertexHelper m,Vector2 p,Vector2 q,float fraction)
    {
        var dir=q-p;Vector2 perp=new Vector2(dir.y,-dir.x).normalized;
        int divisions=Max(3,CeilToInt(dir.magnitude/11));
        var last=Screen(p);
        for(int i=1;i<=divisions;i++){
            float t=Min(i/(float)divisions,fraction);
            var next=Screen(p+dir*t+perp*(Sin((p.x+q.y)*3+i*4.2f)*3*Sin(t*PI)));
            Line(m,last,next,5,Gray(.09f));Line(m,last,next,2,Gray(.98f));
            last=next;if(t>=fraction)break;
        }
    }
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        if(Cream!=null){
            var c=Cream;
            if(c.Finish>0)return;
            var t=c.Target;
            // The ring is a cursor target: it must be in hand space, not up
            // on the rim. The two ticks show the changing width of each pass.
            var a=KitchenView.Cold(c.X,c.Y+SoftServe.GripDepth);
            var b=KitchenView.Cold(t.x,t.y+SoftServe.GripDepth);
            if(c.Sweep>0){
                for(int sign=-1;sign<=1;sign+=2){
                    var edge=KitchenView.Cold(c.Sweep*sign,t.y+SoftServe.GripDepth);
                    var bar=Vector2.up*11;
                    Line(m,edge-bar,edge+bar,6,Gray(.06f));
                    Line(m,edge-bar,edge+bar,2.5f,Gray(.94f));
                }
            }
            for(int i=0;i<9;i+=2){
                var p=Vector2.Lerp(a,b,i*.11f);var q=Vector2.Lerp(a,b,(i+1)*.11f);
                Line(m,p,q,4,Gray(.09f));Line(m,p,q,2,Gray(.88f));
            }
            Ring(m,b,20,true);Ring(m,a,5,false);return;
        }
        if(Pouring){
            // Ice slides out of the bag under gravity. Each flake disappears
            // when it meets the rising surface, before the cream starts.
            float time=Ice.Finish;
            for(int k=0;k<58;k++){
                float flight=time-.29f-k*.0063f;
                if(flight<0 || flight>.38f)continue;
                float x=-99+flight*(330+Sin(k*37)*325);
                float y=67+flight*flight*4130;
                float offset=x-Bowl.X-Bowl.Lag;
                if(y>Bowl.Y-80*Bowl.Height*Clamp01(1-offset*offset/22500))continue;
                var p=KitchenView.Cold(x,y);
                var d=new Vector2(Cos(k+flight*21),Sin(k+flight*21))*6;
                Line(m,p-d,p+d,9,Gray(k%3==0?.67f:.91f));
            }
            return;
        }
        if(Ice==null || Ice.Finish>.27f)return;
        foreach(var q in Ice.Chips)if(Powder||q.Crushed<.13f)Face(m,q,Powder);
        if(Powder)return;
        if(Ice.Hits>0)foreach(var t in Ice.Thick){
            for(int i=0;i<t.Edges.Count;i++){
                var a=t.Edges[i];var b=t.Edges[(i+1)%t.Edges.Count];
                if(Abs(a.x-b.x)<.1f&&Abs(a.x)>223||Abs(a.y-b.y)<.1f&&Abs(a.y)>157)continue;
                var p=Vector2.Distance(a,t.Origin)<Vector2.Distance(b,t.Origin)?a:b;
                Crack(m,p,p==a?b:a,Clamp01(t.Age/.19f));
            }
            Crack(m,t.Origin,t.Tip,Clamp01((t.Age-.08f)/.19f));
            if(t.Age>.24f)Ring(m,Screen(t.Tip),7,false);
        }
        if(Ice.Hits==0)Ring(m,Screen(Vector2.zero),17,true);
    }
}
