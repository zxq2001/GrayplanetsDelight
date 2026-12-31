using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
namespace GrayplanetsDelight;

// Coordinates match the 690-unit prototype, positive y pointing down the screen.
internal sealed class SoftServe
{
    static readonly float[] steps={0,.34f,.64f,.89f,1},width={91,74,54},height={55,55,50},goal={58,47,33};
    internal const float Nozzle=128,GripDepth=160;
    const float ReleaseGrace=.85f;
    internal Vector2 Constrain(Vector2 rim)=>new(Clamp(rim.x,-252,252),
        Clamp(rim.y,Nozzle+Max(18,Stack+9),Pull>0?472:424));
    static float Smooth(float v)=>SmoothStep(0,1,v);
    static float Ease(float x,float y,float speed,float dt)=>Lerp(x,y,1-Exp(-dt*speed));
    internal sealed class Fold
    {
        internal float Mass,Mean,Square,First,Last,Left,Right,LeftDose,RightDose,Pinch,Center,Radius,Height,Base;
        // Start at either edge or in the middle. Keep the entire deposited span
        // even if the hand changes direction out of sync with the guide.
        float side;
        internal float Sign=>side<0?-1:1;
        internal float Slope=>side;
        internal float Anchor=>Sign<0?Left:Right;
        internal float Turn=>Sign<0?Right:Left;
        internal float Return {get; private set;}
        internal void Put(int i,float t,float x,float gap,float center)
        {
            if(Mass==0)First=Left=Right=x;
            Mass+=t;
            float blend=t/Mass;
            Mean=Lerp(Mean,x,blend);Square=Lerp(Square,x*x,blend);
            Pinch=Lerp(Pinch,Clamp01((32-gap)/32),blend);
            float dose=t*InverseLerp(.39f,.72f,Abs(x)/goal[i]);
            if(x<0)LeftDose+=dose;else RightDose+=dose;
            Left=Min(Left,x);Right=Max(Right,x);
            // Ignore the residual offset from the previous layer until the
            // first deliberate sweep. Ease into the winding direction.
            float edge=goal[i]*.45f;
            if(Abs(side)<1)side=Clamp(x/edge,-1,1);
            // A return pass starts only after reaching the other side. Ignore
            // small reversals, and never reel in cream that has already landed.
            if(Abs(side)==1&&-side*Turn>=edge)Return=Max(Return,side*(x-Turn));
            Last=x;
            Center=Mean*.78f+center*.22f;
            float spread=Clamp01(Sqrt(Max(0,Square-Mean*Mean))/(width[i]*.42f)),fill=Clamp(Mass,0,1.16f);
            Radius=Clamp(15+Sqrt(fill)*(width[i]*(.61f+.39f*spread+.18f*Pinch)-15)+(Right-Left)*.06f,13,width[i]*1.15f);
            Height=Clamp(height[i]*width[i]*fill/Radius,2,77);
        }
        internal void Fall(){
            Mass*=.5f;Mean*=.6f;Square*=.62f;Height*=.5f;
            Return*=.68f;First*=.68f;Last*=.68f;Left*=.68f;Right*=.68f;
        }
    }
    internal readonly Fold[] Rows={new(),new(),new()};
    readonly Fold[] input={new(),new(),new()};
    // The visible cream follows the nozzle after its flight time. Scoring uses
    // the original deposit samples, independent of rendering and frame rate.
    readonly Queue<(float at,int layer,float dose,float x,float gap,int pour)> queue=new();
    // Material still in flight when the valve is reopened belongs to the old
    // stream. Only the first landing of the current stream can pull it sideways.
    int pour;
    float joinedAt=float.PositiveInfinity;
    internal float Drag=>Smooth((clock-joinedAt)/.105f);
    internal float X,Y=184,Used,Caught,Stack,Stress,Tip,TipX,Pull,Slip,Side,Off,Flow,Open,Cut=1,Finish,Top,Contact,Lean,DropX,DropY;
    internal readonly bool Guided;
    readonly ConeTurn turn;
    internal float TurnShift=>turn?.Offset??0;
    internal SoftServe(bool guided=false,float turnPenalty=0){
        Guided=guided;
        if(turnPenalty>0)turn=new ConeTurn(turnPenalty);
    }
    internal bool Held;
    internal bool Empty=>Used>=.99999f;
    internal bool Pouring=>Held&&!Empty&&Finish==0;
    internal bool Releasing=>Pull==0 && Used>=.875f && Caught>.1f;
    internal int Amount,Stability,Peak,Portions=2;
    internal int Layer=>Used<.34f?0:Used<.64f?1:Used<.89f?2:3;
    internal float Sweep=>Releasing||Layer==3?0:goal[Layer];
    internal int Score=>Amount+Stability+Peak;
    // A ribbon that brushes the edge folds over instead of stretching the
    // whole stripe to the most distant drop. Scoring still uses the actual path.
    internal static float FoldEdge(int layer,float center,float end)
    {
        float d=end-center,limit=goal[layer]+5;
        float excess=Abs(d)-limit;
        return excess<=0?end:center+Sign(d)*(limit+excess/(1+excess/16));
    }
    internal bool Done=>Finish>.95f;
    internal static int Yield(float caught,bool slip)=>caught<.08f?0:slip||caught<.5f?1:2;
    internal Vector2 Target{
        get{
            int k=Layer;
            if(Pull>0)return new Vector2(0,pullY+36);
            float phase=InverseLerp(steps[k],steps[k+1],Used);
            if(k==0)phase=InverseLerp(.095f,1,phase);
            return new Vector2(Sin(phase*2*PI)*Sweep,Nozzle+50+Stack-8*Smooth(InverseLerp(.858f,.94f,Used)));
        }
    }
    float clock,pullY,pullStart=1000,releaseAt,early,control,transit=.12f,wait;
    // The game has already integrated the hand spring. Input is the absolute
    // rim position, including while the trigger is up. Never integrate it again.
    internal void Move(Vector2 rim,bool held,float dt,bool spills)
    {
        if(Finish==0){
            rim=Constrain(rim);
            if(turn!=null){
                turn.Move(rim.x,held&&!Empty&&Pull==0,dt);
                rim.x=Clamp(rim.x+turn.Offset,-252,252);
            }
            if(Used>.84f)pullStart=Min(pullStart,rim.y);
            if(Held&&!held&&Releasing){
                Pull=.001f;pullY=Y;releaseAt=Used;early=Clamp(Y-pullStart-8,0,36);
            }
            if(!Held&&held&&Pull==0&&!Empty){
                Open=Cut=0;
                pour++;joinedAt=float.PositiveInfinity;
                transit=Clamp(.073f+.00099f*(rim.y-Nozzle-Stack),.09f,.196f);
            }
            Held=held&&Pull==0;
        }
        int parts=Max(1,CeilToInt(dt*120));
        var from=new Vector2(X,Y);
        float tilt=Clamp((X-rim.x)*.00015f/Max(.001f,dt),-.095f,.095f);
        if(turn!=null)tilt+=turn.Offset/GripDepth;
        for(int i=1;i<=parts;i++){
            if(Finish==0){
                var p=Vector2.Lerp(from,rim,(float)i/parts);
                X=p.x;Y=Max(p.y,Nozzle+Stack+9);
            }
            Step(dt/parts,spills,tilt);
        }
    }
    void Step(float dt,bool spills,float tilt)
    {
        clock+=dt;
        if(Slip>0)Slip+=dt;
        Flow=Ease(Flow,Pouring?1:0,25,dt);
        if(!Held||Finish>0)Cut=Clamp01(Cut+dt/(Pull>0?.39f:.175f));
        else if(Empty)Cut=Min(.72f,Cut+dt*2.8f);
        if(Cut<1)Open=Clamp01(Open+dt/transit);
        while(queue.Count>0&&queue.Peek().at<=clock){
            var q=queue.Dequeue();
            if(q.pour==pour){
                if(float.IsPositiveInfinity(joinedAt))joinedAt=clock;
                Contact=q.x;
            }
            if(q.layer==3)Top+=q.dose;
            else Rows[q.layer].Put(q.layer,q.dose,q.x,q.gap,0);
        }
        float h=0;
        foreach(var r in Rows){r.Base=h;h+=r.Height*.77f;}
        Lean=Ease(Lean,tilt,18,dt);
        if(Finish>0){Finish+=dt;return;}
        if(Pull>0){
            Pull+=dt;Tip=Max(Tip,Clamp01((Y-pullY+early)/36));TipX=Clamp(-X-input[2].Center,-36,36);
            if(Tip>=.94f||Pull>1.17f){
                Peak=RoundToInt(20*(.2f+.8f*Clamp01(Tip*1.1f))*Clamp01(1-Max(0,Abs(TipX)-6)/47)*Clamp01(1-Max(0,Abs(releaseAt-.95f)-.05f)*4-Max(0,wait-.35f)*.5f));
                Caught+=Max(0,1-Used)*Clamp01((54-Abs(TipX))/30);Used=1;End(spills);
            }
            return;
        }
        // Finishing the charge stops extrusion, not the player's release gesture.
        // No new material, movement credit or extra drops during this interval.
        if(Empty){
            wait+=dt;
            if(wait>=ReleaseGrace||Caught<=.1f)End(spills);
            return;
        }
        if(!Held)return;
        int k=Layer,i=Min(2,k);
        var row=input[i];var under=i==0?null:input[i-1];
        float center=under!=null?Clamp(under.Center,-35,35):0,reach=under?.Mass>0?Clamp(under.Radius+14,50,99):98;
        float t=Min(dt/6,1-Used);Used+=t;
        float x=-X,gap=Y-Nozzle-Stack,dx=x-center,caught=Clamp01((12-Abs(dx)+reach)/19);
        Caught+=t*caught;Off=Ease(Off,1-caught,12,dt);
        float dose=t*caught/(steps[k+1]-steps[k]);
        if(dose>0)queue.Enqueue((clock+transit,k,dose,x,gap,pour));
        if(k<3){
            control+=t*caught*Clamp01(1-Max(0,Abs(gap-50)-12)/42);
            if(dose>0)row.Put(i,dose,x,gap,center);
            Stack=0;float baseY=0;
            foreach(var a in input){Stack=Max(Stack,baseY+a.Height);baseY+=a.Height*.78f;}
        }
        bool unbalanced=row.Mass>.17f&&Abs(row.Mean-center)>width[i]*.57f;
        bool bad=unbalanced&&Abs(dx)>width[i]*.33f&&Sign(dx)==Sign(row.Mean-center)||Abs(dx)>reach*.94f;
        if(spills&&bad&&(Abs(dx)>reach*.98f||unbalanced)&&Slip==0){
            Side=Sign(dx);Stress+=dt*(Abs(dx)>reach*1.08f?1.52f:1);
            if(Stress>.79f&&Caught>.17f){
                Slip=.001f;Stress=0;DropX=X;DropY=Y-Stack*.7f;
                foreach(var a in Rows)a.Fall();
                foreach(var a in input)a.Fall();
            }
        }else Stress=Max(0,Stress-dt*2.6f);
        if(Empty)Used=1;
    }
    void End(bool spills)
    {
        Held=false;Finish=.001f;
        Portions=spills?Yield(Caught,Slip>0):2;
        Amount=RoundToInt(30*Clamp01(Caught));if(Slip>0)Amount=Min(15,Amount);
        float spread=0,balance=0,taper=0,prev=0;
        for(int i=0;i<3;i++){
            var r=input[i];float g=goal[i],weight=(i==0?.42f:i==1?.33f:.25f)*Clamp01(r.Mass/.965f);
            float span=Sqrt(2*Max(0,r.Square-r.Mean*r.Mean)),ratio=span/g;
            float reach=Clamp01(ratio/.94f)*Clamp01(1-Max(0,ratio-1.10f)/1.10f);
            spread+=weight*(.72f*reach+.28f*Clamp01(Min(r.LeftDose,r.RightDose)/.21f));
            float shift=Abs(r.Mean-(i==0?0:input[i-1].Mean));
            balance+=weight*(.65f*Clamp01(1-Max(0,Abs(r.Mean)-1)/(g*.40f))+.35f*Clamp01(1-Max(0,shift-1.5f)/(g*.46f)));
            if(i>0){
                taper+=.5f*Clamp01((1.07f-span/Max(1,prev))/.2f)*Clamp01(Min(span/g,prev/goal[i-1])/.7f)
                    *Clamp01(1-Max(0,span+shift-prev-3)/(g*.6f))*Clamp01(Min(r.Mass,input[i-1].Mass)/.965f);
            }
            prev=span;
        }
        Stability=RoundToInt(20*spread+12*balance+10*taper+8*Clamp01(control/.89f));
        if(Slip>0)Stability=Min(22,Stability);
    }
}

// A reversal can roll the rim past the grip, from the first layer onward.
// Measure the unmodified hand trajectory so a settling cone cannot retrigger it.
internal sealed class ConeTurn
{
    const float Window=.12f, Peak=1f/30, Duration=.20f;
    readonly Queue<(float time,float speed)> history=new();
    readonly float strength;
    float clock,lastX,age=Duration,from,amplitude;
    int direction;
    internal float Offset{get;private set;}
    internal ConeTurn(float penalty)=>strength=penalty;
    internal void Move(float x,bool pouring,float dt)
    {
        if(dt<=0)return;
        clock+=dt;
        while(history.Count>0&&clock-history.Peek().time>Window)history.Dequeue();
        if(!pouring){
            history.Clear();direction=0;
        }else{
            float speed=(x-lastX)/dt;
            int sign=Abs(speed)>12?(speed>0?1:-1):0;
            if(history.Count>0&&sign!=0&&direction==-sign){
                float peak=0;
                foreach(var sample in history)peak=Max(peak,sample.speed*direction);
                float push=5*Clamp01(InverseLerp(120,240,peak)*strength);
                if(push>0){
                    from=Offset;
                    amplitude=direction*push;
                    age=0;
                }
                history.Clear();
            }
            if(history.Count==0 && direction==0)speed=0;
            else if(sign!=0)direction=sign;
            history.Enqueue((clock,speed));
        }
        lastX=x;
        age=Min(Duration,age+dt);
        Offset=age<Peak?SmoothStep(from,amplitude,age/Peak)
            :SmoothStep(amplitude,0,(age-Peak)/(Duration-Peak));
    }
}
