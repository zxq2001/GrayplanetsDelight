using UnityEngine;
using System.Collections.Generic;

namespace GrayplanetsDelight;

internal sealed class CerealPath
{
    internal const float Capacity=1.24f;
    const float Tick=1f/120;
    internal static float Center(int i)=>88+112*i;
    internal sealed class Bowl
    {
        internal float Amount,Wave,Speed,Impact,Hit;
        internal float Surface=>311-51*Mathf.Pow(Amount/Capacity,.82f);
    }
    internal struct Drop
    {
        internal Vector2 Pos,Vel;
        internal float Volume,Radius,Born;
        internal int Bowl;
    }
    internal readonly Bowl[] Bowls={new(),new(),new()};
    internal readonly List<Drop> Stream=new(80),Spray=new(48);
    readonly System.Random random=new();
    internal float Stock=3,Lost,Time,Tilt;
    internal float Angle=>48+64*Tilt;
    internal Vector2 Mouth {get;private set;}=new(95,127);
    internal Vector2 Grip=>Mouth+GripOffset;
    Vector2 GripOffset {
        get {
            float a=Angle*Mathf.Deg2Rad,s=Mathf.Sin(a),c=Mathf.Cos(a);
            return 1.08f*new Vector2(55*c+85*s,85*c-55*s);
        }
    }
    // Translate the spout limits to the current grip, without rescaling either axis.
    internal Vector2 LimitGripTarget(Vector2 hand)
    {
        var offset=GripOffset;
        float bottom=127+65*Tilt+offset.y;
        return new Vector2(Mathf.Clamp(hand.x,42+offset.x,Mathf.Min(400,358+offset.x)),
            Mathf.Clamp(hand.y,bottom-68,bottom));
    }
    internal float MilkPenalty;
    internal float ReturnTime=>.38f+MilkPenalty*(.02f+.24f*Mathf.Clamp01(Stock/3));
    float PourRate=>1+MilkPenalty*(.26f*Mathf.Sin(Time*10)+.15f*Mathf.Sin(Time*17.7f));
    float carry,spillUntil,settled;
    bool started;
    internal bool Done=>settled>=.58f;
    internal string Hint=>settled>0?(Score>=98?L.T("hint.perfect"):Score>=85?L.T("hint.good"):""):
        Time<spillUntil?L.T("hint.spill"):started?"":L.T("cereal.aim");
    internal int Score {
        get {
            float mean=(3-Lost)/3,error=0;
            foreach(var b in Bowls)error+=Mathf.Abs(b.Amount-mean);
            return Mathf.RoundToInt(100*Mathf.Clamp01(1-Lost/3-1.05f*error/2));
        }
    }
    internal void Advance(Vector2 hand,float speedX,bool held,float dt)
    {
        started|=held;
        carry+=Mathf.Min(dt,.25f);
        while(carry>=Tick){Step(hand,speedX,held);carry-=Tick;}
        Mouth=hand-GripOffset;
    }
    void Splash(Vector2 pos,float speed)
    {
        float R()=>(float)random.NextDouble();
        Spray.Add(new Drop{Pos=pos,Vel=new Vector2(R()*116-58,-25-R()*(speed-25)),Born=Time,Radius=.5f+1.2f*R()});
    }
    void Spill(float volume,Vector2 pos)
    {
        Lost+=volume;spillUntil=Time+.48f;
        if(random.NextDouble()<.37){Splash(pos,92);Splash(pos,92);}
    }
    void Step(Vector2 hand,float velocity,bool held)
    {
        Time+=Tick;
        Tilt=Mathf.Clamp01(Tilt+(held&&Stock>0?Tick*PourRate/1.05f:-Tick/ReturnTime));
        // A moving grip can swing past the target. The stream follows the actual spout.
        Mouth=hand-GripOffset;
        float flow=.18f*Mathf.Min(1,Tilt*10)+.5f*Tilt+.84f*Tilt*Tilt;
        if(Stock>0 && flow>0){
            float q=Mathf.Min(Stock,flow*Tick);
            Stock-=q;
            Stream.Add(new Drop{Pos=Mouth,Vel=new Vector2(.68f*velocity-17*Tilt,97+21*Tilt),
                Volume=q,Radius=.55f+3.3f*Mathf.Sqrt(flow/1.52f),Born=Time,Bowl=-2});
        }
        foreach(var b in Bowls){
            b.Speed+=(-205*b.Wave-7*b.Speed)*Tick;
            b.Wave+=b.Speed*Tick;b.Impact*=.94f;
        }
        for(int i=Stream.Count-1;i>=0;i--){
            var d=Stream[i];d.Vel.y+=890*Tick;d.Pos+=d.Vel*Tick;
            if(d.Pos.y<258){Stream[i]=d;continue;}
            // Assign once at the rim. Milk already in flight keeps its launch velocity.
            if(d.Bowl==-2){
                d.Bowl=-1;
                for(int j=0;j<3;j++)if(Mathf.Abs(d.Pos.x-Center(j))<43)d.Bowl=j;
            }
            if(d.Bowl<0){
                if(d.Pos.y<322){Stream[i]=d;continue;}
                Spill(d.Volume,d.Pos);
            }else{
                var b=Bowls[d.Bowl];
                float y=b.Surface,z=Center(d.Bowl);
                if(d.Pos.y<y){Stream[i]=d;continue;}
                float sum=b.Amount+d.Volume;
                b.Amount=Mathf.Min(Capacity,sum);
                if(sum>Capacity)Spill(sum-Capacity,new Vector2(z+(d.Pos.x<z?-46:46),264));
                b.Impact=1;b.Hit=Mathf.Clamp(d.Pos.x-z,-32,32);
                b.Speed=Mathf.Clamp(b.Speed+b.Hit*.16f,-60,60);
                if(random.NextDouble()<.24)Splash(new Vector2(z+b.Hit,y),108);
            }
            Stream.RemoveAt(i);
        }
        for(int i=Spray.Count-1;i>=0;i--){
            var d=Spray[i];
            if(Time-d.Born>.31f){Spray.RemoveAt(i);continue;}
            d.Vel.y+=525*Tick;d.Pos+=d.Vel*Tick;Spray[i]=d;
        }
        if(Stock<=0 && Stream.Count==0)settled+=Tick;
    }
}