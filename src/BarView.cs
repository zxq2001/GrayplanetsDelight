using UnityEngine;
using UnityEngine.UI;
using static GrayplanetsDelight.WrapGuide;
using static GrayplanetsDelight.BarPath;

namespace GrayplanetsDelight;

internal sealed partial class KitchenView
{
    readonly BarGraphic slab,barGuide;
    readonly Image leftPaw;
    internal void FormBar(BarPath p,Vector2 position)
    {
        Vector2 hand=WrapPath.Local(position);
        bool pair=p.Forming;
        slab.rectTransform.anchoredPosition=Vector2.right*(p.Shift*WrapPath.Scale);
        leftPaw.enabled=pair && p.PushSide<=0 || p.DoublePress && p.Phase==Stage.Press;
        paw.enabled=p.Phase!=Stage.Finish && (!pair || p.PushSide>=0);
        void Pose(Image im,Vector2 point,float turn,int sign,float size){
            im.sprite=GripSprite(hands.PairStump);
            var r=im.rectTransform;
            r.pivot=hands.PairStump?StumpPivot:pair?new Vector2(.15f,.93f):new Vector2(.24f,.82f);
            r.sizeDelta=new Vector2(size,size*630/256)*WrapPath.Scale;
            r.localScale=new Vector3(sign,1,1);
            r.anchoredPosition=WrapPath.Screen(point);
            r.localRotation=Quaternion.Euler(0,0,turn*Mathf.Rad2Deg);
        }
        if(pair){
            float retreat=p.Phase==Stage.Rebound?112*Mathf.SmoothStep(0,1,p.Age/.42f):0;
            float distance=p.Held || p.Phase==Stage.Rebound?p.Gap+p.GripOffset:(hand.x-200)*(p.PushSide<0?-1:1);
            float center=200+p.Shift;
            if(leftPaw.enabled)Pose(leftPaw,new Vector2(center-distance-retreat,hand.y),-1,-1,191);
            if(paw.enabled)Pose(paw,new Vector2(center+distance+retreat,hand.y),1,1,191);
        }else if(p.DoublePress && paw.enabled){
            hand=p.PressPoint(hand);
            leftPaw.color=paw.color=new Color(1,1,1,.5f);
            float gap=hands.PairStump?22:35;
            float tilt=.39f+(p.PressureRate-1)*.19f;
            Pose(leftPaw,hand-Vector2.right*gap,-tilt,-1,198);
            Pose(paw,hand+Vector2.right*gap,tilt,1,198);
        }else if(paw.enabled){
            paw.color=new Color(1,1,1,.5f);
            int arm=p.Single?p.PushSide:side;
            Pose(paw,hand,.31f*arm,arm,222);
            paw.rectTransform.localRotation*=native.rectTransform.localRotation;
        }
        barGuide.Hand=hand;
        slab.SetVerticesDirty();barGuide.SetVerticesDirty();
        hint.text=p.Hint;
    }
}

internal sealed class BarGraphic : MaskableGraphic
{
    internal BarPath Path;
    internal Vector2 Hand;
    internal bool Foreground;
    static Color Gray(float value,float alpha=1)=>new(value,value,value,alpha);
    static readonly float[] grains=Seed();
    static float[] Seed(){
        var a=new float[1024];var rng=new System.Random(319);
        for(int i=0;i<a.Length;i++)a[i]=(float)rng.NextDouble();
        return a;
    }
    static float G(int i)=>grains[i&1023];
    static void Quad(VertexHelper m,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color upper,Color lower)
    {
        int k=m.currentVertCount;
        m.AddVert(WrapPath.Screen(a),upper,Vector2.zero);m.AddVert(WrapPath.Screen(b),upper,Vector2.zero);
        m.AddVert(WrapPath.Screen(c),lower,Vector2.zero);m.AddVert(WrapPath.Screen(d),lower,Vector2.zero);
        m.AddTriangle(k,k+1,k+2);m.AddTriangle(k,k+2,k+3);
    }
    static void Chip(VertexHelper m,Vector2 p,float size,Color color)
    {
        if(size<.36f)return;
        Vector2 w=Vector2.right*size;
        Line(m,p-w,p+w,size*1.45f,color);
    }
    void Guide(VertexHelper m)
    {
        var p=Path;
        if(p.Phase==Stage.Gather){
            for(int sign=-1;sign<=1;sign+=2){
                float x=200+sign*Goal;
                if(p.Single && p.PushSide!=sign){
                    Vector2 top=new(x+sign*3,115),bottom=new(x+sign*3,279);
                    Line(m,top,bottom,7,Color.black);
                    Line(m,top,bottom,4,Gray(.68f));
                    Line(m,top,top+Vector2.right*sign*9,4,Gray(.68f));
                    Line(m,bottom,bottom+Vector2.right*sign*9,4,Gray(.68f));
                    continue;
                }
                Line(m,new Vector2(x,118),new Vector2(x,290),(p.Single?4:2)*Margin,Gray(1,.16f));
                for(int j=0;j<17;j++){
                    Vector2 from=new(x,118+10*j);
                    Line(m,from,from+Vector2.up*6,3.7f,Color.black);
                    Line(m,from,from+Vector2.up*6,1.8f,Color.white);
                }
                x=200+p.Shift+sign*p.Gap;
                var a=new Vector2(x,Mid-40);var b=new Vector2(x,Mid+40);
                Line(m,a,b,5,Color.black);Line(m,a,b,2.5f,Color.white);
            }
            if(!p.Held){Ring(m,p.Origin,11,4,Color.black,false);Ring(m,p.Origin,11,2,Color.white,false);}
        }else if(p.Phase==Stage.Press){
            for(int sign=-1;sign<=1;sign+=2){
                float y=Mid+sign*Half;
                Line(m,new Vector2(200-p.Gap,y),new Vector2(200+p.Gap,y),2*Margin,Gray(1,.19f));
                for(float x=200-p.Gap;x<200+p.Gap;x+=10){
                    Vector2 a=new(x,y),b=new(Mathf.Min(x+6,200+p.Gap),y);
                    Line(m,a,b,3.7f,Color.black);Line(m,a,b,1.8f,Color.white);
                }
                var mark=Hand+Vector2.right*sign*16;
                Line(m,mark-Vector2.up*10,mark+Vector2.up*10,4,Color.black);
                Line(m,mark-Vector2.up*10,mark+Vector2.up*10,1.7f,Color.white);
            }
            for(int i=0;i<Count;i++){
                Vector2 mid=new(p.X(i),Mid-p.Rim(i)),w=Vector2.right*(p.Gap/Count);
                Line(m,mid-w,mid+w,4.5f,Color.black);
                Line(m,mid-w,mid+w,2,p.Fits(i)?Gray(.67f):Color.white);
            }
        }
    }
    void Food(VertexHelper m)
    {
        var p=Path;
        for(int i=0;i<50;i++)Chip(m,new Vector2(50+300*G(i),122+160*G(i+74)),.3f+G(i+291),Gray(.48f));
        float final=p.Final;
        // Draw every flared side before any top face so a strip cannot shade its left neighbour.
        for(int layer=0;layer<2;layer++)
        for(int i=0;i<Count;i++){
            float loose=(1-Mathf.SmoothStep(0,1,p.Density[i]/.94f))*(1-final);
            float rim=p.Rim(i);
            // Adjacent slices share their ends. Only loose edges break into clumps.
            for(int j=0;j<2;j++){
                int k=i*2+j;
                float a=200-p.Gap+p.Gap*k/Count,b=a+p.Gap/Count;
                float top=Mid-rim+loose*(G(k+20)-.5f)*9;
                float front=Mid+rim+loose*(G(k+221)-.5f)*9;
                float height=Depth*(1-loose*(.58f+.31f*G(k+347)));
                if(layer==0){
                    float flare=1+.06f*(1-loose*.68f);
                    float x=200+(a-200)*flare,y=200+(b-200)*flare;
                    var l=new Vector2(x,front+height+2);var r=new Vector2(y,front+height+2);
                    Quad(m,new Vector2(a,top),new Vector2(b,top),r,l,Gray(.53f),Gray(.32f));
                    // Fill the sides of the trapezoid, including the corners behind the top face.
                    if(k==0 || k==Count*2-1){
                        float u=k==0?a:b,v=k==0?x:y;
                        Quad(m,new Vector2(u,top),new Vector2(v,top+height),new Vector2(v,l.y),new Vector2(u,front),Gray(.5f),Gray(.33f));
                        Line(m,new Vector2(v,top+height),new Vector2(v,l.y),1,Gray(.65f));
                    }
                    Quad(m,new Vector2(a,front),new Vector2(b,front),r,l,Gray(.49f),Gray(.32f));
                    Line(m,l,r,1.5f,Gray(.69f));
                    continue;
                }
                Quad(m,new Vector2(a,top),new Vector2(b,top),new Vector2(b,front),new Vector2(a,front),Gray(.79f),Gray(.69f));
                Line(m,new Vector2(a,top),new Vector2(b,top),1.7f,Gray(.89f));
                Line(m,new Vector2(a,front-2),new Vector2(b,front-2),4,Gray(.51f));
                Line(m,new Vector2(a,front),new Vector2(b,front),1.2f,Gray(.86f));
                if(loose>.02f){
                    for(int z=0;z<6;z++){
                        int id=k*6+z;
                        float py=z<3?top:front+height*.58f;
                        Chip(m,new Vector2(a+G(id+18)*(b-a),py+(G(id+444)-.5f)*16*loose),
                            loose*(1+3*G(id)),Gray(.45f+.35f*G(id+330)));
                    }
                }
            }
            if(layer==0)continue;
            for(int f=0;f<4;f++){
                int id=4*i+f;
                float x=p.X(i)+(G(id+815)-.5f)*5;
                float y=Mid-3+(G(id+123)*2-1)*(rim-6);
                float size=(.67f+G(id+392)*1.4f)*(.67f+.33f*loose);
                Chip(m,new Vector2(x,y),size,Gray(G(id+211)<.32f?.36f:.97f,.37f+.31f*loose));
                if(f<3)Chip(m,new Vector2(x,Mid+rim+Depth*(.15f+.7f*G(id+58))),
                    1+G(id+136),Gray(f==1?.82f:.21f,.27f*(1-loose)));
            }
            if(p.Density[i]>1.25f && i%3==0){
                var q=new Vector2(p.X(i),Mid-24);
                for(int z=0;z<3;z++){
                    var next=q+new Vector2(z==1?5:-4,9);
                    Line(m,q,next,2,Gray(.28f));q=next;
                }
            }
            if(p.CrackTime[i]>=0)Scatter(m,new Vector2(p.X(i),Mid-Half+5),p.Time-p.CrackTime[i],4);
        }
        if(p.Phase==Stage.Rebound && p.Gap<Goal-4)Scatter(m,new Vector2(200+(p.PushSide<0?-1:1)*p.Gap,Mid),p.Age,15);
        if(final>0)for(int i=-3;i<=3;i++)for(int j=0;j<2;j++){
            var hole=new Vector2(200+i*p.Gap/4,Mid-12+j*18);
            Chip(m,hole+Vector2.up,2.4f,Gray(.89f,final));Chip(m,hole,2.2f,Gray(.39f,final));
        }
        if(p.Phase==Stage.Gather && p.Time<2.8f)for(int i=0;i<5;i++){
            float y=Mid-Half-21-((p.Time*.84f+i*.38f)%1)*22;
            for(int j=0;j<7;j++){
                Vector2 At(int q)=>new(100+i*48+4*Mathf.Sin(q*.95f),y-4*q);
                Line(m,At(j),At(j+1),2,Gray(.72f,.42f*(1-p.Time/2.8f)));
            }
        }
    }
    static void Scatter(VertexHelper m,Vector2 point,float age,int count)
    {
        for(int i=0;i<count;i++)if(age<.18f+G(i)*.27f)
            Chip(m,point+new Vector2(G(i+30)*130-65,G(i+70)*118-72+82*age)*age,1,Gray(.88f));
    }
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        if(Path==null || Path.Done)return;
        if(Foreground)Guide(m);else Food(m);
    }
}
