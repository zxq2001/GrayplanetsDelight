using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GrayplanetsDelight;

// Together 5.5.9 sorts all Minigame subclasses by name for wire IDs. Sort after stock types.
internal sealed partial class ZzzCookingMinigame : Minigame
{
    static readonly System.Random rng=new();
    bool guideAuto;
    float guideMin,guideMax,guideSize,guideSpacing;
    readonly PlayerCamera camera;
    readonly Body owner;
    readonly AccidentSettings settings=AccidentSettings.Current;
    internal readonly CookingHands Hands;
    bool Stirring=>cream==null && iceGame==null && !fry && wrap==null && dry==null && dough==null && juice==null &&
        nutrient==null && cereal==null && burger==null && roast==null && simmer==null;
    internal HandMode Mode=>dough!=null || nutrient!=null && (nutrient.Forming || Hands.BothMissing)?HandMode.Pair:
        Stirring || dry!=null&&!dry.Press || juice!=null || simmer?.Cutting==true?HandMode.Supported:HandMode.Solo;
    internal CookingHands.Motion HandResponse=>Hands.BothMissing&&(cream!=null||iceGame!=null)
        ?new CookingHands.Motion(Hands.Penalty,cream!=null?1.50f:1.45f,.80f)
        :Hands.Response(Mode,Stirring,nutrient!=null,cereal==null?-1:cereal.Stock/3,nutrient?.Phase==BarPath.Stage.Press);
    float swingClock,swingSize;
    Vector2 swing;
    internal void ApplyMotion(Vector2 previous,float dt)
    {
        if(fry || finished || simmer!=null&&!simmer.Cutting)return;
        var m=HandResponse;
        if(m.Inertia==1 && m.Speed==1 && swing==Vector2.zero)return;
        Vector2 native=game.handVelocity;
        // Decay of the previous tick in MinigameBase. Scale the driving force only,
        // so speed loss never multiplies across ticks or creates sticky edges.
        float decay=(1-Mathf.Clamp01((4+owner.skills.STRFrom10*.3f)*owner.consciousness*.01f*dt))*
                    (1-Mathf.Clamp01(1.5f*dt));
        Vector2 drive=native-previous*decay;
        game.handVelocity=previous+((decay-1)*previous+drive*m.Speed)/m.Inertia;
        game.handPos+=(game.handVelocity-native)*(120*dt);
        Vector2 offset=Vector2.zero;
        if(m.Shake>0){
            swingClock+=dt;
            float effort=juice!=null?Mathf.Clamp01(juice.Charge*.75f):
                Mathf.Clamp01((game.handVelocity.magnitude+2*(previous-game.handVelocity).magnitude)/14);
            swingSize=Mathf.Lerp(swingSize,1+effort*8,1-Mathf.Exp(-16*dt));
            offset=new Vector2(Mathf.Sin(swingClock*25),Mathf.Sin(swingClock*31))*
                (swingSize*m.Shake*WrapPath.Scale);
        }
        game.handPos+=offset-swing;
        swing=offset;
    }
    internal DessertOrder Order;
    internal int Portions=2;
    readonly Recipe recipe;
    readonly bool panel,fry;
    readonly int index;
    readonly StirPath path;
    readonly WrapPath wrap;
    readonly PemmicanPath dry;
    readonly DoughPath dough;
    readonly JuicePath juice;
    readonly BarPath nutrient;
    readonly CerealPath cereal;
    readonly BurgerPath burger;
    readonly RoastPath roast;
    readonly SimmerPath simmer;
    string simmerMessage;
    KitchenView view;
    FryWindow window;
    bool heating,ready,finished;
    int face,score;
    float heat,animation,oldShake,releaseDelay,turnerLift;
    double total;
    internal ZzzCookingMinigame(PlayerCamera camera,Recipe recipe)
    {
        this.camera=camera;
        this.recipe=recipe;
        path=new StirPath(recipe.result.isLiquid && recipe.result.id=="refinedjuice");
        owner=camera.body;
        Hands=new CookingHands(owner);
        panel=camera.craftingPanel.activeSelf;
        index=camera.selectedRecipe;
        if(CookingPot.IsBatch(recipe))simmer=new SimmerPath(recipe.result.id=="fat",owner.skills.INT);
        if(recipe.result.id=="foliagemeal")wrap=new WrapPath(rng){LimbPenalty=Hands.MainPenalty};
        if(recipe.result.id=="pemmican")dry=new PemmicanPath(rng,owner.skills.INT){LimbPenalty=Hands.MainPenalty,SupportPenalty=Hands.SupportPenalty,Side=Hands.Side};
        if(recipe.result.id=="bread")dough=new DoughPath(rng,Hands.OneHand?Hands.Penalty:0){TearSensitivity=settings.Enabled && settings.Tears?settings.Sensitivity:0};
        if(recipe.result.id=="cookedanimalflesh")roast=new RoastPath(rng,owner.skills.INT);
        if(recipe.result.id=="burger")burger=new BurgerPath(rng){LimbPenalty=Hands.MainPenalty};
        if(recipe.result.id=="bowlofcereal")cereal=new CerealPath{MilkPenalty=Hands.MainPenalty};
        if(recipe.result.id=="nutrientbar")nutrient=new BarPath(rng,Hands.BarSide){DoublePress=Hands.BothMissing,PairPenalty=Hands.BothMissing?Hands.Penalty:0};
        if(recipe.result.isLiquid && recipe.result.id=="producejuice")juice=new JuicePath(rng){SupportPenalty=Hands.SupportPenalty,Side=Hands.Side,GlancePenalty=Hands.Main.MissingHand?0:Hands.SupportPenalty};
        fry=recipe.result.id=="pancake";
    }
    public override HandSpriteType HandType()=>juice!=null?HandSpriteType.Wrench:
        dry!=null && !dry.Pan || simmer?.Cutting==true?HandSpriteType.Blade:HandSpriteType.Grasp;
    public override string GuideLocaleString()=>string.Empty;
    public override bool NeedsItem()=>false;
    public override void Start()
    {
        BeginCold();
        if(Online.Client && settings.Enabled)KitchenNetwork.Send(owner,gameId,recipe,Accident.None);
        var guide=game.guideText;
        guideAuto=guide.enableAutoSizing;guideMin=guide.fontSizeMin;
        guideMax=guide.fontSizeMax;guideSize=guide.fontSize;guideSpacing=guide.lineSpacing;
        if(!guideAuto){
            guide.fontSizeMin=guideSize*.66f;guide.fontSizeMax=guideSize;
            guide.enableAutoSizing=true;
        }
        oldShake=game.handShakeForce;
        game.handShakeForce=WorldGeneration.GetRunSettingFloat("minigamehandshake");
        game.handPos=cream!=null?KitchenView.Cold(cream.X,cream.Y+SoftServe.GripDepth):iceGame!=null?KitchenView.Cold(135,332):simmer!=null?SimmerPath.Screen(SimmerPath.Starts[0]):
            roast!=null?WrapPath.Screen(roast.Point):
            burger!=null?WrapPath.Screen(burger.Hand):
            cereal!=null?WrapPath.Screen(cereal.Grip):
            nutrient!=null?WrapPath.Screen(nutrient.Origin):
            juice!=null?WrapPath.Screen(new Vector2(185,218)):
            dough!=null?WrapPath.Screen(dough.Start):
            dry!=null?WrapPath.Screen(dry.Cuts[0].Start):
            wrap!=null?WrapPath.Screen(wrap.Current.Start):
            fry?KitchenView.FryGrip:new Vector2(KitchenView.Radius,KitchenView.Center);
        game.handVelocity=Vector2.zero;
        game.currentItem=null;
        game.itemImage.enabled=false;
        game.itemText.text="";
        game.UpdateHandSprite(true);
        view=new KitchenView(game,Hands,fry,wrap,dry,dough,juice,path.Refined,nutrient,cereal,burger,roast,simmer,cream,iceGame,Desserts.Dark(recipe.result.id));
        UpdatePot();
        if(cream!=null||iceGame!=null){
            string key=cream==null?"ice.guide":cream.Guided?"cone.guided":"cone.guide";
            guide.text=L.F(key,L.Attack());
            if(iceGame!=null){
                guide.lineSpacing=guideSpacing+36;
                guide.fontSizeMax=Mathf.Max(guide.fontSizeMin,guide.fontSizeMax*.92f);
            }
            // The stock backdrop is narrower than the label. Fit long key names, too.
            float width=guide.rectTransform.rect.width*.84f;
            float needed=guide.GetPreferredValues(guide.text).x;
            if(width>0 && needed>width)guide.fontSizeMax=Mathf.Max(guide.fontSizeMin,guide.fontSizeMax*width/needed);
            if(cream!=null)view.Swirl(cream);else view.Crush(iceGame);
        }else if(simmer!=null){
            ShowSimmer();
        }else if(roast!=null){
            string key=L.Attack();
            game.guideText.text=L.F("roast.guide",key);
            view.Roast(roast,Vector2.zero);
        }else if(burger!=null){
            BurgerInstructions();view.StackBurger(burger);
        }else if(cereal!=null){
            string key=L.Attack();
            game.guideText.text=L.F("cereal.guide",key);
            view.Pour(cereal);
        }else if(nutrient!=null){
            game.guideText.text=nutrient.Single?L.F("bar.single",nutrient.EndName,L.Attack()):
                L.F("bar.pair",L.Attack());
            view.FormBar(nutrient,game.handPos);
        }else if(juice!=null){
            game.guideText.text=L.F("juice.guide",L.Attack());
            view.Squeeze(juice,game.handPos,0);
        }else if(dough!=null){
            DoughInstructions();
            view.Knead(dough,game.handPos);
        }else if(dry!=null){
            DryInstructions();
            view.Pemmican(dry,game.handPos,0);
        }else if(wrap!=null){
            WrapInstructions();
            view.Wrap(wrap,game.handPos,0);
        }else{
            game.guideText.text=fry?L.F("pancake.flip",L.Attack()):L.F("stir.guide",L.Attack());
            if(fry)NextFace();else view.Stir(path,0,false);
            view.Grip(game.handPos,0);
        }
        if(panel)camera.craftingPanel.SetActive(false);
    }
    void ShowSimmer(){
        string key=simmer.Stage switch {
            SimmerPath.Phase.Cut=>simmer.Cuts==0?"simmer.first":simmer.Cuts==1?"simmer.second":"simmer.last",
            SimmerPath.Phase.Align=>"simmer.align",
            SimmerPath.Phase.Drop=>"",
            _ when !simmer.Started=>"simmer.start",
            _=>simmer.Band==SimmerPath.Temperature.Good?"simmer.good":
                simmer.Band==SimmerPath.Temperature.High?"simmer.high":"simmer.low"
        };
        if(simmerMessage!=key){
            simmerMessage=key;
            game.guideText.text=key==""?"":key=="simmer.start"?L.F(key,L.Attack(),simmer.Goal):
                simmer.Cutting?L.F(key,L.Attack()):L.T(key);
        }
        if(game.textBackgrounds.Count>0)game.textBackgrounds[0].SetActive(key!="");
        view.Simmer(simmer,game.handPos);
    }
    void BurgerInstructions(){
        string key=L.Attack();
        game.guideText.text=burger.Stage switch{
            0=>L.F("burger.place",key),
            1=>L.F("burger.sauce",key),
            2=>L.T("burger.top"),
            _=>L.T("burger.done")
        };
    }
    void DoughInstructions()
    {
        string key=L.Attack();
        game.guideText.text=L.F("bread.guide",key,dough.Limit.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture));
    }
    void DryInstructions()
    {
        if(dry.Press){
            game.guideText.text=L.F("pemmican.press",L.Attack());
            return;
        }
        string instruction=dry.Stage switch {
            0=>L.T("pemmican.meat"),
            1=>L.T("pemmican.fruit"),
            _=>L.T("pemmican.both")
        };
        game.guideText.text=L.F("guide.timed",instruction,dry.Limit.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture));
    }
    void WrapInstructions()
    {
        string key=L.Attack();
        string instruction=wrap.Index switch {
            0=>L.F("wrap.place",key),
            3=>L.T("wrap.seal"),
            _=>L.T("wrap.fold")
        };
        game.guideText.text=L.F("guide.timed",instruction,wrap.Limit.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture));
    }
    void NextFace()
    {
        window=new FryWindow(rng,owner.skills.INT,face);
        view.Window(window);
        if(face==1)game.guideText.text=L.F("pancake.finish",L.Attack());
        heat=0;animation=0;turnerLift=0;heating=false;
    }
    // MinigameBase bounds the cursor target before integrating the hand spring.
    // Never clip its resulting position or the visible grip a second time.
    internal Vector2 LimitTarget(Vector2 screen)
    {
        if(roast!=null){
            var p=WrapPath.Local(screen);
            return WrapPath.Screen(new Vector2(Mathf.Clamp(p.x,64,330),Mathf.Clamp(p.y,90,246)));
        }
        if(burger!=null)return screen;
        if(cereal!=null)return WrapPath.Screen(cereal.LimitGripTarget(WrapPath.Local(screen)));
        if(nutrient?.Phase==BarPath.Stage.Gather){
            var hand=WrapPath.Local(screen);
            return WrapPath.Screen(new Vector2(nutrient.PushSide<0?Mathf.Clamp(hand.x,19,136):Mathf.Clamp(hand.x,264,381),
                Mathf.Clamp(hand.y,BarPath.Mid-59,BarPath.Mid+62)));
        }
        if(Stirring){
            var center=Vector2.up*KitchenView.Center;
            // Outside both stirring tolerance bands, so leaving the track still interrupts stirring.
            return center+Vector2.ClampMagnitude(screen-center,300);
        }
        return screen;
    }
    public override void PhysicsUpdate(float deltaTime)
    {
        if(accident!=Accident.None || pending!=Accident.None || iceGame!=null)return;
        if(cream!=null){ConePhysics();return;}
        if(simmer!=null){
            simmer.Sample(SimmerPath.Local(game.handPos));
        }else if(fry){
            game.handPos=KitchenView.FryGrip;
            game.handVelocity=Vector2.zero;
        }else if(cereal!=null || burger!=null || roast!=null){
            // Native physics owns both position and velocity. Only the cursor target is bounded.
            return;
        }else if(nutrient!=null){
            nutrient.Physics(WrapPath.Local(game.handPos),deltaTime);
        }else if(juice!=null){
            juice.Physics(deltaTime);
        }else if(dough!=null){
            dough.Physics(WrapPath.Local(game.handPos),deltaTime);
            view.StepDoughHands(dough,game.handPos,deltaTime);
            // Resist only the outward component of the integrated paw velocity.
            // Let go immediately on reversal, leaving the return and aim unassisted.
            if(dough.Held && !dough.Folding){
                Vector2 axis=new(dough.Axis.x,-dough.Axis.y);
                float speed=Vector2.Dot(game.handVelocity,axis);
                float drag=(2.5f+.7f*dough.Index)*dough.Extension*Hands.DoughResistance;
                if(speed>0)game.handVelocity-=axis*(speed*(1-Mathf.Exp(-drag*deltaTime)));
            }
        }else if(dry!=null){
            var tip=WrapPath.Local(game.handPos);
            if(settings.Allows(Accident.Cut))Blade(tip,deltaTime);
            dry.Sample(tip);
        }else if(wrap!=null){
            wrap.Physics(WrapPath.Local(game.handPos),deltaTime);
        }else if(ready && !finished){
            Vector2 p=(game.handPos-Vector2.up*KitchenView.Center)/KitchenView.Radius;
            if(settings.Allows(Accident.Soup))Wall(p,deltaTime);
            path.Step(p.x,p.y,game.handClicking,deltaTime);
        }
    }
    public override void Update(List<RaycastResult> uiCasts)
    {
        try{
            if(!camera || !owner || camera!=PlayerCamera.main || camera.body!=owner || !owner.conscious ||
               !Application.isFocused || camera.woundView.activeSelf || camera.tradeMenu.activeSelf){
                game.EndMinigame();return;
            }
            Advance(cream!=null || iceGame!=null || wrap!=null || dry!=null || dough!=null || juice!=null || nutrient!=null || cereal!=null || burger!=null || roast!=null || simmer!=null?Time.unscaledDeltaTime:Time.deltaTime);
        }catch(Exception e){
            Plugin.Log.LogError("Cooking interrupted: "+e);
            finished=false;
            if(game.currentMinigame==this)game.EndMinigame();
        }
    }
    internal void Advance(float dt)
    {
        game.exitTip.SetActive(false);
        UpdatePot();
        // The first native plate belongs to Guide, the second to the optional item name.
        for(int i=simmer==null?0:1;i<game.textBackgrounds.Count;i++)game.textBackgrounds[i].SetActive(i==0);
        if(accident!=Accident.None){
            pause+=dt;
            float progress=Mathf.Clamp01(pause/(Spilled?.95f:.5f));
            view.Recoil(accident,progress,wall);
            if(progress>=1){finished=!KitchenInjury.Cancel(accident);game.EndMinigame();}
            return;
        }
        if(pending!=Accident.None){
            var kind=pending;pending=Accident.None;
            if(game.handClicking){
                if(dry!=null)view.Pemmican(dry,game.handPos,0);
                else view.Grip(game.handPos,0);
                Hurt(kind);return;
            }
        }
        if(!game.handClicking)ready=true;
        if(cream!=null||iceGame!=null){
            ColdStep(dt);
        }else if(simmer!=null){
            simmer.Advance(SimmerPath.Local(game.handPos),ready&&game.handStartedClicking,game.handClicking,dt);
            if(simmer.Hit)camera.PlayUISound(PlayerCamera.UISoundType.MiniClick,.75f);
            if(simmer.Miss)camera.PlayUISound(PlayerCamera.UISoundType.Deny);
            if(simmer.Done){finished=true;score=simmer.Score;}
            else ShowSimmer();
        }else if(roast!=null){
            roast.Advance(WrapPath.Local(game.handPos),ready&&game.handClicking,dt,game.handVelocity,Hands.MainPenalty);
            if(roast.Done){finished=true;score=roast.Score;}
            else{
                view.Roast(roast,game.handVelocity);
                if(!roast.Held)view.WarnFire(0,roast.Clock);
                if(roast.Held && settings.Allows(Accident.Fire)){
                    var grip=view.GripPoint;
                    float distance=new Vector2((grip.x-200)*.92f,(grip.y-248)*.78f).magnitude;
                    exposure=Mathf.Max(0,exposure+dt*(distance>=91?-150:settings.Sensitivity*(distance<55?200:distance<74?100:40)));
                    view.WarnFire(exposure,roast.Clock);
                    if(exposure>=100){Hurt(Accident.Fire);return;}
                }
            }
        }else if(burger!=null){
            int stage=burger.Stage;
            burger.Advance(WrapPath.Local(game.handPos),ready&&game.handStartedClicking,ready&&game.handClicking,dt);
            if(stage!=burger.Stage){
                BurgerInstructions();
                camera.PlayUISound(PlayerCamera.UISoundType.MiniClick,.75f);
            }
            if(burger.Done){finished=true;score=burger.Score;}
            else view.StackBurger(burger);
        }else if(cereal!=null){
            cereal.Advance(WrapPath.Local(game.handPos),game.handVelocity.x*120f/WrapPath.Scale,ready && game.handClicking,dt);
            if(cereal.Done){finished=true;score=cereal.Score;}
            else view.Pour(cereal);
        }else if(nutrient!=null){
            var before=nutrient.Phase;
            nutrient.Advance(WrapPath.Local(game.handPos),ready && game.handStartedClicking,game.handClicking,dt);
            if(nutrient.Alert)camera.PlayUISound(PlayerCamera.UISoundType.Deny);
            else if(nutrient.Placed)camera.PlayUISound(PlayerCamera.UISoundType.MiniClick,.75f);
            if(nutrient.Done){finished=true;score=nutrient.Score;}
            else{
                if(before!=nutrient.Phase && nutrient.Phase==BarPath.Stage.Press)
                    game.guideText.text=L.F("bar.press",L.Attack());
                view.FormBar(nutrient,game.handPos);
            }
        }
        else if(juice!=null){
            if(settings.Allows(Accident.Blow) && juice.Charging && (!game.handClicking || juice.Charge*juice.Focus.Goal+dt>=juice.Focus.Goal+.31f)){
                var hit=WrapPath.Local(game.handPos);
                float force=juice.Charge+dt/juice.Focus.Goal;
                if(force>=.78f && Vector2.Distance(hit,juice.Focus.Pos)>32 &&
                   Vector2.Distance(hit,view.Helper)<(Hands.SupportStump?19:28)*Mathf.Sqrt(settings.Sensitivity)){
                    juice.Advance(hit,0,false,false,dt);
                    view.Squeeze(juice,game.handPos,0);
                    Hurt(force>=1.2f?Accident.HeavyBlow:Accident.Blow);return;
                }
            }
            juice.Advance(WrapPath.Local(game.handPos),game.handVelocity.magnitude/WrapPath.Scale,
                ready && game.handStartedClicking,game.handClicking,dt);
            if(juice.Landed)Sound.Play("boneHit",Vector2.zero,true,true,null,.4f,1f,false,false);
            else if(juice.Miss)camera.PlayUISound(PlayerCamera.UISoundType.Deny);
            if(juice.Done){finished=true;score=juice.Score;}
            else view.Squeeze(juice,game.handPos,dt);
        }
        else if(dough!=null){
            int before=dough.Index;
            dough.Advance(WrapPath.Local(game.handPos),ready && game.handStartedClicking,game.handClicking,dt);
            if(dough.Alert)camera.PlayUISound(PlayerCamera.UISoundType.Deny);
            else if(dough.Placed)camera.PlayUISound(PlayerCamera.UISoundType.MiniClick,.75f);
            if(dough.Done){finished=true;score=dough.Score;}
            else{
                if(before!=dough.Index)DoughInstructions();
                view.Knead(dough,game.handPos);
            }
        }
        else if(dry!=null){
            int before=dry.Stage;
            bool pan=dry.Pan;
            dry.Advance(WrapPath.Local(game.handPos),ready && game.handStartedClicking,game.handClicking,dt);
            if(dry.Stage!=before || !game.handClicking)swipe=0;
            if(settings.Allows(Accident.Fat) && dry.Done && dry.Heat>=1 && game.handClicking){Hurt(Accident.Fat);return;}
            if(!pan && dry.Pan)game.UpdateHandSprite(true);
            if(dry.Alert)camera.PlayUISound(PlayerCamera.UISoundType.Deny);
            else if(dry.Hit)camera.PlayUISound(PlayerCamera.UISoundType.MiniClick,.75f);
            if(dry.Done){finished=true;score=dry.Score;}
            else{
                if(before!=dry.Stage)DryInstructions();
                view.Pemmican(dry,game.handPos,dt);
            }
        }
        else if(wrap!=null){
            int before=wrap.Index;
            wrap.Advance(WrapPath.Local(game.handPos),ready && game.handStartedClicking,game.handClicking,dt);
            if(wrap.Alarm)camera.PlayUISound(PlayerCamera.UISoundType.Deny);
            else if(wrap.Placed)camera.PlayUISound(PlayerCamera.UISoundType.MiniClick,.75f);
            if(wrap.Done){finished=true;score=wrap.Score;}
            else{
                if(before!=wrap.Index)WrapInstructions();
                view.Wrap(wrap,game.handPos,dt);
            }
        }
        else if(fry)Heat(dt);
        else{
            view.Stir(path,dt,ready && game.handClicking);
            if(path.Done){finished=true;score=path.Score;}
        }
        if(accident!=Accident.None)return;
        if(Stirring && impactTime>0){
            impactTime=Mathf.Max(0,impactTime-dt);
            view.Rock(wall,impactTime/.45f);
        }
        if(fry || Stirring)view.Grip(game.handPos,Mathf.Sin(animation*Mathf.PI)+turnerLift*(1-animation));
        if(finished)game.EndMinigame();
    }
    void Heat(float dt)
    {
        if(animation>0){
            animation=Mathf.Min(1,animation+dt/.56f);
            if(animation>=1){
                if(face==1){finished=true;score=(int)Math.Round(total*.5);}
                else{face=1;NextFace();}
            }
        }else{
            if(ready && game.handStartedClicking && !heating){
                heating=true;
                releaseDelay=-1;
            }
            if(heating){
                if(!game.handClicking && releaseDelay<0)releaseDelay=.15f*Hands.MainPenalty;
                float active=releaseDelay<0?dt:Mathf.Min(dt,releaseDelay);
                heat=Mathf.Min(1,heat+active*(float)window.Speed);
                if(releaseDelay>=0)releaseDelay=Mathf.Max(0,releaseDelay-active);
                if(releaseDelay>=0 && Hands.MainPenalty>0)
                    turnerLift=.15f*Mathf.SmoothStep(0,1,1-releaseDelay/(.15f*Hands.MainPenalty));
                if(settings.Allows(Accident.Pancake) && heat>=1 && game.handClicking){Hurt(Accident.Pancake);return;}
                if(releaseDelay==0 || heat>=1){
                    total+=window.Score(heat);
                    heating=false;animation=.001f;
                }
            }
        }
        view.Fry(heating,heat,(float)window.Doneness(heat),animation,dt);
    }
    internal void Close()
    {
        StopCold();
        view?.Dispose();
        game.minigameScreen.anchoredPosition=Vector2.down*1200;
        game.handShakeForce=oldShake;
        game.guideText.text="";
        var guide=game.guideText;
        guide.enableAutoSizing=guideAuto;guide.fontSizeMin=guideMin;guide.fontSizeMax=guideMax;guide.fontSize=guideSize;guide.lineSpacing=guideSpacing;
        if(!camera || camera!=PlayerCamera.main || !owner || camera.body!=owner || !owner.conscious ||
           camera.woundView.activeSelf || camera.tradeMenu.activeSelf || Recipes.recipes==null ||
           index<0 || index>=Recipes.recipes.Count || Recipes.recipes[index]!=recipe)return;
        camera.selectedRecipe=index;
        if(panel)camera.craftingPanel.SetActive(true);
        if(finished)Cooking.Submit(camera,new Cooking.Ticket(owner,recipe,score,accident,gameId){Order=Order,Portions=Portions});
    }
}
