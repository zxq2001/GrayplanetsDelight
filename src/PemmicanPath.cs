using UnityEngine;
using Random=System.Random;

namespace GrayplanetsDelight;

// Same y-down work surface as WrapPath. All contact is sampled from the
// game's integrated hand position, never from the raw mouse coordinates.
internal sealed class PemmicanPath
{
    internal readonly struct Line
    {
        internal readonly Vector2 Start,Dir,Normal;
        internal readonly float Length;
        internal Line(Vector2 a,Vector2 b)
        {
            Start=a;
            Length=(b-a).magnitude;
            Dir=(b-a)/Length;
            Normal=new Vector2(Dir.y,-Dir.x);
        }
        internal float Along(Vector2 p)=>Vector2.Dot(p-Start,Dir);
        internal float Across(Vector2 p)=>Vector2.Dot(p-Start,Normal);
        internal Vector2 At(float d,float offset=0)=>Start+Dir*d+Normal*offset;
    }
    internal static readonly Vector2 Center=new(200,197);
    internal readonly Line[] Cuts=new Line[3],Edges=new Line[3];
    internal readonly Vector2[] Piles=new Vector2[3],Trail=new Vector2[256];
    internal readonly float[] Amount=new float[3];
    internal readonly FryWindow Window;
    internal int Stage {get;private set;}
    internal float Age {get;private set;}
    internal float Limit=>Stage==2?1f:.8f;
    internal int Points {get;private set;}
    internal bool Press=>Stage==3;
    internal bool Pan=>Press && Age>=.38f;
    internal float LimbPenalty,SupportPenalty;
    readonly float[] rotationDegrees=new float[2];
    readonly Vector2[] crossStart=new Vector2[2],beforeGather=new Vector2[2];
    internal float SlipScale=>LimbPenalty==0?1+.22f*Mathf.Clamp01(SupportPenalty):1;
    void Gather(float fraction){
        for(int i=0;i<2;i++){
            var offset=Vector2.Lerp(beforeGather[i],crossStart[i],fraction)-FoodCenter(i);
            Cuts[i]=Shift(Cuts[i],offset);
            Edges[i]=Shift(Edges[i],offset);
        }
        CrossAxis();
    }
    internal Vector2 FoodCenter(int i)=>Cuts[i].At(Cuts[i].Length*.5f);
    internal Vector2 FoodShift(int i)=>FoodCenter(i)-new Vector2(i==0?126:274,197);

    // The blade only pushes material it actually traverses. Integrate lateral
    // travel, not frame count: holding still cannot roll the fruit away.
    void PushFood(Vector2 a,Vector2 b)
    {
        var axis=Cuts[Stage];
        float lateral=Vector2.Dot(b-a,axis.Normal);
        if(Mathf.Abs(lateral)<.001f)return;
        for(int i=0;i<2;i++){
            if(Stage!=2 && Stage!=i)continue;
            var center=FoodCenter(i);
            float u=axis.Along(center),r=i==0?41:53;
            float first=axis.Along(a),last=axis.Along(b);
            float overlap=Mathf.Min(u+r,Mathf.Max(first,last))-Mathf.Max(u-r,Mathf.Min(first,last));
            if(overlap<0)continue;
            float contact=Mathf.Abs(last-first)<.001f?1:overlap/Mathf.Abs(last-first);
            float push=lateral*SupportPenalty*SlipScale*contact;
            if(Stage==2){
                var delta=center-crossStart[i]+axis.Normal*(push*(i==0?.29f:.48f));
                Vector2 travel=crossStart[i]+Vector2.ClampMagnitude(delta,(i==0?8:10)*SlipScale)-center;
                Cuts[i]=Shift(Cuts[i],travel);
                Edges[i]=Shift(Edges[i],travel);
            }else{
                float max=(i==0?5:15)*SlipScale;
                var offset=FoodShift(i)+axis.Normal*(push*(i==0?.32f:.66f));
                center+=Vector2.ClampMagnitude(offset,(i==0?6.2f:19.8f)*SlipScale)-FoodShift(i);
                float next=Mathf.Clamp(rotationDegrees[i]+push*(i==0?.28f:.7f),-max,max);
                float angle=(next-rotationDegrees[i])*Mathf.Deg2Rad;
                rotationDegrees[i]=next;
                Vector2 half=(axis.Dir*Mathf.Cos(angle)-axis.Normal*Mathf.Sin(angle))*(axis.Length*.5f);
                Cuts[i]=new Line(center-half,center+half);
            }
        }
        if(Stage==2)CrossAxis();
    }
    static Line Shift(Line line,Vector2 delta)=>new(line.Start+delta,line.At(line.Length)+delta);
    void CrossAxis(){
        Vector2 a=FoodCenter(0),b=FoodCenter(1),extra=(b-a).normalized*72;
        Cuts[2]=new Line(a-extra,b+extra);
    }
    internal int Side;
    internal float Sway=>Pan?LimbPenalty*2.5f*Mathf.Sin((Age-.38f)*9):0;
    internal Vector2 TurnerTip(Vector2 point)
    {
        if(Sway==0)return point;
        // Rotate the tool about the wrist. The visible tip is the pressure sample.
        Vector2 Handle(float angle)=>new Vector2(Mathf.Sin(angle*Mathf.Deg2Rad),Mathf.Cos(angle*Mathf.Deg2Rad))*(277/WrapPath.Scale);
        return point+Handle(Side*35)-Handle(Side*35+Sway);
    }
    internal bool Heating {get;private set;}
    internal bool Done {get;private set;}
    internal bool Alert {get;private set;}
    internal bool Hit {get;private set;}
    internal string Hint {get;private set;}="";
    internal float Heat {get;private set;}
    internal int Score {get;private set;}
    internal float Doneness=>(float)Window.Doneness(Heat);
    int missed;
    double total;
    float distance,error,back,elapsed,message;
    bool timing,late,invalid,through;

    internal PemmicanPath(Random rng,int intel)
    {
        float Range(float low,float high)=>Mathf.Lerp(low,high,(float)rng.NextDouble());
        Line Axis(float x,float radius,float angle)
        {
            var center=new Vector2(x,197);
            var half=new Vector2(-Mathf.Sin(angle),Mathf.Cos(angle))*radius;
            return new Line(center-half,center+half);
        }
        Cuts[0]=Axis(126,56,Range(-.37f,.37f));
        Cuts[1]=Axis(274,68,Range(-.98f,.98f)+(rng.Next(2)==1?Mathf.PI:0));
        Cuts[2]=new Line(new Vector2(54,197),new Vector2(346,197));
        float rotation=Range(-.45f,.45f);
        for(int i=0;i<3;i++){
            float a=-Mathf.PI/2+rotation+i*2*Mathf.PI/3+Range(-.18f,.18f);
            Piles[i]=Center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*Range(44,58);
        }
        Window=new FryWindow(rng,intel,1.0/4.32);
    }

    internal void Sample(Vector2 p)
    {
        if(Points==0 || invalid || through)return;
        var line=Cuts[Stage];
        var prev=Trail[Points-1];
        float from=line.Along(prev),to=line.Along(p);
        through=to>=line.Length;
        if(through)p=Vector2.Lerp(prev,p,(line.Length-from)/(to-from));
        if(to< -28 || Mathf.Abs(line.Across(p))>35){invalid=true;return;}
        float delta=Vector2.Distance(prev,p);
        if(delta<.4f && !through)return;
        if(SupportPenalty>0 && !through){
            PushFood(prev,p);
            line=Cuts[Stage];
            from=line.Along(prev);to=line.Along(p);
            through=to>=line.Length;
        }
        distance+=delta;
        error+=delta*.5f*(Mathf.Abs(line.Across(prev))+Mathf.Abs(line.Across(p)));
        back+=Mathf.Max(0,from-to);
        if(Points==Trail.Length){
            // Downsample just the on-screen trail. The running error is lossless.
            for(int i=1;i<Points/2;i++)Trail[i]=Trail[2*i];
            Points/=2;
        }
        Trail[Points++]=p;
    }
    void Show(string text,float seconds=.5f){Hint=text;message=seconds;}
    internal void Advance(Vector2 p,bool down,bool held,float dt)
    {
        Alert=Hit=false;
        if(Done)return;
        Age+=dt;
        if((message-=dt)<=0)Hint="";
        if(Press){PressStep(TurnerTip(p),down,held,dt);return;}
        if(Stage==2 && Age-dt<.16f && !timing)Gather(Mathf.SmoothStep(0,1,Age/.16f));
        if(Stage>0 && Age<.16f)return;
        if(timing){
            elapsed+=dt;
            if(!late && elapsed>Limit)late=Alert=true;
            if(late)Hint=L.T("hint.time");
        }
        var line=Cuts[Stage];
        if(Points==0 && down && held){
            if(Vector2.Distance(p,line.Start)>19){Show(L.T("pemmican.start"));return;}
            timing=true;
            invalid=through=false;
            distance=error=back=0;
            Trail[Points++]=p;
            if(!late)Hint="";
        }
        if(Points==0)return;
        Sample(p);
        line=Cuts[Stage];
        if(!invalid && !through && held)return;
        var start=Trail[0];
        var end=Trail[Points-1];
        Points=0;
        if(invalid || line.Along(end)<line.Length-9){
            missed++;
            Show(late?L.T("hint.time"):L.T("pemmican.retry"));
            return;
        }
        var move=end-start;
        float angle=Mathf.Abs(Mathf.Atan2(Vector2.Dot(move,line.Normal),Vector2.Dot(move,line.Dir)))*Mathf.Rad2Deg;
        float track=Mathf.Clamp01(1-(error/distance-1.5f)/15);
        float direction=Mathf.Clamp01(1-(angle-1)/14);
        int penalty=late?Mathf.Min(30,5*Mathf.CeilToInt((elapsed-Limit)*4)):0;
        float result=70*track+30*direction-Mathf.Min(20,back*.6f)-Mathf.Min(30,missed*10)-penalty;
        int value=Mathf.FloorToInt(Mathf.Clamp(result,0,100)+.5f);
        total+=value*(Stage==2?.16:.12);
        Show(late?L.T("hint.time"):value>=90?L.T("hint.perfect"):L.T("pemmican.cut"),.3f);
        Edges[Stage++]=new Line(start,end);
        if(Stage==2){
            for(int i=0;i<2;i++){
                beforeGather[i]=FoodCenter(i);
                crossStart[i]=Center+new Vector2(i==0?-48:48,(beforeGather[i].y-Center.y)*.4f);
            }
            CrossAxis();
        }
        Hit=true;
        timing=late=false;
        missed=0;
        Age=elapsed=0;
    }
    void PressStep(Vector2 p,bool down,bool held,float dt)
    {
        if(Age<.53f)return;
        if(!Heating){
            if(!down || !held)return;
            if(Vector2.Distance(p,Center)>111){Show(L.T("pemmican.pan"));return;}
            Heating=true;
            Hint="";
            return;
        }
        float active=Mathf.Min(dt,(float)((1-Heat)/Window.Speed));
        Heat=Mathf.Clamp01(Heat+(float)(dt*Window.Speed));
        for(int i=0;i<3;i++){
            if(Amount[i]>=1)continue;
            float contact=Mathf.Clamp01((35-Vector2.Distance(p,Piles[i]))/14);
            Amount[i]=Mathf.Clamp01(Amount[i]+active*contact/.45f);
            if(Amount[i]>=1)Hit=true;
        }
        if(held && Heat<1)return;
        double uniformity=(Amount[0]+Amount[1]+Amount[2])/3.0;
        Score=Mathf.Clamp((int)System.Math.Floor(total+40*uniformity+.20*Window.Score(Heat)+.5),0,100);
        Heating=false;
        Done=true;
    }
}
