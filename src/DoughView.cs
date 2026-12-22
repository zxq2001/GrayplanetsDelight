using UnityEngine;
using UnityEngine.UI;
using static GrayplanetsDelight.WrapGuide;

namespace GrayplanetsDelight;

internal sealed partial class KitchenView
{
    readonly DoughSurface doughSurface;
    readonly DoughGuide doughGuide;

}

// Build the shaded skin and fold from the same elastic contact as the guide.
// All geometry stays in the kitchen canvas, under the native Grasp sprite.
internal sealed class DoughSurface : MaskableGraphic
{
    internal DoughPath Path;
    const int Steps=80;
    Vector2 C=>DoughPath.Center+Path.Slide;
    readonly Vector2[] edge=new Vector2[Steps];
    static Vector2 Dir(float a)=>new(Mathf.Cos(a),Mathf.Sin(a));
    static Color Grey(float g,float a=1)=>new(g,g,g,a);
    // Sweep a rounded lip from the pulled side to the actual landing point.
    // Its outer end blends into the skin, so the fold stays attached.
    void FoldLip(VertexHelper m,Vector2 axis,Vector2 side,Vector2 contact,float amount,float pressure)
    {
        var root=C+axis*55;
        var front=Vector2.Lerp(C+axis*34,C+Vector2.ClampMagnitude(contact-C,29)-axis*10,amount);
        var shadow=Grey(.39f,amount);
        for(int i=0;i<=26;i++){
            float t=(i-13)/13f;
            float middle=1-t*t;
            var end=root+side*(t*29);
            var edge=Vector2.Lerp(end,front+side*(t*42),Mathf.Sqrt(middle));
            var crease=edge-axis*(3*middle);
            int k=m.currentVertCount;
            m.AddVert(WrapPath.Screen(crease),shadow,Vector2.zero);
            m.AddVert(WrapPath.Screen(edge),Grey(.61f,amount),Vector2.zero);
            m.AddVert(WrapPath.Screen(Vector2.Lerp(edge,end,.18f)),Grey(.89f,amount),Vector2.zero);
            m.AddVert(WrapPath.Screen(Vector2.Lerp(edge,end,.45f)),Grey(.82f-.16f*pressure*middle,amount),Vector2.zero);
            m.AddVert(WrapPath.Screen(end),Grey(.78f,0),Vector2.zero);
            if(i==0)continue;
            for(int j=k;j<k+4;j++){
                m.AddTriangle(j-5,j-4,j);
                m.AddTriangle(j,j-4,j+1);
            }
        }
    }
    // Clip each skin triangle at a jagged seam, then pull its two sides apart.
    void TornSkin(VertexHelper m,Vector2 center,float scale,Color tint)
    {
        Vector2 axis=Path.Axis,normal=Path.Across;
        float gap=12*(1-Mathf.SmoothStep(0,1,Path.Seal));
        float Distance(Vector2 p)=>Vector2.Dot(p-C,axis)-66+4*Mathf.Sin(Vector2.Dot(p-C,normal)*.54f);
        void Triangle(Vector2 a,Vector2 b,Vector2 c,int sign){
            int start=m.currentVertCount;
            void Emit(Vector2 p){
                int n=m.currentVertCount;
                m.AddVert(WrapPath.Screen(p+axis*(sign*gap)),tint,Vector2.zero);
                if(n>=start+2)m.AddTriangle(start,n-1,n);
            }
            void Edge(Vector2 p,Vector2 q){
                float x=Distance(p)*sign,y=Distance(q)*sign;
                if(x>=0)Emit(p);
                if((x>=0)!=(y>=0))Emit(Vector2.Lerp(p,q,x/(x-y)));
            }
            Edge(a,b);Edge(b,c);Edge(c,a);
        }
        for(int i=0;i<Steps;i++){
            var a=center+edge[i]*scale;
            var b=center+edge[(i+1)%Steps]*scale;
            Triangle(center,a,b,1);Triangle(center,a,b,-1);
        }
    }
    void Skin(VertexHelper m,float scale,float x,float y,float grey)
    {
        var center=C+new Vector2(x,y);
        int k=m.currentVertCount;
        var tint=Grey(grey);
        if(Path.Torn){TornSkin(m,center,scale,tint);return;}
        m.AddVert(WrapPath.Screen(center),tint,Vector2.zero);
        for(int i=0;i<Steps;i++){
            m.AddVert(WrapPath.Screen(center+edge[i]*scale),tint,Vector2.zero);
            m.AddTriangle(k,k+1+i,k+1+(i+1)%Steps);
        }
    }
    static void Crease(VertexHelper m,Vector2 a,Vector2 b,Vector2 c,float width,Color tone)
    {
        var last=a;
        for(int i=1;i<=14;i++){
            float u=i/14f;
            Vector2 p=(1-u)*(1-u)*a+2*u*(1-u)*b+u*u*c;
            Line(m,last,p,width*(.15f+Mathf.Sin((u-.035f)*Mathf.PI)),tone);
            last=p;
        }
    }
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        var p=Path;
        if(p==null || p.Done)return;
        Vector2 d=p.Axis,n=p.Across;
        float seal=Mathf.SmoothStep(0,1,p.Seal),smooth=(p.Index+seal)/3;
        float pull=Mathf.Max(0,p.Length-34-Vector2.Dot(p.Slide,d))*(1-p.Fold)*(1-seal);
        float bulge=p.Pressure*4*(1-seal)+3*Mathf.Sin(seal*Mathf.PI);
        float across=Vector2.Dot(p.Contact-C,n)*(1-p.Fold)*(1-seal);
        for(int i=0;i<Steps;i++){
            float a=i*Mathf.PI*2/Steps;
            var unit=Dir(a);
            float lump=1+(1-.8f*smooth)*(.038f*Mathf.Cos(5*a)+.036f*Mathf.Sin(3*a-1.2f)+
                .025f*Mathf.Sin(8*a)+.012f*Mathf.Sin(15*a-.5f));
            float weight=Mathf.Pow(Mathf.Max(0,Vector2.Dot(unit,d)),3.5f);
            edge[i]=new Vector2(unit.x*(88+bulge-4*smooth),unit.y*(70+bulge+7*smooth))*lump+
                (d*pull*.79f+n*across)*weight;
        }
        // Scattered flour and short puffs on stretching and pressing.
        for(int i=0;i<144;i++){
            Vector2 u=Dir(i*2.4f);
            var a=DoughPath.Center+new Vector2(u.x*1.16f,u.y*.88f)*(78+i*37%51+8*Mathf.Sin(i));
            Line(m,a,a+Vector2.right*(1+i%3),1+i%2,Grey(.95f,.09f+i%7*.05f));
        }
        Skin(m,1.026f,0,0,.9f);
        Skin(m,1,0,0,.45f);
        Skin(m,.974f,-1,-4,.6f);
        Skin(m,.935f,-3,-7,.72f);
        Skin(m,.825f,-7,-11,.79f);
        Skin(m,.66f,-12,-17,.82f);
        if(p.Torn)return;
        Crease(m,C+new Vector2(-62,-23),C+new Vector2(-45,-54),C+new Vector2(-14,-49),4,Grey(.93f));
        for(int i=0;i<56;i++){
            var u=Dir(i*2.4f);
            var a=C+new Vector2(u.x*1.1f,u.y)*(11+i*23%51);
            Line(m,a,a+Vector2.right*(1+i%4),1+i%3,Grey(i%2==0?.96f:.32f,.27f*(1-.72f*smooth)));
        }
        for(int i=0;i<6;i++){
            var u=Dir(i*2.4f+.4f);
            var v=Vector2.Perpendicular(u);
            var a=C+u*(i==5?35:59);
            float opacity=Mathf.Clamp01(3-i/2-p.Index-seal);
            var ink=Grey(.39f,opacity);
            Line(m,a+u*6,a-u*6+v*5,2.5f,ink);
            Line(m,a-u*6+v*5,a-u*10-v*2,2.6f,ink);
            Line(m,a-u*10-v*2,a-u*20+v,1.6f,ink);
        }
        if(pull>1){
            float strength=Mathf.Clamp01(pull/60);
            for(int sign=-1;sign<=1;sign+=2){
                var v=sign*n;
                Vector2 tip=p.Contact+d*7+v*14;
                Crease(m,C+v*36,C+d*25+v*20,tip,4,Grey(.59f,strength));
                Crease(m,C+v*28,C+d*30+v*13,tip-v*4,2,Grey(.95f,strength));
                if(p.Overpulled){
                    Vector2 a=C+d*48+v*26;
                    Line(m,a,a+d*8-v*7,2,Grey(.35f));
                    Line(m,a+d*8-v*7,a+d*15-v*4,2,Grey(.35f));
                }
            }
        }
        if(p.TearSensitivity>0 && p.Length>p.Reach*1.15f && !p.Folding){
            float stretch=Mathf.InverseLerp(1.15f,1.35f,p.Length/p.Reach)*(1-seal);
            var origin=C+d*69;
            for(int i=-4;i<5;i++){
                var a=origin+n*(i*7)+d*(Mathf.Sin(i*3.8f)*5);
                var b=origin+n*((i+1)*7)+d*(Mathf.Sin((i+1)*3.8f)*5);
                Line(m,a-d*16,a+d*18,1,Grey(.98f,stretch*.8f));
                if(stretch>.5f)Line(m,a,b,2*stretch,Grey(.16f,stretch));
            }
        }
        if(p.Fold>0)FoldLip(m,d,n,p.Contact,p.Fold*(1-seal),p.Pressure);
        float burst=p.Sealing?seal:p.Fold;
        if(burst>0 && burst<1){
            Vector2 origin=p.Sealing?p.Target:C+d*p.Reach;
            for(int i=0;i<15;i++){
                var a=origin+Dir(i*2.4f)*(9+burst*(23+i*7%26))+Vector2.down*(burst*burst*14);
                Line(m,a,a+Vector2.right*2,2,Grey(1,1-burst));
            }
        }
    }
}

internal sealed class DoughGuide : MaskableGraphic
{
    internal DoughPath Path;
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        var p=Path;
        if(p==null || p.Done || p.Sealing)return;
        var d=p.Axis;var n=p.Across;
        var center=DoughPath.Center;
        for(int pass=0;pass<2;pass++){
            var color=pass==0?Color.black:Color.white;
            float width=pass==0?4:1.8f;
            if(!p.Held){
                Ring(m,p.Start,11,width,color,false);
                Dot(m,p.Start,width,color);
                for(float s=48;s<p.Reach-16;s+=10)Line(m,center+d*s,center+d*(s+5),width,color);
                var end=center+d*(p.Reach-12);
                Line(m,end-d*9+n*7,end,width,color);
                Line(m,end-d*9-n*7,end,width,color);
            }
            if(!p.Folding){
                Vector2 last=default;
                for(int i=0;i<=18;i++){
                    float a=(i-9)*.035f;
                    var pt=center+p.Reach*(Mathf.Cos(a)*d+Mathf.Sin(a)*n);
                    if(i>0)Line(m,last,pt,width+(p.InBand?2:0),color);
                    last=pt;
                }
                if(p.Held)Line(m,p.Contact-n*13,p.Contact+n*13,width,color);
            }
            if(p.ShowTarget){
                Ring(m,p.Target,DoughPath.Radius,width+2*p.Pressure,color,!p.Folding);
                Dot(m,p.Target,width,color);
                if(p.Folding)Ring(m,p.Contact,5,width,color,false);
            }
        }
    }
}
