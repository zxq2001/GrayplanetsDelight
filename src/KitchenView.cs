using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrayplanetsDelight;

// Assets are our own kitchen layers. The character sprite stays in the game's hands.
internal sealed partial class KitchenView
{
    internal const float Radius=215, Center=10;
    const float Waterline=.75f, BowlCenter=1f-24f/176f;
    internal static readonly Vector2 FryGrip=new(299,Center-344);
    static readonly Dictionary<string,Sprite> art=new();
    readonly RectTransform root;
    readonly Image tool,paw,cake,browning;
    readonly KitchenParticles surface,vapor,ripple;
    readonly RectTransform[] pieces;
    readonly Image liquidSurface;
    const float DarkTone=.90f;
    readonly TextMeshProUGUI hint;
    RectTransform bar,cursor;
    Texture2D strip;
    readonly Image native;
    readonly WrapLeaf[] leaves;
    readonly WrapGuide guide;
    readonly Image fruit;
    readonly bool nativeEnabled;
    readonly int side;
    static Sprite SpriteFor(string id)
    {
        if(art.TryGetValue(id,out var cached) && cached && cached.texture)return cached;
        // Keep the original surface highlights but cache a lighter juice sprite separately.
        string source=id=="refinedjuice"?"broth":id;
        using var s=typeof(Plugin).Assembly.GetManifestResourceStream("Kitchen."+source+".png") ??
            throw new InvalidDataException(id);
        using var data=new MemoryStream();
        s.CopyTo(data);
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,false){name=id,filterMode=FilterMode.Point};
        if(!tex.LoadImage(data.ToArray()))throw new InvalidDataException(id);
        var pixels=tex.GetPixels32();
        for(int i=0;i<pixels.Length;i++){
            var c=pixels[i];
            byte v=(byte)((c.r*77+c.g*150+c.b*29)>>8);
            if(id=="refinedjuice")v=(byte)Math.Min(255,v+58);
            // UI tint cannot exceed white. Pre-light broth so its final tint restores the original shade.
            else if(id=="broth")v=(byte)Mathf.Min(255,Mathf.RoundToInt(v/DarkTone));
            pixels[i]=new Color32(v,v,v,c.a);
        }
        tex.SetPixels32(pixels);tex.Apply(false,true);
        var sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        sprite.name=id;
        return art[id]=sprite;
    }
    static T Layer<T>(Transform parent,string name,float w,float h,float x=0,float y=0) where T:Graphic
    {
        var obj=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(T));
        obj.layer=parent.gameObject.layer;
        var graphic=obj.GetComponent<T>();
        graphic.raycastTarget=false;
        var r=graphic.rectTransform;
        r.SetParent(parent,false);
        r.sizeDelta=new Vector2(w,h);
        r.anchoredPosition=new Vector2(x,y);
        return graphic;
    }
    Image Draw(string name,float w,float h,float x=0,float y=Center)
    {
        var img=Layer<Image>(root,name,w,h,x,y);
        img.sprite=SpriteFor(name);
        return img;
    }
    TextMeshProUGUI ActionHint(MinigameBase g)
    {
        var label=Layer<TextMeshProUGUI>(root,"Action",920,84,0,-422);
        label.font=g.guideText.font;
        label.fontSize=43;
        label.fontSizeMin=25;label.fontSizeMax=43;
        label.enableAutoSizing=true;
        label.alignment=TextAlignmentOptions.Center;
        label.color=Color.white;
        label.outlineWidth=.18f;
        return label;
    }
    internal KitchenView(MinigameBase g,CookingHands hands,bool fry,WrapPath wrap=null,PemmicanPath dry=null,DoughPath dough=null,JuicePath juice=null,bool refined=false,BarPath nutrient=null,CerealPath cereal=null,BurgerPath burger=null,RoastPath roast=null,SimmerPath simmer=null,SoftServe cone=null,CrushedIce ice=null,bool dark=false)
    {
        host=g;
        this.hands=hands;
        native=g.handTransform.GetComponent<Image>();
        nativeEnabled=native.enabled;
        side=fry?1:hands.Side;
        // The screen already draws uigradientblack. A plain transform lets its
        // feathered alpha show through and keeps the native Guide above our art.
        root=new GameObject("GrayplanetKitchen",typeof(RectTransform)).GetComponent<RectTransform>();
        root.gameObject.layer=g.minigameScreen.gameObject.layer;
        root.SetParent(g.minigameScreen,false);
        root.sizeDelta=Vector2.one*1048;
        root.SetAsFirstSibling();
        try{
            if(cone!=null||ice!=null){
                string variant=dark?"C":"";
                if(cone!=null){
                    MakeSwirl(variant);
                    if(hands.Stump)support=Layer<DessertGrip>(root,"SupportingPaw",0,0);
                }else MakeTray(ice,variant);
                paw=Layer<DessertGrip>(root,"NativeHand",0,0);
                if(cone!=null){
                    if(cone.Guided){
                        marks=Layer<IceGraphic>(root,"Cone guide",1048,1048);
                        marks.Cream=cone;
                    }
                    MakeCreamGauge();
                }
                native.enabled=false;return;
            }
            if(simmer!=null){
                PrepareSimmer(simmer);
                if(simmer.Fat){
                    MakeSupport(root,545);
                    paw=Layer<Image>(root,"Grasp",0,0);
                    simmerGuide=Layer<SimmerGuide>(root,"CutGuide",1048,1048);
                    simmerGuide.Path=simmer;
                }
                MakeBar();
                bar.anchoredPosition=new Vector2(.39f*1048,0);
                bar.localRotation=Quaternion.Euler(0,0,90);
                native.enabled=false;
                return;
            }
            if(roast!=null){
                Sheet("roastFire",280,272,200,257);
                fireSheet=LiveFlame("FireCore",104,72,208,156,200,229,out coreFlame);
                logs=Sheet("roastFront",260,100,200,293);
                logs.name="FireLogs";
                frontSheet=LiveFlame("roastFront",64,48,128,96,200,268,out logFlame);
                tool=Draw("roastStick",300*WrapPath.Scale,40*WrapPath.Scale);
                tool.rectTransform.pivot=new Vector2(96f/300,.5f);
                meatSheet=Sheet("roastMeat",111,89,187,124);
                paw=Grasp();
                // Grasp stays closed around the skewer even when the attack key is up.
                paw.sprite=g.handSprites[hands.Stump?10:2];
                roastFX=Layer<RoastEffects>(root,"RoastFX",1048,1048);
                roastFX.Path=roast;
                MakeBar();Window(roast.Window);
                bar.anchoredPosition=new Vector2(0,-404);
                hint=ActionHint(g);
                hint.rectTransform.anchoredPosition=new Vector2(0,-480);
                native.enabled=false;
                return;
            }
            if(burger!=null){
                SetupBurger(burger);
                paw=Grasp();hint=ActionHint(g);native.enabled=false;
                return;
            }
            if(cereal!=null){
                cerealArt=Layer<CerealGraphic>(root,"Cereal",1048,1048);
                cerealArt.Path=cereal;
                paw=Layer<Image>(root,"Grasp",0,0);
                hint=ActionHint(g);
                native.enabled=false;
                return;
            }
            if(nutrient!=null){
                slab=Layer<BarGraphic>(root,"NutrientBar",1048,1048);
                slab.Path=nutrient;
                leftPaw=Layer<Image>(root,"LeftPaw",0,0);
                paw=Layer<Image>(root,"Grasp",0,0);
                barGuide=Layer<BarGraphic>(root,"BarGuide",1048,1048);
                barGuide.Path=nutrient;barGuide.Foreground=true;
                hint=ActionHint(g);
                native.enabled=false;
                return;
            }
            if(juice!=null){
                const float s=WrapPath.Scale;
                juiceRoot=new GameObject("Press",typeof(RectTransform)).GetComponent<RectTransform>();
                juiceRoot.gameObject.layer=root.gameObject.layer;
                juiceRoot.SetParent(root,false);
                juiceRoot.sizeDelta=root.sizeDelta;
                var bowl=Layer<Image>(juiceRoot,"juiceBowl",300*s,300*s,0,-2*s);
                bowl.sprite=SpriteFor("juiceBowl");
                pool=Layer<JuiceGraphic>(juiceRoot,"Juice",1048,1048);
                pool.Path=juice;
                produce=new Image[3];
                for(int i=0;i<3;i++){
                    string id=i==0?"geo":i==1?"cactus":"stonefruit";
                    float size=(i==0?76:80)*s;
                    produce[i]=Layer<Image>(juiceRoot,id,size,size);
                    produce[i].sprite=SpriteFor(id);
                }
                MakeSupport(juiceRoot,420);
                paw=Layer<Image>(juiceRoot,"Wrench",169*s,416*s);
                paw.rectTransform.pivot=new Vector2(45f/169,1-46f/416);
                guideJuice=Layer<JuiceGraphic>(juiceRoot,"Aim",1048,1048);
                guideJuice.Path=juice;guideJuice.Foreground=true;
                hint=ActionHint(g);
                native.enabled=false;
                return;
            }
            if(dough!=null){
                doughSurface=Layer<DoughSurface>(root,"Dough",1048,1048);
                doughSurface.Path=dough;
                paw=Grasp();
                if(!hands.OneHand)doughHelper=Grasp("KneadHelper");
                doughMotion=new DoughMotion(dough.Start,hands.BothMissing);
                doughGuide=Layer<DoughGuide>(root,"Knead",1048,1048);
                doughGuide.Path=dough;
                hint=ActionHint(g);
                native.enabled=false;
                return;
            }
            if(dry!=null){
                PreparePemmican(dry);
                MakeSupport(root,455);
                surface=Layer<KitchenParticles>(root,"Oil",780,780,0,Center);
                surface.Kind=KitchenParticles.Effect.Oil;
                vapor=Layer<KitchenParticles>(root,"Vapor",850,850,0,Center);
                vapor.Kind=KitchenParticles.Effect.Vapor;
                tool=Draw("turner",178,459);
                tool.rectTransform.pivot=new Vector2(.5f,.83f);
                paw=Layer<Image>(root,"Grasp",0,0);
                dryGuide=Layer<PemmicanGuide>(root,"CutAndPress",1048,1048);
                dryGuide.Path=dry;
                hint=ActionHint(g);
                MakeBar();
                Window(dry.Window);
                native.enabled=false;
                return;
            }
            if(wrap!=null){
                leaves=new WrapLeaf[6];
                string[] names={"leafA","leafB","leafC"};
                void LeafLayer(int slot,int i,bool top){
                    string id=names[i];
                    var layer=leaves[slot]=Layer<WrapLeaf>(root,top?id+"Fold":id,1048,1048);
                    layer.Texture=SpriteFor(id).texture;
                    layer.Leaf=wrap.Leaves[i];
                    layer.Top=top;
                }
                LeafLayer(0,2,false);LeafLayer(1,0,false);LeafLayer(2,1,false);
                fruit=Draw("geo",110*WrapPath.Scale,104*WrapPath.Scale);
                fruit.rectTransform.localRotation=Quaternion.Euler(0,0,-wrap.FruitAngle*Mathf.Rad2Deg);
                for(int i=1;i<=3;i++)LeafLayer(2+i,wrap.Steps[i].Leaf,true);
                vapor=Layer<KitchenParticles>(root,"Vapor",850,850,0,-40);
                vapor.Kind=KitchenParticles.Effect.Vapor;
                paw=Grasp();
                guide=Layer<WrapGuide>(root,"WrapGuide",1048,1048);
                guide.Path=wrap;
                hint=ActionHint(g);
                native.enabled=false;
                return;
            }
            Draw(fry?"skillet":"pot",940,940);
            if(!fry)liquidSurface=Draw(refined?"refinedjuice":"broth",582,582);
            surface=Layer<KitchenParticles>(root,fry?"Oil":"Bubbles",780,780,0,Center);
            surface.Kind=fry?KitchenParticles.Effect.Oil:KitchenParticles.Effect.Bubbles;
            if(!fry){
                pieces=refined?Array.Empty<RectTransform>():new RectTransform[6];
                for(int i=0;i<pieces.Length;i++)
                    pieces[i]=(i<4?Draw("meat",88,78):Draw("leaf",76,61)).rectTransform;
                for(int j=0;j<44;j++){
                    float a=j*Mathf.PI/22;
                    var dash=Layer<Image>(root,"Dash",17,4,Radius*Mathf.Sin(a),Center+Radius*Mathf.Cos(a));
                    dash.rectTransform.localRotation=Quaternion.Euler(0,0,-a*Mathf.Rad2Deg);
                }
            }
            if(!fry)MakeSupport(root,466);
            tool=Draw(fry?"turner":"spoon",fry?201:179,492);
            tool.rectTransform.pivot=new Vector2(.5f,fry?.830f:BowlCenter);
            if(!fry){
                // The top 44 of the spoon's 176 rows lie below the broth. Put the
                // waterline at the path sample, so the handle and the feedback agree.
                tool.type=Image.Type.Filled;
                tool.fillMethod=Image.FillMethod.Vertical;
                tool.fillOrigin=(int)Image.OriginVertical.Bottom;
                ripple=Layer<KitchenParticles>(root,"Ripple",110,70);
                ripple.Kind=KitchenParticles.Effect.Ripple;
            }
            if(fry){
                cake=Draw("cake0",461,461);
                browning=Layer<Image>(cake.transform,"Browning",461,461);
                browning.enabled=false;
            }
            vapor=Layer<KitchenParticles>(root,"Vapor",850,850,0,Center);
            vapor.Kind=KitchenParticles.Effect.Vapor;
            paw=Layer<Image>(root,"Grasp",0,0);
            if(!fry)hint=ActionHint(g);
            else MakeBar();
            native.enabled=false;
        }catch{Dispose();throw;}
    }
    void MakeBar()
    {
        bar=Layer<Image>(root,"Heat",706,34,0,-425).rectTransform;
        strip=new Texture2D(700,1,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        Layer<RawImage>(bar,"Window",700,28).texture=strip;
        var marker=Layer<Image>(bar,"Needle",12,66);
        cursor=marker.rectTransform;
        marker.color=Color.black;
        Layer<Image>(cursor,"Pin",6,60);
        bar.gameObject.SetActive(false);
    }
    internal void Dispose()
    {
        if(native)native.enabled=nativeEnabled;
        if(root){root.gameObject.SetActive(false);UnityEngine.Object.Destroy(root.gameObject);}
        if(strip)UnityEngine.Object.Destroy(strip);
        if(coreFlame!=null)UnityEngine.Object.Destroy(coreFlame.Texture);
        if(logFlame!=null)UnityEngine.Object.Destroy(logFlame.Texture);
        if(sauceMap)UnityEngine.Object.Destroy(sauceMap);
    }
    Color32[] ramp;
    internal void Window(FryWindow w)=>Window(w.Left,w.Right);
    void Window(double left,double right)
    {
        ramp??=new Color32[strip.width];
        for(int i=0;i<ramp.Length;i++){
            byte b=(byte)Math.Round(FryWindow.Light((i+.5)/ramp.Length,left,right)*255);
            ramp[i]=new Color32(b,b,b,255);
        }
        strip.SetPixels32(ramp);strip.Apply(false);
    }
    internal void Stir(StirPath path,float dt,bool dipped)
    {
        BracePot(path,dipped);
        float progress=(float)path.PeakProgress;
        float tone=Mathf.Lerp(DarkTone,1f,path.Refined?progress:1f-progress);
        liquidSurface.color=new Color(tone,tone,tone,1);
        surface.Tick(dt,1,(float)path.Spin,0);
        vapor.Tick(dt,1,0,0);
        // Keep the bowl center aligned with the point where the handle will enter.
        tool.fillAmount=dipped?Waterline:1f;
        tool.rectTransform.pivot=new Vector2(.5f,dipped?Waterline:BowlCenter);
        ripple.gameObject.SetActive(dipped);
        if(dipped)ripple.Tick(dt,1,(float)path.Spin,0);
        hint.text=L.T(path.Hint);
        for(int i=0;i<pieces.Length;i++){
            float radius=i==0?84:i==3?219:i==4?114:174;
            float a=i*2.4f-(float)path.Spin*(1.13f-.0004f*radius);
            pieces[i].anchoredPosition=new Vector2(radius*Mathf.Cos(a),Center+radius*Mathf.Sin(a));
            pieces[i].localRotation=Quaternion.Euler(0,0,a*30);
        }
    }
    static readonly string[] stages={"cake0","cake1","cake2","cake3","cake4"};
    internal void Fry(bool heating,float heat,float doneness,float anim,float dt)
    {
        bar.gameObject.SetActive(heating);
        cursor.anchoredPosition=new Vector2(700*(heat-.5f),0);
        int grade=Mathf.FloorToInt(doneness);
        cake.sprite=SpriteFor(stages[grade]);
        float blend=Mathf.SmoothStep(0,1,doneness-grade);
        browning.enabled=grade<4 && blend>0;
        if(browning.enabled){
            browning.sprite=SpriteFor(stages[grade+1]);
            browning.color=new Color(1,1,1,blend);
        }
        float hot=Mathf.Clamp01(doneness*1.4f)*(1-anim);
        float burnt=Mathf.InverseLerp(2.28f,3.7f,doneness);
        surface.Tick(dt,hot,0,Mathf.InverseLerp(.90f,1,heat));
        vapor.Tick(dt,hot,0,burnt);
        float loft=4*anim*(1-anim);
        cake.rectTransform.anchoredPosition=new Vector2(-side*loft*48,Center+loft*180);
        cake.rectTransform.localScale=new Vector3(1+.08f*loft,Mathf.Max(.04f,Mathf.Abs(Mathf.Cos(anim*Mathf.PI))),1);
        cake.rectTransform.localRotation=Quaternion.Euler(0,0,side*loft*16);
    }
    Image Grasp(string name="Grasp")
    {
        // Only about 120 of the 256 texture columns belong to the palm.
        const float width=600;
        var image=Layer<Image>(root,name,width,width*630/256);
        image.rectTransform.pivot=new Vector2(61f/256,1-84f/630);
        return image;
    }
    internal void Wrap(WrapPath wrap,Vector2 hand,float dt)
    {
        foreach(var leaf in leaves)leaf.Refresh();
        fruit.rectTransform.anchoredPosition=WrapPath.Screen(wrap.Steps[0].Position);
        fruit.rectTransform.localScale=Vector3.one*wrap.FruitSize*(wrap.Held && wrap.Index==0?1.08f:1);
        vapor.Tick(dt,wrap.Index>0?.52f:0,0,0);
        MoveGrasp(hand);
        paw.color=new Color(1,1,1,wrap.Held?.46f:.60f);
        guide.Clock+=dt;
        guide.SetVerticesDirty();
        hint.text=wrap.Hint;
    }
    void MoveGrasp(Vector2 hand)
    {
        // Use the native Grasp pose, handedness and velocity-driven rotation.
        // The marker and the grasp pivot share the exact physical hand position.
        bool stump=hands.Stump;
        paw.sprite=GripSprite(stump);
        var r=paw.rectTransform;
        if(stump)r.pivot=StumpPivot;
        r.anchoredPosition=hand;
        r.localScale=new Vector3(hands.Side,1,1);
        r.localRotation=native.rectTransform.localRotation*Quaternion.Euler(0,0,r.localScale.x*18);
    }
    internal void Grip(Vector2 hand,float lift)
    {
        // The turner pivots about a stationary grip. Only the spoon tracks the mouse.
        float angle=cake?41-14*lift:side*29;
        var rot=Quaternion.Euler(0,0,angle);
        var along=(Vector2)(rot*Vector3.down);
        Vector2 tip=cake?FryGrip-along*294:hand;
        tool.rectTransform.anchoredPosition=tip;
        tool.rectTransform.localRotation=rot;
        if(ripple){
            ripple.rectTransform.anchoredPosition=tip;
            ripple.rectTransform.localScale=Vector3.one*Mathf.Clamp01((290-(tip-Vector2.up*Center).magnitude)/44);
        }
        PlacePaw(cake?FryGrip:tip+along*(228+(tool.rectTransform.pivot.y-Waterline)*tool.rectTransform.sizeDelta.y),side,478);
    }
    void PlacePaw(Vector2 position,int hand,float width)
    {
        // Use the current native pose, including furless characters and hand switches.
        // Solid black paw over the handle, below the instruction or heat strip.
        paw.sprite=GripSprite(hands.Stump);
        if(!paw.sprite)return;
        var r=paw.rectTransform;
        var size=paw.sprite.rect.size;
        r.sizeDelta=size*(width/size.x);
        r.pivot=hands.Stump?StumpPivot:native.rectTransform.pivot;
        r.localScale=new Vector3(hand,1,1);
        r.localRotation=Quaternion.Euler(0,0,hand*9);
        r.anchoredPosition=position;
    }
}
