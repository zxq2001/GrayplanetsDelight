using UnityEngine;
using UnityEngine.UI;
using static GrayplanetsDelight.SimmerPath;

namespace GrayplanetsDelight;

internal sealed partial class KitchenView
{
    RectTransform stove;
    CanvasGroup stoveOpacity;
    Image simmerLiquid;
    SimmerMeat sliced;
    SimmerPieces diced;
    SimmerGuide simmerGuide;
    SimmerEffects simmerEffects;
    double lastElapsed=-1;
    internal static readonly Vector2 StovePosition=new(-23,-5);

    void PrepareSimmer(SimmerPath path)
    {
        var group=new GameObject("Stove",typeof(RectTransform),typeof(CanvasGroup));
        group.layer=root.gameObject.layer;
        stove=(RectTransform)group.transform;
        stove.SetParent(root,false);
        stove.sizeDelta=root.sizeDelta;
        stoveOpacity=group.GetComponent<CanvasGroup>();
        Image SheetAt(string name,float w,float h,float x,float y){
            var image=Layer<Image>(stove,name,w*SimmerPath.Scale,h*SimmerPath.Scale,x*SimmerPath.Scale,-y*SimmerPath.Scale);
            image.sprite=SpriteFor(name);
            return image;
        }
        RoastFlame Flames(string name){
            var f=new RoastFlame(128,128);
            var image=Layer<RawImage>(stove,name,158*SimmerPath.Scale,158.4f*SimmerPath.Scale,0,-15.8f*SimmerPath.Scale);
            image.texture=f.Texture;
            return f;
        }
        SheetAt("roastFire",253,253*272f/280f,0,31);
        coreFlame=Flames("FlameBack");
        Layer<SimmerRack>(stove,"Trivet",1048,1048);
        SheetAt("roastFront",235,235*100f/260f,0,64);
        logFlame=Flames("FlameFront");
        SheetAt("simmerPot",213,102,29.5f,-13);
        simmerLiquid=SheetAt("simmerLiquid",213,102,29.5f,-13);
        if(path.Fat){
            diced=Layer<SimmerPieces>(root,"DicedMeat",1048,1048);
            diced.Path=path;diced.Texture=SpriteFor("meat").texture;
        }
        simmerEffects=Layer<SimmerEffects>(stove,"SteamAndBubbles",1048,1048);
        simmerEffects.Path=path;
        if(path.Fat){
            sliced=Layer<SimmerMeat>(root,"RawMeat",1048,1048);
            sliced.Path=path;sliced.Texture=SpriteFor("jerky").texture;
        }
    }
    internal void Simmer(SimmerPath path,Vector2 hand)
    {
        bool drop=path.Stage==Phase.Drop;
        if(path.Fat){
            sliced.enabled=!path.Heating && (!drop||path.Age<.30f);
            if(sliced.enabled)sliced.SetVerticesDirty();
            diced.enabled=path.Heating||drop;
            if(diced.enabled)diced.SetVerticesDirty();
            SimmerHands(path,hand);
        }
        bool visible=path.Heating||drop && path.Age>.23f;
        if(stove.gameObject.activeSelf!=visible)stove.gameObject.SetActive(visible);
        if(visible){
            float alpha=drop?Mathf.SmoothStep(0,1,(path.Age-.23f)/.58f):1;
            stoveOpacity.alpha=alpha;
            stove.anchoredPosition=SimmerPath.Screen(StovePosition+Vector2.up*((1-alpha)*140));
            float power=(float)path.Heat*.01f;
            coreFlame.Simmer(path.Clock,power,false);
            logFlame.Simmer(path.Clock,power,true);
            float shade=path.Fat?(70+26*path.Progress)/255f:100/255f;
            simmerLiquid.color=new Color(shade,shade,shade,path.Fat?1:.94f-.16f*path.Progress);
            simmerEffects.SetVerticesDirty();
        }
        if(bar.gameObject.activeSelf!=path.Heating)bar.gameObject.SetActive(path.Heating);
        if(!path.Heating)return;
        // A stationary white zone needs no extra texture uploads before input.
        if(lastElapsed!=path.Elapsed){
            Window(path.Low*.01,path.High*.01);
            lastElapsed=path.Elapsed;
        }
        cursor.anchoredPosition=new Vector2((float)(7*path.Heat-350),0);
    }

    void SimmerHands(SimmerPath p,Vector2 point)
    {
        bool blade=p.Cutting;
        simmerGuide.enabled=blade || p.Clock-p.LastCut<.31f;
        if(simmerGuide.enabled)simmerGuide.SetVerticesDirty();
        paw.enabled=blade;
        if(mount)mount.gameObject.SetActive(blade);
        if(blade){
            // The tip is at (92,0) on both of the game's 256 x 630 knife sprites.
            var r=paw.rectTransform;
            r.pivot=new Vector2(92f/256,1);
            r.sizeDelta=new Vector2(256,630)*(350f/256);
            HandTool(true);
            r.anchoredPosition=point;
            int facing=p.Cuts==2?side:-side;
            r.localScale=new Vector3(facing,1,1);
            r.localRotation=Quaternion.Euler(0,0,facing*(p.Cuts==2?52:25));
        }
        float exit=p.Stage==Phase.Drop?Mathf.SmoothStep(0,1,p.Age/.23f):0;
        if(p.Heating||exit>=1){support.enabled=false;return;}
        float u=p.Alignment,angle=u*Mathf.PI*.5f;
        float reach=(hands.SupportStump?45:69)+Mathf.Sin(Mathf.PI*u)*44+exit*104;
        var anchor=new Vector2(-side*Mathf.Sin(angle),-Mathf.Cos(angle))*reach;
        Brace(WrapPath.Local(SimmerPath.Screen(anchor)),180+side*u*90,.72f*(1-exit));
    }
}
