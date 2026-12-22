using UnityEngine;
using UnityEngine.UI;

namespace GrayplanetsDelight;

// The crease bisects the original and current tip. Clip at the crease, then
// reflect the lifted part above the fruit. Both planes share the same UVs.
internal sealed class WrapLeaf : MaskableGraphic
{
    internal Texture Texture;
    public override Texture mainTexture=>Texture;
    internal WrapPath.Leaf Leaf;
    internal bool Top;
    readonly Vector2[] corners=new Vector2[4],polygon=new Vector2[6];
    Vector2 previous;
    internal void Refresh()
    {
        var p=Leaf.Fold.Position;
        if(previous==p)return;
        previous=p;
        SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if(Leaf==null)return;
        var tip=Leaf.Fold.Position;
        var n=Leaf.Tip-tip;
        if(n.sqrMagnitude<1){
            if(Top)return;
            n=Vector2.zero;
        }else n.Normalize();
        var mid=(Leaf.Tip+tip)*.5f;
        corners[0]=Leaf.Base-Leaf.Y*.5f;
        corners[1]=corners[0]+Leaf.X;
        corners[2]=corners[1]+Leaf.Y;
        corners[3]=corners[0]+Leaf.Y;
        int count=0;
        var a=corners[3];
        float sign=Top?1:-1;
        float da=sign*Vector2.Dot(a-mid,n);
        foreach(var b in corners){
            float db=sign*Vector2.Dot(b-mid,n);
            if((da<0)!=(db<0))polygon[count++]=Vector2.Lerp(a,b,da/(da-db));
            if(db>=0)polygon[count++]=b;
            a=b;da=db;
        }
        if(count<3)return;
        for(int i=0;i<count;i++){
            var p=polygon[i];
            var d=p-Leaf.Base;
            var uv=new Vector2(Vector2.Dot(d,Leaf.X)/Leaf.X.sqrMagnitude,
                .5f-Vector2.Dot(d,Leaf.Y)/Leaf.Y.sqrMagnitude);
            if(Top)p-=2*Vector2.Dot(p-mid,n)*n;
            mesh.AddVert(WrapPath.Screen(p),Top?Color.white:new Color(.88f,.88f,.88f),uv);
            if(i>=2){
                if(Top)mesh.AddTriangle(0,i,i-1);
                else mesh.AddTriangle(0,i-1,i);
            }
        }
    }
}

internal sealed class WrapGuide : MaskableGraphic
{
    internal WrapPath Path;
    internal float Clock;
    internal static void Line(VertexHelper m,Vector2 a,Vector2 b,float width,Color tint)
    {
        var n=Vector2.Perpendicular(b-a).normalized*(width*.5f);
        int k=m.currentVertCount;
        m.AddVert(WrapPath.Screen(a+n),tint,Vector2.zero);
        m.AddVert(WrapPath.Screen(a-n),tint,Vector2.zero);
        m.AddVert(WrapPath.Screen(b-n),tint,Vector2.zero);
        m.AddVert(WrapPath.Screen(b+n),tint,Vector2.zero);
        m.AddTriangle(k,k+1,k+2);m.AddTriangle(k,k+2,k+3);
    }
    internal static void Dot(VertexHelper m,Vector2 p,float r,Color tint)
    {
        int k=m.currentVertCount;
        m.AddVert(WrapPath.Screen(p),tint,Vector2.zero);
        for(int i=0;i<=20;i++){
            float a=i*Mathf.PI*.1f;
            m.AddVert(WrapPath.Screen(p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r),tint,Vector2.zero);
            if(i>0)m.AddTriangle(k,k+i,k+i+1);
        }
    }

    internal static void Ring(VertexHelper m,Vector2 center,float radius,float width,Color tint,bool broken)
    {
        var prev=center+Vector2.right*radius;
        for(int i=1;i<=48;i++){
            float angle=i*Mathf.PI/24;
            var p=center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
            if(!broken || (i-1)%12<9)Line(m,prev,p,width,tint);
            prev=p;
        }
    }
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        if(Path==null || Path.Done || Path.Moving)return;
        var step=Path.Current;
        var start=step.Start;
        var end=step.Target;
        var d=(end-start).normalized;
        var u=Vector2.Perpendicular(d);
        if(!Path.Held){
            float r=(Path.Index==0?12:13)+Mathf.Sin(Clock*4);
            Vector2 arrow=end-d*(step.Radius+6);
            float stop=Vector2.Distance(start,arrow);
            for(int pass=0;pass<2;pass++){
                var tint=pass==0?Color.black:Color.white;
                float w=pass==0?3.5f:1.6f;
                Ring(m,start,r,w,tint,false);
                for(float f=Path.Index==0?42:18;f<stop;f+=10)
                    Line(m,start+f*d,start+Mathf.Min(f+5,stop)*d,w,tint);
                Line(m,arrow-7*d+5*u,arrow,w,tint);
                Line(m,arrow-7*d-5*u,arrow,w,tint);
            }
            Dot(m,start,2,Color.white);
        }
        bool aligned=Path.Held && Vector2.Distance(Path.Landing,end)<step.Radius;
        Ring(m,end,step.Radius,4.4f,Color.black,true);
        Ring(m,end,step.Radius,aligned?3:1.6f,Color.white,true);
        Dot(m,end,2.8f,Color.black);Dot(m,end,1.7f,Color.white);
        if(Path.Held){
            var p=step.Position;
            Ring(m,p,4,3,Color.black,false);Ring(m,p,4,1.4f,Color.white,false);
        }
    }
}
