using UnityEngine;


namespace GrayplanetsDelight;

internal enum Accident { None,Cut,DeepCut,Blow,HeavyBlow,Pancake,Fat,Fire,Soup,Juice }

internal static class KitchenInjury
{
    static readonly System.Random rng=new();
    internal static bool Cancel(Accident a)=>a is Accident.Cut or Accident.DeepCut or Accident.Blow or Accident.HeavyBlow;
    internal static bool Spill(Accident a)=>a is Accident.Soup or Accident.Juice;
    internal static void Apply(Body body,Accident a,int side)
    {
        var rules=AccidentSettings.Local;
        if(!rules.Injures(a) || !body || body.limbs==null || body.limbs.Length<9)return;
        int main=side==1?5:8,other=13-main;
        int End(int i){
            int min=i>=6?6:3;
            while(i>=min && (!body.limbs[i] || body.limbs[i].dismembered))i--;
            return i<min?-1:i;
        }
        int index=End(Cancel(a)?other:main);
        if(Spill(a)){
            int sum=0;
            index=-1;
            void Add(int i,int w){
                if(i<0 || i>=body.limbs.Length || !body.limbs[i] || body.limbs[i].dismembered)return;
                sum+=w;
                if(rng.Next(sum)<w)index=i;
            }
            Add(End(main),20);Add(End(other),15);Add(End(main-1),15);Add(End(other-1),15);
            Add(1,15);Add(9,10);Add(12,10);
        }
        if(index<0)return;
        var limb=body.limbs[index];
        if(limb.prostheticInfo.hasProsthetic)return;
        var (skin,muscle,bleed,pain)=a switch {
            Accident.Cut=>(18,2,3f,16),
            Accident.DeepCut=>(32,8,6f,30),
            Accident.Blow=>(6,14,0f,22),
            Accident.HeavyBlow=>(12,28,0f,38),
            Accident.Pancake=>(15,2,0f,20),
            Accident.Fat=>(22,4,0f,26),
            Accident.Fire=>(28,7,0f,35),
            Accident.Soup=>(30,6,0f,32),
            Accident.Juice=>(24,4,0f,27),
            _=>(0,0,0f,0)
        };
        limb.skinHealth=Mathf.Max(0,limb.skinHealth-skin*rules.Damage);
        limb.muscleHealth=Mathf.Max(0,limb.muscleHealth-muscle*rules.Damage);
        limb.bleedAmount+=bleed*rules.Bleeding;
        limb.pain+=pain*rules.Damage;
    }
}

internal sealed partial class ZzzCookingMinigame
{
    readonly long gameId=KitchenNetwork.NextId();
    Accident accident;
    float pause,exposure,wallTime,impactTime,swipe;
    Vector2 previousTip,lastSpoon,wall;
    bool dipped,armed;
    internal bool Spilled=>KitchenInjury.Spill(accident);
    public override bool CanExit()=>accident==Accident.None;
    void Hurt(Accident kind)
    {
        if(accident!=Accident.None)return;
        accident=kind;
        score=Spilled?0:Mathf.Min(5,kind switch {
            Accident.Fire=>roast.Score,
            Accident.Fat=>dry.Score,
            Accident.Pancake=>Mathf.RoundToInt((float)((total+window.Score(heat))/(face+1))),
            _=>0
        });
        game.guideText.text=kind switch {
            Accident.Cut or Accident.DeepCut=>L.T("accident.cut"),
            Accident.Blow or Accident.HeavyBlow=>L.T("accident.blow"),
            Accident.Soup or Accident.Juice=>L.T("accident.spill"),
            _=>L.T("accident.burn")
        };
        if(Online.Client)KitchenNetwork.Send(owner,gameId,recipe,kind);
        else KitchenInjury.Apply(owner,kind,Hands.Side);
        if(kind is Accident.Cut or Accident.DeepCut)owner.DoGoreSound();
        else if(KitchenInjury.Cancel(kind))Sound.Play("boneHit",Vector2.zero,true,true,null,.7f,1,false,false);
        else owner.ScaldSound();
        view.Recoil(kind,0,wall);
    }
    void Blade(Vector2 tip,float dt)
    {
        if(!game.handClicking || dry.Press){swipe=0;return;}
        if(dry.Points>0){previousTip=dry.Trail[dry.Points-1];swipe=.13f;}
        if(swipe<=0)return;
        swipe-=dt;
        var line=dry.Cuts[dry.Stage];
        var hand=view.Helper;
        var d=tip-previousTip;
        var near=previousTip+d*Mathf.Clamp01(Vector2.Dot(hand-previousTip,d)/Mathf.Max(.001f,d.sqrMagnitude));
        previousTip=tip;
        if(Mathf.Abs(line.Across(tip))<=35 || Mathf.Sign(line.Across(hand))!=Mathf.Sign(line.Across(tip)))return;
        float gap=Vector2.Distance(hand,near);
        if(gap<(Hands.SupportStump?16:29)*Mathf.Sqrt(settings.Sensitivity))
            pending=gap<15 && d.magnitude>600*dt?Accident.DeepCut:Accident.Cut;
    }
    Accident pending;
    void Wall(Vector2 p,float dt)
    {
        wallTime+=dt;
        if(!game.handClicking){armed=dipped=false;return;}
        float radius=p.magnitude;
        if(!dipped && Mathf.Abs(radius-1)<(path.Refined?.18f:.12f))dipped=true;
        if(dipped && radius<1.25f)armed=true;
        if(armed && radius>=1.34f && dt>0){
            armed=false;
            // Use change in radius, not total spoon speed or a clipped cursor delta.
            float speed=(radius-lastSpoon.magnitude)/dt;
            float risk=speed*settings.Sensitivity;
            var direction=p.normalized;
            float chance=risk<3?0:risk<4?.1f:risk<5?.35f:risk<6?.7f:1;
            if(chance>0 && wallTime<.8f && Vector2.Dot(direction,wall)>.5f)chance+=.2f;
            if(speed>=2 || chance>0){
                path.Impact(speed);
                game.handVelocity-=direction*(speed*KitchenView.Radius/120*.45f);
                impactTime=.45f;
                wall=direction;wallTime=risk>=3?0:1;
                camera.PlayUISound(PlayerCamera.UISoundType.MiniClick);
                if(rng.NextDouble()<chance*(1+.35f*Hands.SupportPenalty))
                    pending=path.Refined?Accident.Juice:Accident.Soup;
            }
        }
        lastSpoon=p;
    }
}

internal sealed partial class KitchenView
{
    internal Vector2 Helper=>WrapPath.Local(support.rectTransform.anchoredPosition);
    internal Vector2 GripPoint=>WrapPath.Local(paw.rectTransform.anchoredPosition);
    Vector2[] initialPieces;
    Vector2 initialPaw,initialSupport,initialTool;
    UnityEngine.UI.Image[] drops;
    // The player BleedParticle prefab uses a random start color between these two endpoints.
    static readonly Color BloodDark=new Color32(226,147,0,255);
    static readonly Color BloodLight=new Color32(255,201,0,255);
    void Spray(Vector2 from,Vector2 direction,float progress,bool blood=false)
    {
        if(drops==null){
            drops=new UnityEngine.UI.Image[22];
            for(int i=0;i<drops.Length;i++)
                drops[i]=Layer<UnityEngine.UI.Image>(root,"Splash",4+i%5,6+i%9);
        }
        for(int i=0;i<drops.Length;i++){
            var drop=drops[i];
            var v=(Vector2)(Quaternion.Euler(0,0,i*137)*Vector3.right);
            drop.rectTransform.anchoredPosition=from+(direction+v*(50+i*13%120))*progress+Vector2.down*(170*progress*progress);
            drop.rectTransform.localRotation=Quaternion.Euler(0,0,i*131+progress*270);
            // Keep each droplet's color stable throughout the animation.
            Color tint=blood?Color.Lerp(BloodDark,BloodLight,(i*13%drops.Length)/(drops.Length-1f)):Color.white;
            tint.a=1-progress;
            drop.color=tint;
        }
    }
    KitchenParticles wisps;
    internal void WarnFire(float heat,float clock)
    {
        if(heat>=40){
            var p=paw.rectTransform.anchoredPosition;
            if(wisps==null){
                wisps=Layer<KitchenParticles>(root,"HeatHaze",260,260);
                wisps.Kind=KitchenParticles.Effect.Vapor;
                wisps.rectTransform.localScale=Vector3.one*.4f;
            }
            wisps.rectTransform.anchoredPosition=p;
            wisps.Tick(Time.unscaledDeltaTime,Mathf.InverseLerp(35,85,heat),0,0);
        }else if(wisps)wisps.Tick(0,0,0,0);
        if(heat>=70){
            hint.text=L.T("accident.hot");
            paw.rectTransform.anchoredPosition+=Vector2.right*(Mathf.Sin(clock*65)*5);
        }
        paw.color=heat>=90?new Color(1,1,1,.65f+.3f*Mathf.Sin(clock*50)):Color.white;
    }
    internal void Rock(Vector2 direction,float remaining)
    {
        float offset=Mathf.Sin(remaining*12)*remaining*20;
        root.anchoredPosition=direction*offset;
        root.localRotation=Quaternion.Euler(0,0,direction.x*offset*.18f);
        liquidSurface.rectTransform.anchoredPosition=Vector2.up*Center-direction*offset*.7f;
    }
    internal void Recoil(Accident a,float t,Vector2 direction)
    {
        bool spill=KitchenInjury.Spill(a),cancel=KitchenInjury.Cancel(a);
        if(t==0){
            if(spill){
                initialPieces=new Vector2[pieces.Length];
                for(int i=0;i<pieces.Length;i++)initialPieces[i]=pieces[i].anchoredPosition;
            }
            if(hint)hint.text="";
            if(bar)bar.gameObject.SetActive(false);
            initialPaw=paw.rectTransform.anchoredPosition;
            if(support)initialSupport=support.rectTransform.anchoredPosition;
            if(tool)initialTool=tool.rectTransform.anchoredPosition;
        }
        float pull=Mathf.SmoothStep(0,1,Mathf.Clamp01((t-(spill?.34f:0))*3));
        var shift=(spill?Vector2.down:cancel?Vector2.zero:a==Accident.Fire?Vector2.up:Vector2.right*hands.Side)*pull*190;
        paw.rectTransform.anchoredPosition=initialPaw+shift;
        if(tool)tool.rectTransform.anchoredPosition=initialTool+shift;
        if(a==Accident.Fire)meatSheet.rectTransform.anchoredPosition=initialTool+shift;
        if(support)support.rectTransform.anchoredPosition=initialSupport-Vector2.right*(hands.Side*pull*210);
        if(spill){
            float tilt=Mathf.SmoothStep(0,1,Mathf.Clamp01(t*2.7f));
            root.anchoredPosition=direction*tilt*83;
            root.localRotation=Quaternion.Euler(0,0,-direction.x*tilt*24);
            float flow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,.82f,t));
            liquidSurface.rectTransform.anchoredPosition=Vector2.up*Center+direction*(flow*246);
            liquidSurface.rectTransform.localScale=Vector3.one*(1-flow*.62f);
            for(int i=0;i<pieces.Length;i++)
                pieces[i].anchoredPosition=initialPieces[i]*(1-flow)+direction*(flow*(370+i*12))+Vector2.Perpendicular(direction)*((i-3)*47*flow)+Vector2.down*flow*flow*162;
            vapor.Tick(.016f,1+flow,0,0);
            Spray(direction*196,direction*310,flow);
        }else if(!cancel || a is Accident.Cut or Accident.DeepCut)
            Spray(cancel?initialSupport:initialPaw,Vector2.up*75,t,blood:cancel);
    }
}
