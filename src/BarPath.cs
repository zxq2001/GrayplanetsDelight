using UnityEngine;

namespace GrayplanetsDelight;

// Match the prototype's 400-unit workspace. The native hand is sampled once per physics tick.
internal sealed class BarPath
{
    internal const int Count=40;
    internal const float Mid=184,Depth=54,Half=Depth*1.35f/2,Goal=110,Margin=6,Limit=6,PressRate=.85f;
    internal static readonly Vector2 Start=new(319,Mid);
    internal readonly int PushSide;
    internal bool Single=>PushSide!=0;
    internal bool Forming=>Phase==Stage.Gather || Phase==Stage.Rebound;
    internal string StartHint=>PushSide<0?L.T("bar.startLeft"):L.T("bar.startRight");
    internal string EndName=>PushSide<0?L.T("bar.left"):L.T("bar.right");
    internal Vector2 Origin=>Single?new Vector2(200+PushSide*(2*139-Goal-20),Mid):Start;
    // Keep one edge at its final position; double travel and tolerance on the moving side.
    internal float PairPenalty;
    internal bool DoublePress;
    float pressTime;
    internal Vector2 PressPoint(Vector2 hand)=>!DoublePress||!Held||Phase!=Stage.Press?hand:
        hand+new Vector2(4.4f*Mathf.Sin(pressTime*26),3.6f*Mathf.Sin(pressTime*33))*PairPenalty;
    internal float PressureRate=>1+PairPenalty*(.24f*Mathf.Sin(pressTime*11)+.14f*Mathf.Sin(pressTime*19));
    // Both stumps push a little out of step. The centre sways in the loose
    // portion only, so the two edges agree with the guide at release.
    float Uneven=>Phase==Stage.Gather && Held && PairPenalty>0?
        3.6f*PairPenalty*Mathf.Sin(Time*9)*Mathf.SmoothStep(0,1,(139-Gap)/9)*
        Mathf.SmoothStep(0,1,(Gap-Goal-Margin)/10):0;
    internal float Shift=>Forming?Uneven+PushSide*(Gap-Goal)*
        (Phase==Stage.Rebound?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.42f,Age)):1):0;
    internal enum Stage { Gather, Rebound, Press, Finish }
    internal Stage Phase {get;private set;}
    internal readonly float[] Height=new float[Count],Density=new float[Count];
    internal readonly float[] CrackTime=new float[Count];
    internal float GripOffset {get;private set;}
    internal float Gap {get;private set;}=139;
    internal float Age {get;private set;}
    internal float Time {get;private set;}
    internal float Elapsed {get;private set;}
    internal float Final=>Phase==Stage.Finish?Mathf.SmoothStep(0,1,Age/.33f):0;
    internal int Score {get;private set;}
    internal bool Done=>Phase==Stage.Finish && Age>=.55f;
    internal bool Held {get;private set;}
    internal bool Alert {get;private set;}
    internal bool Placed {get;private set;}
    internal string Hint {get;private set;}=L.T("bar.startRight");
    bool started,late;
    float speed,ends,sideScore,notice;
    int penalty;

    internal BarPath(System.Random rng,int pushSide=0)
    {
        PushSide=pushSide;
        Hint=StartHint;
        float a=(float)rng.NextDouble()*6,b=(float)rng.NextDouble()*6;
        for(int i=0;i<Count;i++){
            Height[i]=Mathf.Clamp(.98f+.28f*Mathf.Cos(i*.34f+a)+.14f*Mathf.Cos(i*.58f+b)
                +((float)rng.NextDouble()-.5f)*.07f,.68f,1.38f);
            CrackTime[i]=-1;
        }
    }
    internal float Offset(int i)
    {
        float d=Density[i];
        return d<=1?(22*Height[i]+6*Mathf.Sin(i*.52f))*(1-d):Mathf.Max(-Margin,-20*(d-1));
    }
    internal bool Fits(int i)=>Mathf.Abs(Offset(i))<=Margin;
    internal bool Ready {
        get {for(int i=0;i<Count;i++)if(!Fits(i))return false;return true;}
    }
    internal float X(float i)=>200+(i*6-117)*Gap/120;
    float LocalX(float x)=>(x-200)*120/Gap;
    internal float Rim(int i)=>Half+Offset(i)*(1-Final)-Final*(i==0||i==Count-1?8:i==1||i==Count-2?2:0);

    internal void Physics(Vector2 hand,float dt)
    {
        if(Phase==Stage.Gather){
            if(!Held){Gap=Mathf.Lerp(Gap,139,1-Mathf.Exp(-11.18f*dt));return;}
            speed=Mathf.Lerp(speed,57,dt*8);
            Gap=Mathf.Max(Goal-Margin-4,Gap-speed*dt);
        }else if(Phase==Stage.Press && Held){
            pressTime+=dt;
            hand=PressPoint(hand);
            float x=LocalX(hand.x),pressure=PressureRate*(1-Mathf.InverseLerp(10,52,Mathf.Abs(hand.y-Mid)));
            for(int i=0;i<Count;i++){
                float r=Mathf.Abs(6*i-117-x);
                if(r>=26)continue;
                float old=Density[i];
                // Stop at the inner edge of the band. Cracks cost points but cannot block completion.
                Density[i]=Mathf.Min(1+Margin/20,old+PressRate*dt*(1-r/26)*pressure/
                    (Height[i]*.235f*(.48f+2.16f*old*old)));
                if(old<1.25f && Density[i]>=1.25f)CrackTime[i]=Time;
            }
        }
    }
    void Say(string text,float duration=.45f){Hint=text;notice=duration;}
    void Retry(string text,int loss)
    {
        penalty=Mathf.Min(24,penalty+loss);
        Alert=true;Say(text);
    }
    void Release(Vector2 hand)
    {
        Held=false;
        if(Phase==Stage.Gather){
            float error=Gap+4-Goal;
            if(error>Margin){speed=0;Retry(L.T("bar.loose"),6);return;}
            sideScore=30*Mathf.Clamp01(1-Mathf.Abs(error)/11)+10*(1-Mathf.InverseLerp(4,30,Mathf.Abs(hand.y-Mid)));
            ends=Gap;Phase=Stage.Rebound;Age=0;Placed=true;
            Say(error>5?L.T("bar.soft"):error< -5?L.T("bar.tight"):sideScore>=38?L.T("hint.perfect"):L.T("hint.good"),.38f);
            return;
        }
        if(!Ready){Retry(L.T("bar.retry"),4);return;}
        float even=0;
        for(int i=0;i<Count;i++)
            even+=Mathf.Clamp01(1-Mathf.Abs(Offset(i))*.075f-(Density[i]>1.25f?.16f:0));
        Score=Mathf.RoundToInt(Mathf.Clamp(sideScore+60*even/Count-penalty-Mathf.Clamp((Elapsed-Limit)*12,0,24),0,100));
        Phase=Stage.Finish;Age=0;Placed=true;
        Say(Score>=94?L.T("hint.perfect"):Score>=75?L.T("hint.good"):L.T("bar.done"),.55f);
    }
    internal void Advance(Vector2 hand,bool click,bool held,float dt)
    {
        Alert=Placed=false;
        Age+=dt;Time+=dt;notice-=dt;
        if(Phase==Stage.Finish){Gap=Mathf.Lerp(Gap,Goal,1-Mathf.Exp(-5.66f*dt));return;}
        if(Phase==Stage.Rebound){
            Gap=ends+4*Mathf.SmoothStep(0,1,Age/.3f);
            if(Age<.42f)return;
            Phase=Stage.Press;Age=0;Hint=L.T("bar.flat");return;
        }
        if(started){
            Elapsed+=dt;
            if(!late && Elapsed>Limit){late=Alert=true;Say(L.T("hint.time"),.57f);}
        }
        if(!Held && click && held){
            if(Phase==Stage.Gather){
                if(Mathf.Abs(hand.x-Origin.x)>29 || Mathf.Abs(hand.y-Mid)>43){Say(StartHint);return;}
                // Keep the point actually grabbed as the ends move inward.
                GripOffset=(hand.x-200-Shift)*(PushSide<0?-1:1)-Gap;
            }else if(Mathf.Abs(hand.x-200)>144 || Mathf.Abs(hand.y-Mid)>61){Say(L.T("bar.aim"));return;}
            Held=started=true;notice=0;
        }
        if(Held && (!held || (Phase==Stage.Gather && Gap<=Goal-Margin-4))){Release(hand);return;}
        if(notice>0)return;
        if(Phase==Stage.Gather)Hint=!Held?StartHint:Gap>Goal?L.T("bar.push"):L.T("hint.release");
        else{
            hand=PressPoint(hand);
            int i=Mathf.Clamp(Mathf.RoundToInt((LocalX(hand.x)+117)/6),0,Count-1);
            Hint=Ready?L.T("hint.release"):!Held?L.T("bar.flat"):Mathf.Abs(hand.y-Mid)>41?L.T("bar.middle"):
                Density[i]>1.25f?L.T("bar.crack"):L.T("bar.smooth");
        }
    }
}
