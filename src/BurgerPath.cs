using UnityEngine;
using System.Collections.Generic;

namespace GrayplanetsDelight;

internal sealed class BurgerPath
{
    internal const int W=187,H=97;
    const float Dt=1f/120;
    static readonly bool[] mask=new bool[W*H];
    static readonly int area;
    static BurgerPath(){
        for(int i=0;i<mask.Length;i++){
            float x=(i%W-93)/93f,y=(i/W-48)/48f,a=Mathf.Atan2(y,x);
            if(Mathf.Sqrt(x*x+y*y)<1+.017f*Mathf.Sin(7*a)+.013f*Mathf.Cos(13*a)+.009f*Mathf.Sin(23*a)){
                mask[i]=true;area++;
            }
        }
    }
    internal readonly float[] Field=new float[W*H];
    readonly float[] blurred=new float[W*H];
    internal struct Drop {internal Vector2 Pos;internal float Mass,Time;}
    internal readonly List<Drop> Drops=new(12),Drips=new(40);
    internal int Stage,Score,Revision;
    internal float Age,Time,Stock=1,Flow,Angle,Height,Squash;
    internal bool Grab,Falling;
    internal float LimbPenalty;
    // The bottle rocks around the held point. Render and deposit at the same nozzle.
    internal float Tilt=>.64f+LimbPenalty*.115f*Mathf.Sin(Time*8.2f);
    static Vector2 BottleArm(float angle)=>new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle))*67;
    internal Vector2 Spout=>LimbPenalty>0?Hand+(BottleArm(.64f)-BottleArm(Tilt)):Hand;
    internal Vector2 Food,Meat,Hand;
    internal Vector2 Goal=>new(200,Stage==0?267:247);
    internal bool Done=>Stage==3&&Age>=.52f;
    internal float Zoom=>1+.32f*(Stage==1?Ease(Age/.34f):Stage==2?1-Ease(Age/.34f):0);
    static float Ease(float t)=>Mathf.SmoothStep(0,1,t);
    internal Vector2 Screen(Vector2 p)=>new Vector2(200,247-22*(Zoom-1)/.32f)+(p-new Vector2(200,247))*Zoom;
    Vector2 World(Vector2 p)=>new Vector2(200,247)+(p-new Vector2(200,247-22*(Zoom-1)/.32f))/Zoom;
    Vector2 velocity,offset,rest,start,end,bias,last;
    int side,ticks;
    float carry,delay,timer,loss,fall,notice,arm,waste,wet;
    bool late,closing,blocked,pressing;
    string message;
    internal string Hint=>Stage==3?(Score>=92?L.T("hint.perfect"):Score>=75?L.T("hint.good"):""):
        notice>0?message:Stage==1?(closing||pressing?"":L.T("burger.spread")):Falling?"":!Grab?(Stage==0?L.T("burger.lift"):L.T("burger.bun")):
        velocity.magnitude>440?L.T("hint.slow"):L.T("burger.center");
    internal BurgerPath(System.Random rng){
        side=rng.Next(2)==0?-1:1;Spawn();last=Hand=Food;
    }
    void Spawn(){
        Food=rest=new Vector2(200+side*61,Stage==0?126:128);
        loss=0;velocity=Vector2.zero;
    }
    void Say(string text,float t=.46f){message=text;notice=t;}
    void Next(){
        Stage++;Age=0;delay=.34f;Grab=Falling=false;blocked=pressing;
        if(Stage==2){side=-side;Spawn();}
    }
    internal void Advance(Vector2 hand,bool click,bool held,float dt){
        if(!held)blocked=false;
        pressing=held&&!blocked;
        if(Stage==0||Stage==2){
            if(click&&pressing&&!Grab&&!Falling&&delay<=0){
                var d=hand-Food;
                if(new Vector2(d.x/96,(d.y+13)/59).sqrMagnitude<=1.124f){
                    Grab=true;offset=-d;late=false;timer=notice=0;
                }else Say(Stage==0?L.T("burger.grab"):L.T("burger.bun"));
            }
            if(Grab&&!held){
                Grab=false;Falling=true;fall=0;start=Food;
                var v=velocity*(Stage==2?1.24f:1)*(1+.32f*LimbPenalty);
                end=start+new Vector2(Mathf.Clamp(v.x*.065f,-28,28)+bias.x*14,Mathf.Clamp(v.y*.058f,-22,22)+bias.y*8);
            }
        }else if(Stage==1&&!held&&Stock<1)closing=true;
        carry+=Mathf.Min(dt,.25f);
        int n=(int)(carry/Dt);
        for(int j=1;j<=n;j++){
            Hand=Vector2.Lerp(last,hand,(float)j/n);
            carry-=Dt;Time+=Dt;Age+=Dt;notice-=Dt;delay-=Dt;
            if(Stage==1&&delay<=0)Squeeze();
            else if(Grab)Drag();
            else if(Falling)Fall();
        }
        if(n>0)last=hand;
        Hand=hand;
    }
    void Drag(){
        timer+=Dt;
        if(timer>(Stage==0?1.5f:1.4f)){
            if(!late)Say(L.T("hint.time"),.57f);
            late=true;loss=Mathf.Min(14,loss+Dt*10);
        }
        var a=(Hand+offset-Food)*(Stage==0?315:400)-velocity*(Stage==0?27:31);
        a/=1+(Stage==0?.32f:.38f)*LimbPenalty;
        velocity+=new Vector2(Mathf.Clamp(a.x,-7900,7900),Mathf.Clamp(a.y,-7900,7900))*Dt;
        Food+=velocity*Dt;Height=16;
    }
    static readonly float[] errors={0,.03f,.05f,.1f,.15f,.2f,.25f},points={25,25,23,18,11,5,1};
    void Fall(){
        fall+=Dt;float u=Mathf.Clamp01(fall/.35f);
        Food=Vector2.Lerp(start,end,1-Mathf.Pow(1-u,3));
        Height=16*Mathf.Max(0,1-fall/.15f);
        Squash=.105f*Mathf.Sin(Mathf.PI*Mathf.Clamp01((fall-.12f)/.23f));
        Angle=bias.x*.14f*Ease(u);
        if(u<1)return;
        var d=Food-Goal;d.y*=1.45f;float e=d.magnitude/186;
        if(e>.25f){
            Say(L.T("burger.retry"),.7f);loss=Mathf.Min(10,loss+4);delay=.28f;
            Falling=false;velocity=Vector2.zero;Food=rest;Angle=0;return;
        }
        if(Stage==0){
            int i=1;while(i<6&&e>errors[i])i++;
            Score=Mathf.Max(0,Mathf.RoundToInt(Mathf.Lerp(points[i-1],points[i],Mathf.InverseLerp(errors[i-1],errors[i],e))-loss));
            Meat=Food-Vector2.up*20;Say(Score>=24?L.T("hint.perfect"):Score>=16?L.T("hint.good"):L.T("burger.off"));
        }else{
            var delta=Food-Meat;delta.y*=1.5f;
            Score+=Mathf.Max(0,Mathf.RoundToInt(15*Mathf.Clamp01(1-(e-.025f)/.23f)+10*Mathf.Clamp01(1-(delta.magnitude-5)/50)+5*Mathf.Clamp01(1-(velocity.magnitude-22)/230)-loss));
        }
        Next();
    }
    void Squeeze(){
        if(pressing&&!closing&&Stock>0){
            arm+=Dt;if(arm>.08f)Flow=Mathf.Min(1,Flow+Dt*18);
        }else{arm=0;Flow=Mathf.Max(0,Flow-Dt/(.12f+.07f*LimbPenalty));}
        if(Flow>0&&Stock>0){
            float q=Mathf.Min(Stock,Flow*Dt/2.4f);Stock-=q;
            Drops.Add(new Drop{Pos=World(Spout),Time=Time,Mass=q});
        }
        while(Drops.Count>0&&Time-Drops[0].Time>=.058f){Deposit(Drops[0]);Drops.RemoveAt(0);}
        wet-=Dt;
        if(wet>0&&++ticks%4==0)Diffuse();
        if((closing||Stock<=0)&&Drops.Count==0&&(Flow<=0||Stock<=0))Grade();
    }
    void Deposit(Drop drop){
        var p=drop.Pos-Meat+new Vector2(93,48);
        float sum=0,outside=0;
        for(int y=Mathf.CeilToInt(p.y-10);y<=p.y+10;y++)
        for(int x=Mathf.CeilToInt(p.x-18);x<=p.x+18;x++){
            float u=(x-p.x)/18,v=(y-p.y)/10,a=1-u*u-v*v;
            if(a<=0)continue;
            sum+=a;int i=y*W+x;
            if(x<0||x>=W||y<0||y>=H||!mask[i]){outside+=a;continue;}
            Field[i]+=drop.Mass*area*1.15f*a/(90*Mathf.PI);
        }
        float leak=outside/sum;waste+=drop.Mass*leak;
        if(leak>.52f&&notice<=0)Say(L.T("hint.spill"),.35f);
        if(leak>.24f&&Drops.Count>0&&(Drips.Count==0||Time-Drips[Drips.Count-1].Time>.04f))Drips.Add(drop);
        wet=.25f;Revision++;
    }
    void Diffuse(){
        for(int i=0;i<Field.Length;i++){
            if(!mask[i])continue;
            float a=Field[i],s=0;
            if(i%W>0&&Field[i-1]>0)s+=Field[i-1]-a;
            if(i%W<W-1&&Field[i+1]>0)s+=Field[i+1]-a;
            if(i>=W&&Field[i-W]>0)s+=Field[i-W]-a;
            if(i<Field.Length-W&&Field[i+W]>0)s+=Field[i+W]-a;
            blurred[i]=a+.17f*s;
        }
        System.Array.Copy(blurred,Field,Field.Length);Revision++;
    }
    static float Weight(float a)=>Mathf.Clamp01((a-.07f)/.42f);
    void Grade(){
        float covered=0,mass=0,total=0,deviation=0;
        for(int i=0;i<Field.Length;i++){
            float a=Field[i],w=Weight(a);covered+=w;mass+=w*a;total+=a;
            bias+=a*new Vector2((i%W-93)/93f,(i/W-48)/48f);
        }
        bias/=Mathf.Max(1,total);
        float mean=mass/Mathf.Max(covered,1e-8f);
        foreach(float a in Field)deviation+=Weight(a)*Mathf.Abs(a-mean);
        float cov=covered/area;
        float even=Mathf.Clamp01(1-(deviation/Mathf.Max(mass,1e-8f)-.22f)/.68f)*Mathf.Clamp01(cov/.4f);
        float clean=total>0?Mathf.Clamp01(1-3*waste/Mathf.Max(1-Stock,1e-8f)):0;
        int grade=Mathf.RoundToInt(18*Mathf.Clamp01(cov/.8f)+19*even+8*clean);
        Score+=grade;Say(grade>=41?L.T("hint.perfect"):grade>=30?L.T("hint.good"):L.T("burger.cover"));Next();
    }
}