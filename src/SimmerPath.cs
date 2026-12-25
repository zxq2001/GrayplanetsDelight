using System;
using UnityEngine;

namespace GrayplanetsDelight;

// Only the two reusable-pot recipes use this path. The clock for boiling starts
// on the first fresh press, independently of cutting and the drop animation.
internal sealed class SimmerPath
{
    internal enum Phase { Cut, Align, Drop, Heat, Done }
    internal enum Temperature { Low, Good, High }

    internal const float Side=37.5f,Stack=38f,AlignTime=.78f,DropTime=1.88f;
    internal const float Scale=1048f/300;
    internal static Vector2 Screen(Vector2 p)=>new(p.x*Scale,-p.y*Scale);
    internal static Vector2 Local(Vector2 p)=>new(p.x/Scale,-p.y/Scale);
    internal static readonly Vector2[] Starts={new(-92,10.5f),new(-92,-10.5f),new(0,-87)};
    internal static readonly Vector2[] Ends={new(92,10.5f),new(92,-10.5f),new(0,87)};
    internal static float Landing(int i)=>1.04f+((i*5+3)%12)*.059f;

    internal readonly bool Fat;
    internal readonly double Goal,Warmup;
    internal readonly Vector2[] Trail,Edges;
    internal Phase Stage {get;private set;}
    internal int Cuts {get;private set;}
    internal int Points {get;private set;}
    internal float Age {get;private set;}
    internal float CutAge {get;private set;}
    internal float Clock {get;private set;}
    internal float LastCut {get;private set;}=-1;
    internal bool Hit,Miss;
    internal int Score {get;private set;}
    internal bool Done=>Stage==Phase.Done;
    internal bool Cutting=>Stage==Phase.Cut;
    internal bool Started {get;private set;}
    internal bool Heating=>Stage==Phase.Heat || Done;
    internal float Alignment=>Cuts<2?0:Stage==Phase.Align?Mathf.SmoothStep(0,1,(Age-.12f)/(AlignTime-.17f)):1;

    const double Initial=13,Inertia=.31,Up=450*Inertia,Down=360*Inertia,Tap=.12;
    readonly double initialWidth;
    double velocity,tap;
    internal double Heat {get;private set;}=Initial;
    internal double Elapsed {get;private set;}
    internal double Inside {get;private set;}
    internal float Progress=>(float)(Inside/Goal);
    double Radius(double duration)=>.5*initialWidth*(1-Math.Min(1,duration/Goal)/3);
    double Center(double time){
        double t=Math.Max(0,time-Warmup);
        return 50+6*(.75*Math.Sin(2*Math.PI*t/2.74)+.25*Math.Sin(2*Math.PI*t/1.47));
    }
    internal double Low=>Center(Elapsed)-Radius(Inside);
    internal double High=>Center(Elapsed)+Radius(Inside);
    internal Temperature Band=>Heat<Low?Temperature.Low:Heat>High?Temperature.High:Temperature.Good;

    internal SimmerPath(bool fat,int intelligence)
    {
        Fat=fat;
        Trail=fat?new Vector2[512]:Array.Empty<Vector2>();
        Edges=fat?new Vector2[3]:Array.Empty<Vector2>();
        Goal=fat?5:3;
        Stage=fat?Phase.Cut:Phase.Heat;
        initialWidth=16+.3*(Math.Clamp(intelligence,0,25)-10);
        double distance=50-initialWidth/2-Initial;
        double lo=0,hi=distance/Up+Inertia+.01;
        for(int i=0;i<40;i++){
            double t=(lo+hi)*.5;
            if(Up*(t-Inertia*(1-Math.Exp(-t/Inertia)))<distance)lo=t;else hi=t;
        }
        Warmup=(lo+hi)*.5;
    }

    float distance,error,back;
    int misses,totalCuts;
    bool invalid,through;
    // Sample the game's hand spring at its native physics rate, even on slow frames.
    internal void Sample(Vector2 point)
    {
        if(!Cutting || Points==0 || invalid || through)return;
        bool vertical=Cuts==2;
        var start=Starts[Cuts];
        var last=Trail[Points-1];
        float along=vertical?point.y-start.y:point.x-start.x;
        float old=vertical?last.y-start.y:last.x-start.x;
        float length=vertical?Ends[Cuts].y-start.y:Ends[Cuts].x-start.x;
        if(along>=length && along>old)point=Vector2.Lerp(last,point,(length-old)/(along-old));
        float e=Mathf.Abs(vertical?point.x-start.x:point.y-start.y);
        float prev=Mathf.Abs(vertical?last.x-start.x:last.y-start.y);
        if(e>21 || along< -22){invalid=true;return;}
        float step=Vector2.Distance(point,last);
        through=along>=length-1.25f;
        if(step<.22f && !through)return;
        error+=step*.5f*(prev+e);
        distance+=step;
        back+=Mathf.Max(0,old-along);
        if(Points==Trail.Length){
            for(int j=1;j<Points/2;j++)Trail[j]=Trail[2*j];
            Points/=2;
        }
        Trail[Points++]=point;
    }

    // The two horizontal edges belong to both pieces, including after alignment.
    bool Record(Vector2 a,Vector2 b)
    {
        if(Cuts==2){
            float dx=(b.x-a.x)/(b.y-a.y);
            Edges[2]=new Vector2(a.x-a.y*dx,dx);
        }else{
            float slope=(b.y-a.y)/(b.x-a.x),intercept=a.y-a.x*slope;
            for(int i=-1;i<=1;i+=2){
                float x=i*Side,y=intercept+slope*x;
                if(Mathf.Abs(y)>25 || Cuts==1 && y>=Edges[0].x+Edges[0].y*x-4)return false;
            }
            Edges[Cuts]=new Vector2(intercept,slope);
        }
        return true;
    }

    void Slice(Vector2 tip,bool down,bool held)
    {
        if(CutAge<0)return;
        if(Points==0 && down){
            if(Vector2.Distance(tip,Starts[Cuts])>15){Miss=true;return;}
            invalid=through=false;
            distance=error=back=0;
            Trail[Points++]=tip;
        }
        if(Points==0)return;
        Sample(tip);
        if(!through && !invalid && held)return;
        var end=Trail[Points-1];
        Points=0;
        if(invalid || !through && Vector2.Distance(end,Ends[Cuts])>12 || !Record(Trail[0],end)){
            Miss=true;misses++;return;
        }
        float value=100-Mathf.Max(0,error/Mathf.Max(1,distance)-3.5f)*5-back*.45f-Math.Min(30,10*misses);
        totalCuts+=Mathf.FloorToInt(Mathf.Clamp(value,0,100)+.5f);
        Hit=true;misses=0;Cuts++;LastCut=Clock;
        CutAge=-.16f;
        if(Cuts==2){Stage=Phase.Align;Age=0;}
        if(Cuts==3){Stage=Phase.Drop;Age=0;}
    }

    // Signed distance from a moving boundary. Estimate the fraction of the
    // current substep on its outside rather than counting whole UI frames.
    static double Outside(double a,double b)
    {
        if(a>=0 && b>=0)return 0;
        if(a<0 && b<0)return 1;
        return a<0?a/(a-b):b/(b-a);
    }
    (double heat,double speed) Move(double dt,bool on)
    {
        double target=on?Up:-Down,blend=1-Math.Exp(-dt/Inertia);
        double h=Heat+target*dt+(velocity-target)*Inertia*blend;
        double v=velocity+(target-velocity)*blend;
        if(h<=0 && v<0 || h>=100 && v>0)v=0;
        return (Math.Clamp(h,0,100),v);
    }
    void Integrate(double dt,bool on)
    {
        if(dt<=0 || Done)return;
        double wait=Warmup-Elapsed;
        if(wait>1e-8 && wait<dt-1e-8){
            Integrate(wait,on);Integrate(dt-wait,on);return;
        }
        var next=Move(dt,on);
        double from=Heat-Center(Elapsed),to=next.heat-Center(Elapsed+dt);
        double prev=Radius(Inside),inside=dt;
        // Only time in the white band narrows it. Refine the new radius at crossings.
        for(int i=0;i<3;i++){
            double r=Radius(Inside+inside);
            inside=dt*Math.Max(0,1-Outside(from+prev,to+r)-Outside(prev-from,r-to));
        }
        if(inside>=Goal-Inside-1e-9){
            dt=Math.Min(dt,Goal-Inside+(Math.Abs(from)<=prev?0:dt-inside));
            next=Move(dt,on);
            Inside=Goal;
            double heatScore=Math.Min(100,100*(Goal+Warmup)/(Elapsed+dt));
            Score=(int)Math.Floor((Fat?totalCuts*.1+heatScore*.7:heatScore)+.5);
            Stage=Phase.Done;
        }else Inside+=inside;
        Heat=next.heat;velocity=next.speed;Elapsed+=dt;
    }
    internal void Advance(Vector2 point,bool down,bool held,float dt)
    {
        Hit=Miss=false;
        if(Done)return;
        Clock+=dt;Age+=dt;CutAge+=dt;
        switch(Stage){
            case Phase.Cut:Slice(point,down,held);return;
            case Phase.Align:
                if(Age>=AlignTime){Stage=Phase.Cut;Age=CutAge=0;}
                return;
            case Phase.Drop:
                if(Age>=DropTime){Stage=Phase.Heat;Age=0;}
                return;
        }
        // Never carry the crafting click or a held last stroke into the stove.
        if(down){Started=true;tap=Tap;}
        if(!Started)return;
        double remaining=dt;
        while(remaining>1e-9 && !Done){
            double step=Math.Min(1.0/240,remaining);
            double active=held?step:Math.Min(tap,step);
            tap=Math.Max(0,tap-step);
            Integrate(active,true);
            Integrate(step-active,false);
            remaining-=step;
        }
    }
}
