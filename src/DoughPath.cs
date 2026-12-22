using UnityEngine;
using Random=System.Random;

namespace GrayplanetsDelight;

// Local coordinates match the 400-unit work surface used by WrapPath.
internal sealed class DoughPath
{
    internal static readonly Vector2 Center=new(200,200);
    internal const float Radius=17;
    readonly Random rng;
    readonly float turn;
    float angle,goalAngle,nextTurn;
    readonly float sliding;
    Vector2 goal,slide,slideVelocity;
    internal Vector2 Slide=>slide*(1-Mathf.SmoothStep(0,1,Seal));
    internal float PoseAngle=>angle+nextTurn*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,.95f,Seal));
    internal int Index {get;private set;}
    internal Vector2 Axis {get;private set;}
    internal Vector2 Across=>Vector2.Perpendicular(Axis);
    internal Vector2 Target=>goal+Slide;
    internal Vector2 Start=>Center+Axis*34;
    internal float Reach {get;private set;}
    internal float Width=>18-3*Index;
    internal float Limit=>Index==0?1.4f:Index==1?1.25f:1.15f;
    internal float Length=>Vector2.Dot(Contact-Center,Axis);
    internal float Extension=>Mathf.InverseLerp(34,Reach,Length);
    internal bool InBand=>Mathf.Abs(Length-Reach)<=Width;
    internal bool ShowTarget=>Folding || (Held && peak>=Reach-Width);
    internal bool Overpulled=>peak>Reach+Width;
    internal Vector2 Contact {get;private set;}
    internal float Fold {get;private set;}
    internal float Pressure=>Mathf.Clamp01(stable/.1f);
    internal float Seal {get;private set;}
    internal bool Held {get;private set;}
    internal bool Folding {get;private set;}
    internal bool Sealing {get;private set;}
    internal bool Alert {get;private set;}
    internal bool Placed {get;private set;}
    internal bool Done=>Index==3;
    int tears;
    float strain;
    internal float TearSensitivity=1;
    internal bool Torn {get;private set;}
    internal int Score=>Mathf.Min(tears>=2?20:100,Mathf.RoundToInt(total/3f));
    internal string Hint {get;private set;}
    int total,misses;
    float elapsed,peak,error,samples,stable,noticeTime;
    bool timed,late;
    string notice;
    float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
    internal DoughPath(Random random,float sliding=0)
    {
        this.sliding=sliding;
        rng=random;
        angle=Range(-2.7f,-.42f);
        turn=rng.Next(2)==0?-1:1;
        goalAngle=Range(0,2*Mathf.PI);
        Begin();
    }
    void Begin()
    {
        Torn=false;strain=0;
        Axis=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        Reach=Range(101,116)+Index*4;
        // Sample by area. Even the nearest circle excludes the exact centre.
        // Successive targets are on different sides, with room for the full ring.
        float radius=Mathf.Sqrt(Range(19*19,26*26));
        slide=slideVelocity=Vector2.zero;
        nextTurn=0;
        goal=Center+new Vector2(Mathf.Cos(goalAngle),Mathf.Sin(goalAngle))*radius;
        Contact=Start;
        elapsed=noticeTime=stable=peak=Seal=Fold=0;
        misses=0;
        timed=late=Sealing=Folding=Held=false;
        Hint=L.T("bread.start");
    }
    void Show(string text,float seconds)
    {
        notice=text;noticeTime=seconds;
    }
    void Miss(string message)
    {
        Held=Folding=false;strain=0;
        stable=Fold=peak=0;
        misses++;
        Contact=Start;
        Show(message,.48f);
    }
    internal void Physics(Vector2 hand,float dt)
    {
        if(dt<=0 || Sealing || Done)return;
        if(sliding>0){
            // Static friction keeps most of the displacement on the return stroke.
            // The flour stays on the table; the landing circle belongs to the dough.
            Vector2 push=Vector2.zero;
            if(Held){
                float stretch=Mathf.Clamp01((peak-34)/(Reach-34));
                push=Axis*(stretch*6f)+Across*Mathf.Clamp(Vector2.Dot(Contact-Center,Across)*.18f,-6,6);
                if(Folding)push=Vector2.Lerp(push,slide,.75f);
            }
            var aimSlide=Vector2.ClampMagnitude(sliding*push,8.8f);
            slide=Vector2.SmoothDamp(slide,aimSlide,ref slideVelocity,Held?.095f:.14f,120,dt);
        }
        if(!Held)return;
        Vector2 delta=hand-Center;
        float x=Vector2.Dot(delta,Axis),y=Vector2.Dot(delta,Across);
        if(Mathf.Abs(y)>70 || x< -90){Miss(L.T("bread.direction"));return;}
        // Viscous lag acts on the dough, after the native paw simulation.
        // Relax the resistance on the return stroke to allow fine adjustments.
        float tau=Folding?.047f:.036f+.011f*Index+.042f*Extension;
        Vector2 aim=Folding?hand:Center+Axis*Mathf.Clamp(x,34,Mathf.Max(154,Reach*1.43f))+Across*Mathf.Clamp(y,-46,46);
        Vector2 last=Contact;
        Contact=Vector2.Lerp(last,aim,1-Mathf.Exp(-dt/tau));
        if(!Folding){
            peak=Mathf.Max(peak,Length);
            strain=TearSensitivity>0 && Length>Reach*1.35f?strain+dt*TearSensitivity:0;
            if(strain>=.12f){
                tears++;Torn=Sealing=true;Held=false;
                nextTurn=Index<2?turn*Range(1.88f,2.32f):0;
                Hint=L.T("bread.tear");
                return;
            }
            if(x>52){error+=Mathf.Abs(y)*dt;samples+=dt;}
            if(peak>Reach-Width*1.8f && Length<peak-6 && x<Reach-12)Folding=true;
            else if(peak>58 && x<39 && peak<=Reach-Width*1.8f){Miss(L.T("bread.more"));return;}
        }
        if(!Folding)return;
        float goal=Vector2.Dot(Target-Center,Axis);
        Fold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(peak,goal,Length));
        bool calm=Vector2.Distance(Contact,last)<160*dt && Vector2.Distance(Contact,hand)<8;
        stable=calm && Vector2.Distance(Contact,Target)<=Radius?
            Mathf.Min(.1f,stable+dt):Mathf.Max(0,stable-2*dt);
    }
    void Release(Vector2 hand)
    {
        if(!Folding){Miss(L.T("bread.arc"));return;}
        float distance=Vector2.Distance(Target,Contact);
        if(distance>Radius || Vector2.Distance(Target,hand)>Radius+4){Miss(L.T("bread.drop"));return;}
        float length=1-Mathf.InverseLerp(.4f*Width,1.95f*Width,Mathf.Abs(peak-Reach));
        float direction=1-Mathf.InverseLerp(5,31,error/Mathf.Max(.001f,samples));
        float landing=1-Mathf.InverseLerp(5,Radius,distance);
        float penalty=Mathf.Min(25,8*misses)+Mathf.Clamp((elapsed-Limit)*32,0,30);
        int points=Mathf.Clamp(Mathf.RoundToInt(length*40+direction*20+landing*25+Pressure*15-penalty),0,100);
        total+=points;
        Held=false;Sealing=Placed=true;
        nextTurn=Index<2?turn*Range(1.88f,2.32f):0;
        Hint=late?L.T("hint.time"):points>=94?L.T("hint.perfect"):Overpulled?L.T("bread.long"):peak<Reach-Width?L.T("bread.short"):
            Pressure<1?L.T("bread.hold"):L.T("hint.good");
    }
    internal void Advance(Vector2 hand,bool click,bool held,float dt)
    {
        Alert=Placed=false;
        if(Done)return;
        if(Sealing){
            Seal=Mathf.Min(1,Seal+dt/.38f);
            if(Seal>=1){
                Index++;
                if(Done)return;
                angle+=nextTurn;
                goalAngle+=Range(1.95f,4.33f);
                Begin();
            }
            return;
        }
        noticeTime-=dt;
        if(timed){
            elapsed+=dt;
            if(!late && elapsed>Limit){late=Alert=true;Show(L.T("hint.time"),.38f);}
        }
        if(click && held && !Held){
            if(Vector2.Distance(hand,Start)<=23){
                Held=timed=true;
                Contact=Start;peak=34;
                samples=error=stable=Fold=noticeTime=0;
            }else Show(L.T("bread.start"),.4f);
        }
        if(Held && !held)Release(hand);
        if(Sealing)return;
        Hint=noticeTime>0?notice:!Held?L.T("bread.start"):
            !Folding?(Overpulled?L.T("bread.over"):ShowTarget?L.T("bread.fold"):L.T("bread.push")):
            Vector2.Distance(Contact,Target)>Radius?L.T("bread.return"):Pressure<1?"":L.T("hint.release");
    }
}
