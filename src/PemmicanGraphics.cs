using UnityEngine;
using UnityEngine.UI;
using static GrayplanetsDelight.WrapGuide;

namespace GrayplanetsDelight;

// Split the textured quad along the real stroke, leaving the cut visible
// until the cross-cut. The source texture stays intact for subsequent meals.
internal sealed class PemmicanIngredient : MaskableGraphic
{
    internal Texture Texture;
    public override Texture mainTexture=>Texture;
    internal PemmicanPath Path;
    internal int Index;
    readonly Vector2[] corners=new Vector2[4],poly=new Vector2[6];
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        if(Path==null)return;
        var axis=Path.Cuts[Index];
        var center=axis.At(axis.Length*.5f);
        Vector2 x=axis.Normal*(Index==0?104:132),y=axis.Dir*(Index==0?94:124.8f);
        corners[0]=center-(x+y)*.5f;
        corners[1]=corners[0]+x;
        corners[2]=corners[1]+y;
        corners[3]=corners[0]+y;
        bool split=Path.Stage>Index;
        var edge=Path.Edges[Index];
        float gap=Path.Stage==Index+1?4.5f*Mathf.SmoothStep(0,1,Path.Age/.12f):4.5f;
        for(int side=-1;side<=(split?1:-1);side+=2){
            int count=0;
            var a=corners[3];
            float da=side*edge.Across(a);
            foreach(var b in corners){
                float db=side*edge.Across(b);
                if((da<0)!=(db<0))poly[count++]=Vector2.Lerp(a,b,da/(da-db));
                if(db>=0)poly[count++]=b;
                a=b;da=db;
            }
            int k=m.currentVertCount;
            for(int j=0;j<count;j++){
                var d=poly[j]-center;
                var uv=new Vector2(.5f+Vector2.Dot(d,x)/x.sqrMagnitude,.5f-Vector2.Dot(d,y)/y.sqrMagnitude);
                var point=poly[j]+edge.Normal*(gap*side);
                // A soft cut yields under side pressure; keep the cut itself on its axis.
                if(Index==0 && Path.Stage==0 && Path.Points>0){
                    float compression=Path.SlipScale*Mathf.Min(.09f,Path.FoodShift(0).magnitude*.014f);
                    point-=axis.Normal*axis.Across(point)*compression;
                }
                m.AddVert(WrapPath.Screen(point),Color.white,uv);
                if(j>=2)m.AddTriangle(k,k+j-1,k+j);
            }
        }
    }
}

// A single mesh holds all loose pieces. They burst together and migrate
// toward their own pile before vanishing into the pressed surface.
internal sealed class PemmicanCrumbs : MaskableGraphic
{
    internal PemmicanPath Path;
    struct Bit {internal Vector2 Source,Raw,Pile,U,V;internal bool Fruit;}
    readonly Bit[] bits=new Bit[126];
    internal void Prepare(PemmicanPath path)
    {
        Path=path;
        var random=new System.Random();
        for(int j=0;j<bits.Length;j++){
            bool fruit=j%5<2;
            var center=new Vector2(fruit?274:126,197);
            var dir=new Vector2(Mathf.Cos(j*2.4f),Mathf.Sin(j*2.4f));
            var radial=dir*Mathf.Sqrt((float)random.NextDouble());
            float size=4+(float)random.NextDouble()*6;
            bits[j]=new Bit{Source=center,Raw=center+radial*(fruit?53:45),
                Pile=path.Piles[j%3]+radial*42,U=dir*size,V=Vector2.Perpendicular(dir)*size,Fruit=fruit};
        }
    }
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        if(Path==null)return;
        float pop=Mathf.Sin(Mathf.PI*Mathf.Clamp01((Path.Age-.1f)/.19f));
        float fill=Mathf.Clamp01((Path.Age-.38f)/.15f);
        float tone=Mathf.Lerp(.8f,.09f,Path.Doneness*.25f);
        Vector2 meat=Path.FoodShift(0),fruit=Path.FoodShift(1);
        for(int j=0;j<bits.Length;j++){
            var bit=bits[j];
            int i=j%3;
            float k=Mathf.SmoothStep(0,1,Path.Amount[i]);
            if(k>=1)continue;
            var raw=bit.Raw+(bit.Fruit?fruit:meat)+(bit.Raw-bit.Source)*(.23f*pop)-Vector2.up*(pop*7);
            var p=Vector2.Lerp(Vector2.Lerp(raw,bit.Pile,fill),
                Vector2.Lerp(Path.Piles[i],PemmicanPath.Center,.19f),k*.35f);
            float size=1-.38f*k;
            var u=bit.U*size;
            var v=bit.V*size;
            float alpha=1-Mathf.SmoothStep(0,1,(k-.38f)/.62f);
            float shade=Mathf.Clamp01(tone+(bit.Fruit?.17f:-.11f));
            var body=new Color(shade,shade,shade,alpha);
            var light=Color.Lerp(body,new Color(1,1,1,alpha),.42f);
            var dark=Color.Lerp(body,new Color(0,0,0,alpha),.42f);
            int n=m.currentVertCount;
            m.AddVert(WrapPath.Screen(p-u*.9f-v*.54f),light,Vector2.zero);
            m.AddVert(WrapPath.Screen(p-u*.35f-v),light,Vector2.zero);
            m.AddVert(WrapPath.Screen(p+u*.88f-v*.67f),body,Vector2.zero);
            m.AddVert(WrapPath.Screen(p+u+v*.53f),dark,Vector2.zero);
            m.AddVert(WrapPath.Screen(p+u*.34f+v),dark,Vector2.zero);
            m.AddVert(WrapPath.Screen(p-u*.86f+v*.72f),body,Vector2.zero);
            for(int a=2;a<6;a++)m.AddTriangle(n,n+a-1,n+a);
        }
    }
}

internal sealed class PemmicanGuide : MaskableGraphic
{
    internal PemmicanPath Path;
    internal Vector2 Hand;
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        if(Path==null || Path.Done)return;
        if(Path.Press){
            if(Path.Age<.1f){
                var edge=Path.Edges[2];
                Line(m,edge.Start,edge.At(edge.Length),2,Color.white);
            }
            if(Path.Age<.53f)return;
            for(int i=0;i<3;i++){
                var p=Path.Piles[i];
                float press=Path.Amount[i];
                if(press>=1)continue;
                float r=27-6*press;
                Dot(m,p,r,new Color(0,0,0,.29f));
                Ring(m,p,r,4.5f,Color.black,true);
                Ring(m,p,r,2.3f,Color.white,true);
                var prev=p-Vector2.up*r;
                for(int j=1;j<=48*press;j++){
                    float a=j*Mathf.PI/24;
                    var q=p+new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*r;
                    Line(m,prev,q,4,Color.white);prev=q;
                }
                Dot(m,p,2,Color.white);
            }
        }else if(Path.Stage==0 || Path.Age>=.16f){
            var axis=Path.Cuts[Path.Stage];
            float end=axis.Length;
            for(int pass=0;pass<2;pass++){
                Color color=pass==0?Color.black:Color.white;
                float width=pass==0?4:1.8f;
                for(float f=0;f<end-5;f+=10)
                    Line(m,axis.At(f),axis.At(Mathf.Min(end-5,f+6)),width,color);
                Line(m,axis.At(end-9,-7),axis.At(end),width,color);
                Line(m,axis.At(end-9,7),axis.At(end),width,color);
            }
            Dot(m,axis.Start,9,Color.white);Dot(m,axis.Start,7,Color.black);
            for(int j=1;j<Path.Points;j++)Line(m,Path.Trail[j-1],Path.Trail[j],2.5f,Color.white);
        }
    }
}
