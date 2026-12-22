using UnityEngine;
using Random=System.Random;

namespace GrayplanetsDelight;

internal sealed class JuicePath
{
    internal static readonly Vector2 Center=new(200,202);
    internal sealed class Piece
    {
        internal Vector2 Pos,Velocity;
        internal float Goal,Angle,Spin,CrushedAt;
        internal bool Crushed,Softened,Overhit,Ejected;
        internal float BounceAge=-1;
        internal Vector2 Launch,Rim;
        internal bool Gone=>Crushed||Ejected;
        internal float Lift=>BounceAge<0?0:Mathf.Sin(Mathf.PI*Mathf.Clamp01(BounceAge/.42f))*(Ejected?26:10);
        internal int Misses;
        internal string Hardness;
    }
    internal readonly Piece[] Pieces=new Piece[3];
    readonly Random rng;
    internal readonly float[] Noise=new float[128];
    internal Piece Focus {get;private set;}
    internal bool Charging {get;private set;}
    internal bool Hit {get;private set;}
    internal bool Landed {get;private set;}
    internal bool Miss {get;private set;}
    internal float Clock {get;private set;}
    internal float SupportPenalty,GlancePenalty;
    internal int Side;
    Vector2 heldAt;
    internal float Charge=>Charging?held/Focus.Goal:0;
    internal float Lock {get;private set;}
    internal Vector2 Impact {get;private set;}
    internal float Fill {get;private set;}
    internal string Hint {get;private set;}=L.T("juice.aim");
    internal bool Complete=>count==3;
    internal bool Done=>Complete && Clock-finish>=.58f;
    internal int Score=>Mathf.RoundToInt(total/3f);
    int total,count,juiced;
    float held,finish,notice;
    float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
    internal static Vector2 Dir(float a)=>new(Mathf.Cos(a),Mathf.Sin(a));
    internal JuicePath(Random random)
    {
        rng=random;
        float angle=Range(0,Mathf.PI*2),order=rng.Next(2)==0?-1:1;
        for(int i=0;i<3;i++){
            Pieces[i]=new Piece{
                Pos=Center+Dir(angle+order*i*Mathf.PI*2/3+Range(-.17f,.17f))*Range(55,71),
                Goal=(i==0?.39f:i==1?.54f:.68f)+Range(-.035f,.035f),
                Angle=Range(-1.2f,1.2f)*(i==2?.14f:1),
                Hardness=L.F("juice.charge",i==0?L.T("juice.soft"):i==1?L.T("juice.medium"):L.T("juice.hard"))
            };
        }
        for(int i=0;i<Noise.Length;i++)Noise[i]=Range(0,1);
    }
    internal void Physics(float dt)
    {
        foreach(var p in Pieces){
            if(p.BounceAge>=0){
                p.BounceAge+=dt;
                float t=Mathf.Clamp01(p.BounceAge/.42f);
                p.Angle+=p.Spin*dt;
                if(p.Ejected)p.Pos=Vector2.Lerp(p.Launch,p.Rim,t);
                else if(t<.56f)p.Pos=Vector2.Lerp(p.Launch,p.Rim,t/.56f);
                else p.Pos=Vector2.Lerp(p.Rim,Center+(p.Rim-Center)*.69f,Mathf.SmoothStep(0,1,(t-.56f)/.44f));
                if(t>=1){p.BounceAge=-1;p.Spin=0;}
                continue;
            }
            if(p.Gone)continue;
            p.Pos+=p.Velocity*dt;
            p.Angle+=p.Spin*dt;
            p.Velocity*=Mathf.Exp(-5.66f*dt);
            p.Spin*=Mathf.Exp(-7*dt);
            if(Charging && Focus==p && SupportPenalty>0){
                var drift=p.Pos-heldAt;
                if(drift.sqrMagnitude>18*18){
                    p.Pos=heldAt+drift.normalized*18;
                    p.Velocity*=.4f;
                }
            }
            Vector2 offset=p.Pos-Center;
            if(offset.sqrMagnitude>88*88){
                var normal=offset.normalized;
                p.Pos=Center+normal*88;
                p.Velocity-=normal*(1.62f*Mathf.Max(0,Vector2.Dot(p.Velocity,normal)));
            }
        }
    }
    internal void Advance(Vector2 hand,float speed,bool click,bool down,float dt)
    {
        Clock+=dt;
        Fill=Mathf.Lerp(Fill,juiced,1-Mathf.Exp(-4.5f*dt));
        Hit=Miss=Landed=false;
        Lock=Mathf.Max(0,Lock-dt);
        notice-=dt;
        if(Complete || Lock>0)return;
        if(!Charging){
            Focus=null;
            float best=51;
            foreach(var p in Pieces){
                if(p.Gone || p.BounceAge>=0)continue;
                float distance=Vector2.Distance(hand,p.Pos);
                if(distance<best){best=distance;Focus=p;}
            }
            if(click && down && Focus!=null){
                Charging=true;held=notice=0;
                heldAt=Focus.Pos;
                if(SupportPenalty>0){
                    // A short nudge from the stump, then ordinary friction takes over.
                    float force=Focus==Pieces[0]?65:Focus==Pieces[1]?13:30;
                    var direction=(new Vector2(Side,-.24f)+(Focus.Pos-hand)*.018f).normalized;
                    Focus.Velocity+=direction*(force*SupportPenalty);
                    Focus.Spin+=Side*force*.035f*SupportPenalty;
                }
            }
        }else{
            held+=dt;
            if(!down || held>=Focus.Goal+.31f){Strike(hand,speed);return;}
        }
        if(notice<=0)Hint=Charging?(held>Focus.Goal+.08f?L.T("juice.over"):L.T("juice.ring")):
            Focus==null?L.T("juice.aim"):Focus.Hardness;
    }
    internal static float EjectionChance(float power,float outward,float offset)
    {
        float force=Mathf.InverseLerp(.5f,1.55f,power);
        float angle=Mathf.InverseLerp(-1,1,outward);
        return .05f+.31f*force+.18f*angle+.24f*force*angle+.12f*Mathf.InverseLerp(22,32,offset);
    }
    void Glance(Piece p,Vector2 hand,float distance)
    {
        Vector2 dir=(p.Pos-hand).normalized, r=p.Pos-Center;
        float along=Vector2.Dot(dir,r);
        float exit=-along+Mathf.Sqrt(Mathf.Max(0,along*along+108*108-r.sqrMagnitude));
        float probability=EjectionChance(held/p.Goal,Vector2.Dot(dir,r.normalized),distance);
        p.Ejected=rng.NextDouble()<probability;
        p.Launch=p.Pos;
        p.Rim=p.Pos+dir*(exit+(p.Ejected?165:0));
        p.BounceAge=0;
        p.Spin=(dir.x<0?-1:1)*(5+held/p.Goal*4);
        p.Velocity=Vector2.zero;
        Miss=true;Lock=.43f;notice=.52f;
        if(p.Ejected){
            Hint=L.T("juice.out");
            if(++count==3)finish=Clock;
        }else{p.Misses++;Hint=L.T("juice.bounce");}
    }
    void Strike(Vector2 hand,float speed)
    {
        var p=Focus;
        Impact=hand;Lock=.29f;notice=.48f;
        float distance=Vector2.Distance(hand,p.Pos),delta=held-p.Goal;
        Landed=distance<32;
        Charging=false;Focus=null;
        if(GlancePenalty>0 && Landed && delta>=-.21f && distance>=32-10*Mathf.Min(GlancePenalty,1.5f)){
            Glance(p,hand,distance);
            return;
        }
        if(!Landed || delta<-.21f){
            Miss=true;p.Misses++;
            p.Softened|=Landed;
            Hint=Landed?L.T("juice.more"):L.T("juice.miss");
        }else{
            float aim=1-Mathf.InverseLerp(4,34,distance);
            float timing=1-Mathf.InverseLerp(.035f,.305f,Mathf.Abs(delta));
            float steady=1-Mathf.InverseLerp(1,7,speed);
            int points=Mathf.Clamp(Mathf.RoundToInt(50*aim+40*timing+10*steady)-Mathf.Min(30,p.Misses*10),0,100);
            total+=points;
            juiced++;
            Hit=p.Crushed=true;p.CrushedAt=Clock;
            p.Overhit=delta>.115f;
            if(++count==3)finish=Clock;
            Hint=points>=94?L.T("hint.perfect"):delta>.115f?L.T("juice.over"):delta<-.115f?L.T("juice.light"):distance>15?L.T("juice.off"):L.T("hint.good");
        }
        float force=Landed?Mathf.Clamp(held/p.Goal,.4f,1.6f)*152:54;
        foreach(var q in Pieces){
            if(q.Gone)continue;
            var v=q.Pos-hand;
            float recoil=q==Pieces[2]?.42f:q==Pieces[0]?.18f:.04f;
            q.Velocity+=Dir(Mathf.Atan2(v.y,v.x)+Range(-.86f,.86f))*force*(1+recoil*SupportPenalty);
            q.Spin=Range(-3.8f,3.8f);
        }
    }
}
