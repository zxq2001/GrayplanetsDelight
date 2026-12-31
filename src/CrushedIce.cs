using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;
using Random=System.Random;
namespace GrayplanetsDelight;

// Area-weighted fracture and grinding. The initial plate has no subdivisions.
internal sealed class CrushedIce
{
    internal const float X=224,Y=158,Area=4*X*Y;
    internal sealed class Plate
    {
        internal readonly List<Vector2> Edges;
        internal readonly Vector2 Center;
        internal readonly float Area;
        internal Vector2 Tip,Origin;
        internal float Age,Scar,Need,Work,Shade,Wet,Crushed;
        // Edges partition the original area for grinding. The smaller visible
        // faces can rotate and settle without creating or deleting any ice.
        internal List<Vector2> Outline;
        internal Vector2 Shift;
        internal Vector2 Position=>Center+Shift;
        internal float Angle;
        Vector2 velocity,impulse;
        float spin,torque,delay;
        internal Plate(List<Vector2> points)
        {
            Edges=points;
            Vector2 c=Vector2.zero;float area=0;
            for(int i=0;i<points.Count;i++){
                var a=points[i];var b=points[(i+1)%points.Count];
                float cross=a.x*b.y-b.x*a.y;
                c+=(a+b)*cross;area+=cross;
            }
            Area=Abs(area)*.5f;
            Center=Area>.001f?c/(3*area):points[0];Tip=Center;
            Need=Clamp(.64f+Sqrt(Area)*.0075f,.8f,1.31f);
        }
        internal void Chip(Random rng)
        {
            float R()=>(float)rng.NextDouble();
            Outline=new List<Vector2>(Edges.Count+3);
            float radius=.66f+.32f*R();
            for(int i=0;i<Edges.Count;i++){
                var a=Edges[i];
                var b=Edges[(i+1)%Edges.Count];
                float scale=Min(1,radius*(.84f+.28f*R()));
                Outline.Add((a-Center)*scale);
                if((b-a).sqrMagnitude>450 && R()<.4f)
                    Outline.Add((Vector2.Lerp(a,b,.28f+.44f*R())-Center)*Min(1,scale*(.77f+.39f*R())));
            }
            Angle=(R()-.5f)*.33f;
        }

        internal void Shake(Vector2 hit,Random rng,bool fresh)
        {
            if(Work>=1)return;
            float R()=>(float)rng.NextDouble();
            var radial=Position-hit;
            float distance=radial.magnitude;
            var dir=distance>.01f?radial/distance:Vector2.right;
            float amplitude=(fresh?24:19)*(.75f+.5f*R())/(1+distance/159);
            var tangent=new Vector2(-dir.y,dir.x);
            float lag=distance/2550;
            delay=impulse==Vector2.zero?lag:Min(delay,lag);
            impulse+=(dir+tangent*(R()-.5f)*1.45f)*(amplitude*4.8f);
            torque+=(R()-.5f)*amplitude*.24f;
        }

        internal void Advance(float dt)
        {
            if(Crushed>0){Crushed+=dt;return;}
            if(delay>0){
                float pending=Min(dt,delay);
                Slide(pending);
                delay-=pending;dt-=pending;
                if(delay>0)return;
            }
            if(impulse!=Vector2.zero||torque!=0){
                velocity=Vector2.ClampMagnitude(velocity+impulse,155);
                spin=Clamp(spin+torque,-2.6f,2.6f);
                impulse=Vector2.zero;torque=0;
            }
            Slide(dt);
        }

        // Integrate drag from the current position. No spring, target or
        // reset on the next strike. The rim only stops the outward component.
        void Slide(float dt)
        {
            if(dt<=0||velocity==Vector2.zero&&spin==0)return;
            const float friction=9;
            float decay=Exp(-friction*dt),travel=(1-decay)/friction;
            var next=Shift+velocity*travel;
            float x=Max(Abs(Center.x),X-5),y=Max(Abs(Center.y),Y-5);
            Shift=new Vector2(Clamp(next.x,-x-Center.x,x-Center.x),Clamp(next.y,-y-Center.y,y-Center.y));
            if(Shift.x!=next.x)velocity.x=0;
            if(Shift.y!=next.y)velocity.y=0;
            Angle+=spin*travel;
            velocity*=decay;spin*=decay;
            if(velocity.sqrMagnitude<.04f)velocity=Vector2.zero;
            if(Abs(spin)<.004f)spin=0;
        }

        internal bool Contains(Vector2 p)
        {
            for(int j=0;j<Edges.Count;j++){
                Vector2 v=Edges[(j+1)%Edges.Count]-Edges[j],u=p-Edges[j];
                if(v.x*u.y-v.y*u.x<-.01f)return false;
            }
            return true;
        }
        // Clip the convex face against the perpendicular bisectors of the sites.
        internal IEnumerable<Plate> Split(List<Vector2> seeds)
        {
            var a=new List<Vector2>(16);var b=new List<Vector2>(16);
            foreach(var s in seeds){
                a.Clear();a.AddRange(Edges);
                foreach(var other in seeds){
                    if(s==other)continue;
                    var axis=other-s;float d=(other.sqrMagnitude-s.sqrMagnitude)*.5f;
                    b.Clear();
                    for(int i=0;i<a.Count;i++){
                        var p=a[i];var q=a[(i+1)%a.Count];
                        float u=Vector2.Dot(p,axis)-d,v=Vector2.Dot(q,axis)-d;
                        if(u<=0)b.Add(p);
                        if(u*v<0)b.Add(Vector2.Lerp(p,q,u/(u-v)));
                    }
                    (a,b)=(b,a);
                }
                if(a.Count>=3){
                    var face=new Plate(new List<Vector2>(a));
                    if(face.Area>.01f)yield return face;
                }
            }
        }
    }
    internal readonly List<Plate> Thick=new(){new Plate(new(){new(-X,-Y),new(X,-Y),new(X,Y),new(-X,Y)})};
    internal readonly List<Plate> Chips=new();
    readonly Random random;
    // Cosmetic impulses must not change subsequent fracture sites or scores.
    readonly Random shake=new(1723);
    internal int Hits,Strike,Even,Force;
    readonly int Tool;
    internal int Score=>Strike+Even+Force;
    internal Vector2 Hand;
    internal float Finish,Coarse,Melt,Swing,Angle;
    float Speed;
    internal bool Flat,Pressed;
    internal bool Done=>Finish>2.15f;
    internal bool Ready=>Thick.Count==0&&Coarse<=.11f;
    internal Action<bool> Impact;
    internal Action Grind;
    internal Action Stop;
    float balance,precision,effort,control,wait,misses,distance,lastSound,time,elapsed,stroke;
    bool touched;
    Vector2 start,last,lastTool;
    readonly IceTray tray;
    internal Vector2 TrayOffset=>tray?.Offset??Vector2.zero;
    internal CrushedIce(Random rng,int tool,float supportPenalty=0,bool bothMissing=false){
        random=rng;Tool=tool;
        if(supportPenalty>0)tray=new IceTray(supportPenalty,bothMissing);
    }
    float Rand()=>(float)random.NextDouble();
    internal void Move(Vector2 hand,Vector2 raw,bool held,float dt)
    {
        if(Finish>0){Finish+=dt;return;}
        time+=dt;Swing=Max(0,Swing-dt);
        foreach(var t in Thick)t.Age+=dt;
        foreach(var q in Chips)q.Advance(dt);
        // Hand, previous contact, fracture sites and grinding are all tray-local.
        // Only raw mouse travel classifies taps. A sliding tray cannot start a drag.
        if(tray!=null){
            tray.Advance(dt);
            hand-=tray.Offset;
        }
        Hand=new Vector2(Clamp(hand.x,-X-10,X+10),Clamp(hand.y,-Y-10,Y+10));
        if(held&&!Pressed&&Abs(hand.x)<X+31&&Abs(hand.y)<Y+28){
            start=raw;last=Hand;lastTool=Hand+TrayOffset;
            Flat=false;Pressed=true;touched=false;Speed=elapsed=stroke=distance=wait=0;
        }
        if(Pressed){
            elapsed+=dt;
            if((raw-start).sqrMagnitude>=324)Flat=true;
            float d=Vector2.Distance(last,Hand);
            if(Flat&&d>.64f){
                float v=Clamp(d/Max(.001f,Min(.14f,elapsed)),35,2400);
                Speed=Speed==0?v:Lerp(Speed,v,1-Exp(-elapsed*19));
                // Work is relative to the ice. The tray only receives travel from
                // the tool itself, so its own coast cannot pull it backwards.
                var tool=Hand+TrayOffset;
                Sweep(last,Hand,Speed,tool-lastTool);
                lastTool=tool;last=Hand;elapsed=0;stroke=.105f;
            }
            if(!held){
                if(!Flat)Hit(Hand);
                else if(!touched)misses++;
                Pressed=Flat=false;Stop?.Invoke();
            }
        }
        if(stroke>0&&(stroke-=dt)<=0)Stop?.Invoke();
        Angle=Lerp(Angle,Flat?1:0,1-Exp(-dt*25));
        if(!Pressed&&Ready){
            wait+=dt;
            if(wait>=.65f){
                Finish=.001f;Stop?.Invoke();
                Strike=RoundToInt(40*Clamp01(.25f*balance+.75f*precision));
                Even=RoundToInt(40*Clamp01(1-1.9f*Coarse-1.45f*Melt));
                Force=RoundToInt(20*Clamp01(control/Max(1,effort)-.05f*misses));
            }
        }else wait=0;
    }
    void Break(Plate t,Vector2 p,float quality)
    {
        Thick.Remove(t);precision+=t.Area*quality/Area;
        var seeds=new List<Vector2>();
        int count=Max(2,RoundToInt(t.Area/(1970+(1-quality)*900)));
        float x=t.Edges.Min(a=>a.x),w=t.Edges.Max(a=>a.x)-x,y=t.Edges.Min(a=>a.y),h=t.Edges.Max(a=>a.y)-y;
        // A small minimum separation avoids slivers without forcing sites
        // into an even grid. A few lie closer to the point of impact.
        float minDistance2=t.Area/count*.072f;
        for(int i=0;i<count;i++){
            for(int attempt=0;attempt<36;attempt++){
                var site=new Vector2(x+w*Rand(),y+h*Rand());
                if(!t.Contains(site))continue;
                if(i%4==1)site=Vector2.Lerp(site,p,.22f+.42f*Rand());
                bool clear=true;
                foreach(var other in seeds)if((other-site).sqrMagnitude<minDistance2){clear=false;break;}
                if(!clear)continue;
                seeds.Add(site);break;
            }
        }
        if(seeds.Count==0)seeds.Add(t.Center);
        foreach(var chip in t.Split(seeds)){
            chip.Shade=Rand();
            chip.Chip(shake);
            Chips.Add(chip);
        }
    }
    void Split(Plate t,Vector2 p,bool first,float quality,int depth=0)
    {
        var origin=Vector2.Lerp(p,t.Center,.012f);
        float a=(first?-PI*.5f:0)-.06f+.12f*Rand();
        var sites=new List<Vector2>();
        for(int i=0;i<3;i++){
            float phi=a+2*PI*i/3+(Rand()-.5f)*.31f;
            sites.Add(origin+40*new Vector2(Cos(phi),Sin(phi)));
        }
        var parts=t.Split(sites).ToList();
        float largest=parts.Count==0?1:parts.Max(r=>r.Area)/t.Area;
        if(!first&&largest>.89f){
            if(depth>=2)Break(t,p,.24f);
            else Split(t,Vector2.Lerp(t.Center,p,.29f),false,Max(.25f,quality*.8f),depth+1);
            return;
        }
        Thick.Remove(t);
        if(first)balance=Clamp01(1-Max(0,largest-.38f)*3);
        foreach(var z in parts){
            z.Origin=origin;z.Scar=first?0:Min(.49f,t.Scar+(1-quality)*.36f);
            z.Tip=Vector2.Lerp(z.Center,z.Edges[random.Next(z.Edges.Count)],.08f+Rand()*.18f);
            Thick.Add(z);
            if(z.Area<(first?14600:25400))Break(z,p,first?balance:quality*(1-t.Scar));
        }
    }
    internal void Hit(Vector2 p)
    {
        p=new Vector2(Clamp(p.x,-X+.5f,X-.5f),Clamp(p.y,-Y+.5f,Y-.5f));
        Swing=.18f;
        int existing=Chips.Count;
        var t=Thick.Find(z=>z.Contains(p));
        if(t!=null){
            if(Hits++==0)Split(t,p,true,1);
            else{
                float d=Vector2.Distance(p,t.Tip),reach=Tool==1?32:Tool==2?44:38;
                float quality=1-.47f*InverseLerp(2,reach,d);
                float size=Tool==1?63400:Tool==2?75900:68900;
                if(t.Area<=Lerp(27500,size,(1-InverseLerp(7,reach,d))/.62f))Break(t,p,quality*(1-t.Scar));
                else Split(t,p,false,quality);
            }
            Impact?.Invoke(true);
        }else{
            float radius=Tool==1?39:Tool==2?58:49;
            bool got=false;
            foreach(var q in Chips){
                float d=Vector2.Distance(q.Position,p);bool direct=q.Contains(p-q.Shift);
                if(!direct&&d>=radius)continue;
                if(q.Work<1)got=true;
                Apply(q,Max(direct?1.14f:0,1.23f-1.15f*Pow(d/radius,1.8f))*(Tool==1?.93f:Tool==2?1.22f:1),
                    1-.58f*InverseLerp(5,radius,d));
            }
            if(!got)misses++;
            Impact?.Invoke(got);
        }
        for(int i=0;i<Chips.Count;i++)Chips[i].Shake(p,shake,i>=existing);
        tray?.Strike(p);
        Count();
    }
    void Apply(Plate q,float work,float accuracy)
    {
        if(work<=0)return;
        effort+=q.Area*work;control+=q.Area*work*accuracy;
        if(q.Work<1)touched=true;
        q.Work+=work/q.Need;
        q.Wet=InverseLerp(2.1f,3.55f,q.Work);
        if(q.Work>=1&&q.Crushed==0)q.Crushed=.001f;
    }
    internal void Sweep(Vector2 a,Vector2 b,float speed,Vector2? toolTravel=null)
    {
        float d=Vector2.Distance(a,b);if(d<.01f)return;
        int n=Max(1,CeilToInt(d/4));float step=d/n;
        float rx=Tool==1?32:Tool==2?43:36,ry=Tool==1?79:Tool==2?77:78;
        Vector2 dir=(b-a)/d;
        float span=1/new Vector2(dir.x/(rx*1.333f),dir.y/(ry*2.1f)).magnitude;
        float power=(Tool==1?.95f:Tool==2?1.1f:1)*(2.3f-.94f*InverseLerp(65,234,speed)-.69f*InverseLerp(720,1470,speed));
        float accuracy=InverseLerp(52,290,speed)*(1-InverseLerp(645,1440,speed));
        bool coarse=false,contact=false;
        foreach(var q in Chips){
            var center=q.Position;
            if(center.x<Min(a.x,b.x)-rx||center.x>Max(a.x,b.x)+rx||center.y<Min(a.y,b.y)-ry-17||center.y>Max(a.y,b.y)+ry+17)continue;
            float exposure=0;
            for(int j=0;j<n;j++){
                var p=Vector2.Lerp(a,b,(j+.5f)/n)-center;
                float x=p.x/rx,y=Max(0,Abs(p.y)-ry+12)/29;
                exposure+=Max(0,1-x*x-y*y)*step/span;
            }
            if(exposure<=0)continue;
            contact=true;
            coarse|=q.Work<1;Apply(q,exposure*power,accuracy);
        }
        if(contact)tray?.Drag(toolTravel??(b-a),speed);
        if(coarse){
            distance+=d;
            if(distance>=74||lastSound<=0){
                if(lastSound<=0||time-lastSound>=.13f){Grind?.Invoke();lastSound=time;distance=0;}
            }
        }else Stop?.Invoke();
        Count();
    }
    void Count()
    {
        float coarse=0,wet=0;
        foreach(var q in Chips){
            wet+=q.Area*q.Wet;
            if(q.Work<1)coarse+=q.Area;
        }
        Coarse=Clamp01(coarse/Area);Melt=Clamp01(wet/Area);
    }
}

// An unsupported tray slides as a single unit. Integrate constant friction
// over the remaining travel. A new impact may redirect it, never recenter it.
internal sealed class IceTray
{
    const float StopTime=.15f;
    readonly float strength,minimum,limit;
    Vector2 velocity;
    float remaining;
    internal Vector2 Offset{get;private set;}
    internal IceTray(float penalty,bool bothMissing){
        strength=penalty*1.5f;
        minimum=bothMissing?3:2;
        limit=Min(28,strength*(bothMissing?14:10));
    }
    void Push(Vector2 travel){
        velocity=(velocity*(remaining*.5f)+travel*strength)*(2/StopTime);
        remaining=StopTime;
    }
    internal void Strike(Vector2 point){
        float r=new Vector2(point.x/CrushedIce.X,point.y/CrushedIce.Y).magnitude;
        if(r<=.06f)return;
        float distance=(minimum+3*InverseLerp(.28f,1,r))*SmoothStep(0,1,InverseLerp(.06f,.16f,r));
        Push(point.normalized*distance);
    }
    internal void Drag(Vector2 delta,float speed){
        if(delta.sqrMagnitude<.0001f)return;
        // A normal sweep pulls the tray roughly 2% of the tool's travel.
        // Fast scrubbing pulls harder, with no sudden onset at the scoring limit.
        float traction=.006f+.008f*SmoothStep(0,1,InverseLerp(50,350,speed))
            +.026f*InverseLerp(645,1440,speed);
        Push(delta*traction);
    }
    internal void Advance(float dt){
        if(remaining<=0||dt<=0)return;
        float step=Min(dt,remaining),u=step/remaining;
        Vector2 next=Offset+velocity*(step*(1-.5f*u));
        if(next.sqrMagnitude>=limit*limit){
            Offset=Vector2.ClampMagnitude(next,limit);
            velocity=Vector2.zero;remaining=0;
            return;
        }
        Offset=next;
        velocity*=1-u;
        remaining-=step;
    }
}
