using UnityEngine;
using Random=System.Random;

namespace GrayplanetsDelight;

// Positions use the prototype's 400-unit square, y down. The only driver is
// the hand that MinigameBase has already integrated in its fixed physics loop.
internal sealed class WrapPath
{
    internal const float Scale=1048f/400;
    internal static Vector2 Screen(Vector2 p)=>new((p.x-200)*Scale,(200-p.y)*Scale);
    internal static Vector2 Local(Vector2 p)=>new(200+p.x/Scale,200-p.y/Scale);
    internal sealed class Step
    {
        internal readonly Vector2 Start;
        internal Vector2 Position,Target;
        internal readonly float Radius;
        internal readonly int Leaf;
        internal Step(Vector2 start,Vector2 target,float radius,int leaf=-1)
        {
            Start=Position=start;Target=target;Radius=radius;Leaf=leaf;
        }
    }
    internal sealed class Leaf
    {
        internal readonly Vector2 Base,Tip,X,Y;
        readonly Vector2 outward,across;
        readonly float reach,halfWidth;
        internal Step Fold;
        internal Leaf(float angle,float length,float width)
        {
            var dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            outward=dir;
            across=Vector2.Perpendicular(dir);
            reach=2*(length-6);
            halfWidth=width*.5f;
            var center=new Vector2(200,208);
            Base=center-dir*50;
            Tip=center+dir*length;
            X=dir*(length+53);
            Y=across*width;
        }
        internal Vector2 Constrain(Vector2 point)
        {
            // An outward tug must not reverse the crease and mirror the stem.
            // Start along the midrib, then allow a diagonal fold as it deepens.
            var pull=Tip-point;
            float depth=Mathf.Clamp(Vector2.Dot(pull,outward),0,reach);
            if(depth<=0)return Tip;
            float spread=.65f*depth*Mathf.SmoothStep(0,1,depth/42);
            // Keep both edges of the leaf at the fruit centre on the fixed
            // side of the bisector, even on a sideways drag or overshoot.
            float bound=Mathf.Sqrt(halfWidth*halfWidth+depth*(reach-depth))-halfWidth;
            float limit=Mathf.Min(spread,bound);
            float lateral=Mathf.Clamp(Vector2.Dot(pull,across),-limit,limit);
            return Tip-depth*outward-lateral*across;
        }
    }
    internal readonly Leaf[] Leaves=new Leaf[3];
    internal readonly Step[] Steps=new Step[4];
    internal readonly float FruitAngle,FruitSize;
    internal float LimbPenalty;
    internal int Index {get;private set;}
    internal bool Done=>Index==Steps.Length;
    internal Step Current=>Steps[Index];
    internal float Limit=>Index==0?1f:1.2f;
    internal bool Held {get;private set;}
    internal bool Moving=>duration>0;
    internal bool Alarm {get;private set;}
    internal bool Placed {get;private set;}
    internal int Score=>(weighted+5)/10;
    internal string Hint=>late?L.T("hint.time"):hint;
    Vector2 Constrain(Vector2 point)=>Index==0?point:Leaves[Current.Leaf].Constrain(point);
    internal Vector2 Landing=>Constrain(Current.Position+Vector2.ClampMagnitude(velocity*(Index==0?.045f*(1+.4f*LimbPenalty):.019f*(1+.15f*LimbPenalty)),21));

    Vector2 offset,velocity,release,slide,settled;
    bool started,late,success;
    float elapsed,duration,animation,messageTime;
    int misses,weighted;
    string hint="";

    internal WrapPath(Random rng)
    {
        float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
        FruitAngle=Range(-.46f,1.10f);
        FruitSize=Range(.97f,1.12f);
        var p=new Vector2(Range(149,251),101);
        Steps[0]=new Step(p,new Vector2(200,187),19);
        float tilt=Range(-.13f,.13f);
        int first=p.x>200?1:0;
        for(int i=0;i<3;i++){
            bool bottom=i==2;
            float angle=bottom?Mathf.PI/2:i==0?Mathf.PI+.24f:-.24f;
            var leaf=Leaves[i]=new Leaf(angle+tilt+Range(-.105f,.105f),
                bottom?Range(117,134):Range(135,155),Range(93,111));
            int order=bottom?3:i==first?1:2;
            var target=bottom?new Vector2(Range(188,212),Range(196,206)):
                new Vector2(200,order==1?218:225)-leaf.X.normalized*Range(34,51);
            Steps[order]=leaf.Fold=new Step(leaf.Tip,target,bottom?13:17,i);
        }
    }

    // Run once per native hand tick, not once per rendered frame. Do not
    // overwrite handPos/handVelocity or run the game's hand spring twice.
    internal void Physics(Vector2 hand,float dt)
    {
        if(!Held || dt<=0)return;
        var step=Current;
        var target=Constrain(hand+offset);
        float response=Index==0?17/(1+.40f*LimbPenalty):24/(1+.28f*LimbPenalty);
        var next=Constrain(Vector2.Lerp(step.Position,target,1-Mathf.Exp(-dt*response)));
        var delta=next-step.Position;
        step.Position=next;
        velocity=Vector2.Lerp(velocity,delta/dt,1-Mathf.Exp(-dt*27));
    }
    void Message(string text,float seconds=.62f){hint=text;messageTime=seconds;}
    internal void Advance(Vector2 hand,bool down,bool held,float dt)
    {
        Alarm=Placed=false;
        if(Done)return;
        messageTime-=dt;
        if(messageTime<=0)hint="";
        if(started){
            elapsed+=dt;
            if(!late && elapsed>Limit){late=Alarm=true;}
        }
        if(Moving){
            Animate(dt);
            if(Moving || Done)return;
        }
        if(!Held && down && held){
            var step=Current;
            if(Vector2.Distance(hand,step.Start)>(Index==0?39:19)){
                Message(Index==0?L.T("wrap.pick"):L.T("wrap.tip"));
                return;
            }
            started=Held=true;
            offset=step.Start-hand;
            velocity=Vector2.zero;
            hint="";
        }
        if(Held && !held)Drop();
    }
    void Drop()
    {
        Held=false;
        var step=Current;
        release=step.Position;
        slide=Landing;
        float error=Vector2.Distance(slide,step.Target);
        success=error<=step.Radius*2.05f;
        animation=0;
        duration=success && Index==3?.28f:.22f;
        if(!success){
            misses++;
            bool tight=Vector2.Dot(slide-step.Target,(step.Target-step.Start).normalized)>16;
            Message(Index==0?L.T("wrap.slip"):tight?L.T("wrap.tight"):L.T("wrap.bounce"));
            settled=step.Start;
            return;
        }
        int penalty=late?Mathf.Min(30,5*Mathf.CeilToInt((elapsed-Limit)*4)):0;
        float accuracy=Mathf.Clamp01(1-(error-2)/(step.Radius*2));
        float control=Mathf.Clamp01(1-(velocity.magnitude-38)/410);
        float value=75*accuracy+25*control-Mathf.Min(30,misses*10)-penalty;
        int score=Mathf.FloorToInt(Mathf.Clamp(value,0,100)+.5f);
        weighted+=score*(Index==3?4:2);
        settled=Constrain(Vector2.Lerp(step.Target,slide,.55f));
        if(Index==0){
            for(int i=1;i<4;i++)Steps[i].Target+=(settled-step.Target)*.68f;
        }
        Message(late?L.T("hint.time"):Index==3?"":Index!=0 && score<60?L.T("wrap.loose"):L.T("hint.perfect"),.36f);
        Placed=true;
        started=late=false;
        elapsed=0;
        misses=0;
    }
    void Animate(float dt)
    {
        animation+=dt;
        float t=Mathf.Clamp01(animation/duration);
        // Preserve the initial throw, then settle into the fold or spring back.
        if(t<.32f)Current.Position=Vector2.Lerp(release,slide,1-Mathf.Pow(1-t/.32f,2));
        else{
            float f=(t-.32f)/.68f;
            float ease=success?Mathf.SmoothStep(0,1,f):1-Mathf.Cos(f*4.2f)*(1-f)*(1-f);
            Current.Position=Vector2.LerpUnclamped(slide,settled,ease);
        }
        if(t<1){
            Current.Position=Constrain(Current.Position);
            return;
        }
        Current.Position=settled;
        duration=0;
        if(success)Index++;
    }
}
