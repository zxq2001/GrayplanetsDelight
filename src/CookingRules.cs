using System;

namespace GrayplanetsDelight;

internal readonly struct FryWindow
{
    public readonly double Left,Right,Target,Speed;
    public FryWindow(Random rng,int intelligence,int side)
        : this(rng,intelligence,(side==0?.20:.24)*1.30/.90) {}
    public FryWindow(Random rng,int intelligence,double speed)
    {
        Speed=speed;
        double width=.50-.44*Math.Clamp(intelligence/25.0,0,1);
        Target=.5+.30*rng.NextDouble();
        // Keep the final five percent clear of the timing hint.
        double first=Math.Max(.30,Target-width),last=Math.Min(Target,.95-width);
        Left=first+(last-first)*rng.NextDouble();
        Right=Left+width;
    }
    // The hint is flat across the whole possible region. No pixel singles out Target.
    public double Light(double x)=>Light(x,Left,Right);
    internal static double Light(double x,double left,double right)=>Math.Clamp(1-Math.Max(left-x,x-right)/.085,0,1);
    public double Score(double heat)=>100*Math.Exp(-Math.Pow((heat-Target)/.14,2));
    // 0 = batter, 1 = set, 2 = perfectly cooked, 3 = overdone, 4 = burnt.
    public double Doneness(double heat)=>heat<=Target
        ? 2*Math.Clamp(heat/Target,0,1)
        : 2+2*Math.Clamp((heat-Target)/(1-Target),0,1);
}

internal sealed class StirPath
{
    const double Ideal=2.5;
    readonly double Goal,startRange,holdRange,warnRange,perfectRange,falloff;
    internal bool Refined {get;}
    internal bool PotAssisted {get;set;}
    double Tolerance=>(Refined?.85:.55)+(PotAssisted?.2:0);
    // At most .39 off the line, just inside the cursor limit (300 / 215).
    double TrackError(double radius)=>Math.Max(0,Math.Abs(radius-1)-(PotAssisted?.02:0));
    internal bool CanDip(double radius)=>TrackError(radius)<=startRange;
    internal StirPath(bool refined=false)
    {
        Refined=refined;
        Goal=(refined?4:5)*Math.PI;
        startRange=refined?.18:.12;
        holdRange=refined?.37:.29;
        warnRange=refined?.21:.15;
        perfectRange=refined?.065:.035;
        falloff=refined?.27:.21;
    }
    internal void Impact(double speed)=>stall+=Math.Clamp((speed-2)*.16,0,.6);
    double previous,travel,track,tempo,back,stall,rough,rate;
    bool tracking;
    public string Hint {get;private set;}="stir.start";
    public double Spin {get;private set;}
    // An accidental reversal can lose progress but shouldn't darken cooked juice.
    internal double PeakProgress {get;private set;}
    public bool Done=>travel>=Goal-1e-6;
    public int Score=>(int)Math.Round(100*(.5*track/Goal+.3*tempo/Goal+
        .2*Math.Clamp(1-back/Math.PI-stall*.24-rough/Goal,0,1)));
    // x,y use the game's upward Y axis, in units of the dashed circle radius.
    public void Step(double x,double y,bool held,double dt)
    {
        if(Done || dt<=0)return;
        double error=TrackError(Math.Sqrt(x*x+y*y));
        double angle=Math.Atan2(-y,x);
        if(!held || error>(tracking?holdRange:startRange)){
            if(tracking){stall+=.35;tracking=false;}
            if(travel>0)stall+=dt;
            Hint=travel==0?"stir.start":"stir.resume";
            return;
        }
        if(!tracking){previous=angle;tracking=true;rate=0;Hint="stir.circle";return;}
        double d=angle-previous;
        previous=angle;
        d=Math.Atan2(Math.Sin(d),Math.Cos(d));
        if(Math.Abs(d)>dt*10){stall+=dt;Hint="hint.slow";return;}
        double speed=d/dt;
        rate+=(speed-rate)*(1-Math.Exp(-10*dt));
        Spin+=d*.38;
        if(rate<.45)stall+=dt;
        Hint=rate<-.2?"stir.turn":error>warnRange?"stir.line":rate<Ideal-Tolerance?"stir.faster":rate>Ideal+Tolerance?"hint.slow":"stir.steady";
        double advance=Math.Min(Math.Min(d,5*dt),Goal-travel);
        if(advance<0){
            back-=advance;
            double keep=travel<=0?0:Math.Max(0,1+advance/travel);
            travel*=keep;track*=keep;tempo*=keep;rough*=keep;
        }else{
            travel+=advance;
            PeakProgress=Math.Max(PeakProgress,travel/Goal);
            track+=advance*Math.Clamp(1-Math.Max(0,error-perfectRange)/falloff,0,1);
            tempo+=advance*Math.Clamp(1-Math.Max(0,Math.Abs(rate-Ideal)-Tolerance)/1.6,0,1);
            rough+=advance*Math.Clamp(Math.Abs(speed-rate)/3,0,1);
        }
    }
}
