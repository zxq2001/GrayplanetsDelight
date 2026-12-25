using UnityEngine;
using UnityEngine.UI;
using static GrayplanetsDelight.SimmerPath;
using static GrayplanetsDelight.SimmerDraw;

namespace GrayplanetsDelight;

// Coordinates in the side-view artwork are relative to its centre, positive Y down.
internal static class SimmerDraw
{
    const float Ratio=4f/3;
    static Vector2 CanvasPoint(Vector2 p)=>new Vector2(200,200)+p*Ratio;
    internal static void Segment(VertexHelper m,Vector2 a,Vector2 b,float width,Color color)
        =>WrapGuide.Line(m,CanvasPoint(a),CanvasPoint(b),width*Ratio,color);
    internal static void Disc(VertexHelper m,Vector2 p,float r,Color color)
        =>WrapGuide.Dot(m,CanvasPoint(p),r*Ratio,color);
    internal static Color Gray(float value,float alpha=1)=>new(value,value,value,alpha);
    internal static void Arc(VertexHelper m,Vector2 p,float w,float h,float width,Color color,float start=0,float end=2*Mathf.PI,int n=16)
    {
        Vector2 Point(float a)=>p+new Vector2(w*Mathf.Cos(a),h*Mathf.Sin(a));
        var last=Point(start);
        for(int i=1;i<=n;i++){
            var v=Point(Mathf.Lerp(start,end,(float)i/n));
            Segment(m,last,v,width,color);
            last=v;
        }
    }
}

internal sealed class SimmerGuide : MaskableGraphic
{
    internal SimmerPath Path;
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        if(Path==null)return;
        float age=Path.Clock-Path.LastCut;
        if(age<.31f){
            // Scatter shavings along the actual cut without advancing the game's RNG.
            int cut=Path.Cuts-1;
            var edge=Path.Edges[cut];
            for(int i=0;i<14;i++){
                float life=.15f+.16f*((i*7)%13)/12;
                if(age>=life)continue;
                float a0=Mathf.Lerp(-65,65,i/13f);
                float b0=edge.x+edge.y*a0;
                var at=cut==2?new Vector2(b0,a0):new Vector2(a0,b0);
                at+=age*new Vector2(46*Mathf.Sin(i*2.4f),120*age-50+24*Mathf.Cos(i*4.1f));
                Segment(m,at,at+Vector2.right*1.2f,1.2f,Gray(.67f));
            }
        }
        if(!Path.Cutting)return;
        var a=Starts[Path.Cuts];
        var b=Ends[Path.Cuts];
        var d=(b-a).normalized;
        var n=Vector2.Perpendicular(d);
        float length=(b-a).magnitude-3;
        for(int j=0;j<2;j++){
            float width=j==0?3.15f:1.65f;
            Color tint=j==0?Color.black:Color.white;
            for(float t=7;t<length;t+=8.4f)
                Segment(m,a+d*t,a+d*Mathf.Min(t+5,length),width,tint);
            Segment(m,b,b-d*6.8f-n*5.7f,width,tint);
            Segment(m,b,b-d*6.8f+n*5.7f,width,tint);
        }
        Disc(m,a,6.7f,Color.black);
        Arc(m,a,5.7f,5.7f,1.65f,Color.white,0,2*Mathf.PI,32);
        for(int i=1;i<Path.Points;i++)
            Segment(m,Path.Trail[i-1],Path.Trail[i],1.1f,Color.white);
    }
}

internal sealed class SimmerRack : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        for(int sign=-1;sign<=1;sign+=2){
            Segment(m,new(sign*50,31),new(sign*63,64),6,Gray(.02f));
            Segment(m,new(sign*50,32),new(sign*63,64),3.6f,Gray(.31f));
            Segment(m,new(sign*49,32),new(sign*62,63),1,Gray(.66f));
        }
        Segment(m,new(-64,33),new(64,33),6.5f,Gray(.067f));
        Segment(m,new(-64,33),new(64,33),3.4f,Gray(.41f));
        Segment(m,new(-63,31),new(63,31),.8f,Gray(.745f));
    }
}

// Intersect a textured rectangle with each completed stroke. Moving the pieces
// to the vertical arrangement preserves the first two cuts in their local space.
internal sealed class SimmerMeat : MaskableGraphic
{
    internal SimmerPath Path;
    internal Texture Texture;
    public override Texture mainTexture=>Texture;
    Vector2[] points=new Vector2[10],buffer=new Vector2[10];

    int Clip(int count,Vector2 axis,float offset,int side)
    {
        if(count==0)return 0;
        int n=0;
        var a=points[count-1];
        float da=side*(Vector2.Dot(a,axis)-offset);
        for(int i=0;i<count;i++){
            var b=points[i];
            float db=side*(Vector2.Dot(b,axis)-offset);
            if((da<0)!=(db<0))buffer[n++]=Vector2.Lerp(a,b,da/(da-db));
            if(db>=0)buffer[n++]=b;
            a=b;da=db;
        }
        (points,buffer)=(buffer,points);
        return n;
    }
    float Gap(int cut)=>Path.Cuts==cut+1?3.7f*Mathf.SmoothStep(0,1,(Path.CutAge+.16f)/.15f):3.7f;

    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        if(Path==null || Path.Heating)return;
        int cuts=Path.Cuts;
        float u=Path.Alignment,angle=u*Mathf.PI*.5f;
        var spacing=new Vector2(Side*Mathf.Cos(angle),Stack*Mathf.Sin(angle))*(1+.14f*Mathf.Sin(u*Mathf.PI));
        Color tint=Gray(1,cuts==3?1-Mathf.SmoothStep(0,1,(Path.Age-.20f)/.1f):1);
        var lower=Path.Edges[0];
        var upper=Path.Edges[1];
        var vertical=Path.Edges[2];
        int half=cuts==3?1:0;
        for(int side=-1;side<=1;side+=2)
        for(int row=cuts>1?-1:0;row<=(cuts>0?1:0);row++)
        for(int col=-half;col<=half;col+=2){
            var center=spacing*side+new Vector2(col*2.8f*Mathf.SmoothStep(0,1,Path.Age/.15f),
                row<0?-Gap(1):row>0?Gap(0):0);
            points[0]=new(-42,-38);points[1]=new(42,-38);
            points[2]=new(42,38);points[3]=new(-42,38);
            int count=4;
            if(cuts>0)count=Clip(count,new(-lower.y,1),lower.x+side*Side*lower.y,row==1?1:-1);
            if(cuts>1 && row!=1)count=Clip(count,new(-upper.y,1),upper.x+side*Side*upper.y,row==-1?-1:1);
            if(cuts==3)count=Clip(count,new(1,-vertical.y),vertical.x+center.y*vertical.y,col);
            int k=m.currentVertCount;
            for(int i=0;i<count;i++){
                var v=points[i];
                m.AddVert(SimmerPath.Screen(center+v),tint,new Vector2(.5f-side*v.x/84,.5f-v.y/76));
                if(i>1)m.AddTriangle(k,k+i-1,k+i);
            }
        }
    }
}

internal sealed class SimmerPieces : MaskableGraphic
{
    internal SimmerPath Path;
    internal Texture Texture;
    public override Texture mainTexture=>Texture;
    static readonly float[] X={-46,-30,-14,3,20,36,-37,-22,-6,11,28,45};
    static readonly float[] Y={.5f,-2,-1,-3.5f,-2,-1,5,6,5,5.8f,5,3};
    static readonly Vector2[] Corners={new(0,1),new(1,1),new(1,0),new(0,0)};
    internal static Vector2 Floating(int i,float t)=>new(X[i]+Mathf.Sin(t*1.36f+i)*.96f,
        Y[i]+Mathf.Sin(t*2.45f+i)*.8f-36);
    Vector2 Origin(int i,int col)
    {
        int side=i<6?-1:1,row=i%6/2;
        float x=col*18.5f;
        float Intercept(int cut)=>Path.Edges[cut].x+Path.Edges[cut].y*(side*Side+x);
        float low=Intercept(0),high=Intercept(1);
        float y=side*Stack+(row==0?(high-30)/2-3.7f:row==2?(low+30)/2+3.7f:(low+high)/2);
        return new Vector2(x+(Path.Edges[2].x+Path.Edges[2].y*y)*.5f,y);
    }
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        if(Path==null || Path.Stage==Phase.Drop && Path.Age<=.2f)return;
        var stove=KitchenView.StovePosition;
        float p=Path.Progress,t=Path.Clock;
        for(int i=0;i<X.Length;i++){
            float end=Landing(i),age=Path.Heating?2:Path.Age-end;
            Vector2 pos;
            float w,angle,opacity;
            if(age<0){
                int col=i%2==0?-1:1;
                float apex=.56f+((i*5+3)%12)*.038f;
                float launch=Mathf.Clamp01((Path.Age-.20f)/(apex-.20f));
                float fall=Mathf.Clamp01((Path.Age-apex)/(end-apex));
                var peak=new Vector2(stove.x-72+i%6*28+(i<6?7:-4),-83+(i*7)%11);
                pos=Vector2.Lerp(Origin(i,col),peak,launch*(2-launch));
                pos.x=Mathf.Lerp(pos.x,stove.x+X[i],fall);
                pos.y=Mathf.Lerp(pos.y,stove.y-38+Y[i],fall*fall);
                w=Mathf.Lerp(18.5f,11,launch);
                angle=col*(launch+fall)*(2.2f+.36f*(i%4));
                opacity=Mathf.Clamp01((Path.Age-.20f)/.06f);
            }else{
                pos=stove+Floating(i,t);
                pos.y+=age<.34f?Mathf.Sin(age/.34f*Mathf.PI)*3-3:-3;
                w=11*Mathf.Clamp(1-p*.93f+Mathf.Sin(i*2.4f)*p*.19f,.13f,1);
                angle=.18f*Mathf.Sin(t*1.94f+i*1.6f)+i*.36f;
                opacity=Mathf.Clamp01((1-p)*4+.12f);
            }
            int k=m.currentVertCount;
            var axis=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*w;
            foreach(var uv in Corners){
                var v=pos+axis*(uv.x-.5f)+Vector2.Perpendicular(axis)*((.5f-uv.y)*.87f);
                if(age>=0){
                    float dx=(v.x-stove.x)/63;
                    v.y=Mathf.Min(v.y,stove.y-39+14*Mathf.Sqrt(1-dx*dx));
                }
                m.AddVert(SimmerPath.Screen(v),Gray(1,opacity),uv);
            }
            m.AddTriangle(k,k+1,k+2);m.AddTriangle(k,k+2,k+3);
        }
    }
}

internal sealed class SimmerEffects : MaskableGraphic
{
    internal SimmerPath Path;
    static readonly int[] Vents={-23,7,31,-43,19};

    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        if(Path==null)return;
        float t=Path.Clock,q=(float)Path.Heat/100,power=Mathf.Clamp01((float)Path.Heat/85);
        for(int i=0;i<21;i++){
            float strength=Mathf.Clamp01((8+q*13-i)*.5f);
            if(strength==0)break;
            float f=(t*(.55f+.078f*(i%6))+i*.278f)%1;
            float x=Mathf.Sin(4.33f*(i+1))*46+(i%2==1?1:-1)*(14+19*f)+Mathf.Sin(i*7+f*10)*5;
            float y=64-f*(53+i%4*9+i%3*10);
            if(Mathf.Abs(x)<62 && y<30)continue;
            Segment(m,new(x,y),new(x,y+(i%4==0?2.5f:1.2f)),1.3f,Gray(f<.3f?.94f:f<.72f?.67f:.33f,strength));
        }
        Arc(m,new(0,-33.9f),63,13.4f,.72f,Gray(.69f),3.46f,4.73f);
        Arc(m,new(0,-33.9f),63,13.4f,.72f,Gray(.69f),5.56f,6.07f);
        if(Path.Stage==Phase.Drop){
            for(int i=0;i<12;i++){
                float f=(Path.Age-Landing(i))/.3f;
                if(f<0 || f>=1)continue;
                var pos=SimmerPieces.Floating(i,t);
                Arc(m,pos,3+f*11,1+3*f,.85f,Gray(.93f,1-f));
                for(int s=-1;s<=1;s+=2)
                    Disc(m,pos+new Vector2(s*(3+8*f),-4*f*(1-f)*(8+i%3*3)),1.1f,Gray(.91f,1-f));
            }
        }
        for(int i=0;i<6+(int)(14*power);i++){
            float f=(.618f*i+t*(.63f+.13f*(i%4)))%1;
            float x=Mathf.Sin(i*2.47f)*52,y=Mathf.Cos(i*3.5f)*6*Mathf.Sqrt(1-x*x/(58*58))-36;
            float a=Mathf.Sin(f*Mathf.PI)*(.44f+.46f*power);
            float r=(1.5f+1.4f*Mathf.Cos(i*1.45f))*(.42f+.69f*f);
            if(r>.48f)Arc(m,new(x,y),r,r,.6f,Gray(.83f,a),0,2*Mathf.PI,10);
            if(i%3==0 && f>.75f)Disc(m,new(x-1,y-2-8*power*Mathf.Sin(Mathf.PI*(f-.75f)*4)),.74f,Gray(.93f,a));
        }
        for(int i=0;i<3+(int)(2.2f*power);i++){
            float phase=(i*.618f+t*(.44f+.029f*i))%1;
            float x=Vents[i]+Mathf.Sin(phase*5+i)*3,y=-39-phase*(29+power*11);
            var tint=Gray(.93f,Mathf.Sin(phase*Mathf.PI)*(.22f+power*.22f));
            Vector2 Wave(float f)=>new(x+Mathf.Sin(f*6.2f+t*2.9f+i*5)*3.4f,y-f*19);
            for(int j=0;j<9;j++){
                float f=j/9f;
                Segment(m,Wave(f),Wave((j+1)/9f),(.88f+power*.8f)*(.24f+.76f*Mathf.Sin(Mathf.PI*(f+.05f))),tint);
            }
        }
    }
}
