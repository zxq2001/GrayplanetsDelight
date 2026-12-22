using UnityEngine;
using UnityEngine.UI;

namespace GrayplanetsDelight;

// Coordinates here use the same 400-unit, y-down surface as DoughPath.
// Only the native physical hand centre drives scoring. The helper has its own spring.
internal sealed class DoughMotion
{
    internal Vector2 Helper,Velocity;
    internal float Spread,Setback,Opacity=.85f,ToeIn=4,HelperTurn;
    float spreadVelocity,turnVelocity;
    internal DoughMotion(Vector2 start,bool stumps){
        Helper=start;
        Spread=stumps?42:55;
        Setback=stumps?0:13;
    }

    internal void Tick(DoughPath d,Vector2 hand,bool stumps,float dt)
    {
        if(dt<=0)return;
        Helper=Vector2.SmoothDamp(Helper,hand,ref Velocity,stumps?.082f:.055f,1800,dt);
        // Don't let a fast reversal pull the helper across the working paw.
        Helper=hand+Vector2.ClampMagnitude(Helper-hand,stumps?22:15);
        float reach=d.Held?d.Extension:0;
        float close=d.Folding&&d.Held?1-Mathf.SmoothStep(0,1,d.Pressure):0;
        float target=d.Held?Mathf.Lerp(47+reach*5,46,close):55;
        if(stumps)target-=13;
        // Palm heels remain on the broad part of the dough as the fingertips reach the arc.
        float back=stumps?reach*10:13+reach*17-close*10;
        Setback=Mathf.Lerp(Setback,back,1-Mathf.Exp(-28*dt));
        Spread=Mathf.SmoothDamp(Spread,target,ref spreadVelocity,.065f,300,dt);
        float toe=d.Held?2+5*reach*reach+5*close:4;
        ToeIn=Mathf.Lerp(ToeIn,toe,1-Mathf.Exp(-22*dt));
        float sideSpeed=Vector2.Dot(Velocity,d.Across);
        HelperTurn=Mathf.SmoothDamp(HelperTurn,Mathf.Clamp(-.014f*sideSpeed,-7,7),ref turnVelocity,.058f,260,dt);
        float alpha=d.Sealing?.70f:!d.Held?.85f:!d.Folding?.60f:
            Mathf.Lerp(.50f,.40f,Mathf.InverseLerp(45,17,Vector2.Distance(d.Contact,d.Target)));
        Opacity=Mathf.Lerp(Opacity,alpha,1-Mathf.Exp(-28*dt));
    }
}

internal sealed partial class KitchenView
{
    readonly Image doughHelper;
    readonly DoughMotion doughMotion;
    internal void StepDoughHands(DoughPath dough,Vector2 hand,float dt)=>
        doughMotion.Tick(dough,WrapPath.Local(hand),hands.BothMissing,dt);

    internal void Knead(DoughPath d,Vector2 hand)
    {
        var pose=doughMotion;
        Vector2 centre=WrapPath.Local(hand);
        float angle=d.PoseAngle;
        Vector2 axis=new(Mathf.Cos(angle),Mathf.Sin(angle));
        Vector2 across=Vector2.Perpendicular(axis);
        float turn=-90-angle*Mathf.Rad2Deg;
        float lift=Mathf.Sin(d.Seal*Mathf.PI);
        bool closing=d.Torn && d.Seal<.7f || d.Held&&d.Folding&&d.Fold<.83f;
        float pressure=(d.Held?d.Pressure:0);
        void DrawPalm(Image im,int sign,bool helper)
        {
            // Use the game's open hand to push, the closed grip to fold, and
            // the open hand again to press. Stumps keep the same contact patch.
            bool stump=hands.PairStump;
            int frame=stump?10:closing?2:d.Held&&!d.Folding&&d.ShowTarget?1:0;
            im.sprite=host.handSprites[frame];
            im.color=new Color(1,1,1,pose.Opacity);
            var rect=im.rectTransform;
            rect.pivot=stump?StumpPivot:new Vector2(66f/256,1-(closing?101:92)/630f);
            float width=(hands.OneHand?600:510)*(1+.04f*lift);
            rect.sizeDelta=new Vector2(width*(1+.04f*pressure),width*630/256*(1-.035f*pressure));
            rect.localScale=new Vector3(sign,1,1);
            Vector2 at=helper?pose.Helper:centre;
            if(d.Torn){
                var grip=helper?DoughPath.Center+d.Axis*32:d.Contact;
                at=Vector2.Lerp(grip,DoughPath.Center+d.Axis*54,Mathf.SmoothStep(0,1,d.Seal));
            }
            if(!hands.OneHand)at+=across*sign*(pose.Spread+lift*6);
            at-=axis*(lift*13+(hands.OneHand?0:pose.Setback));
            rect.anchoredPosition=WrapPath.Screen(at);
            float sway=helper?pose.HelperTurn:Mathf.Clamp(host.handVelocity.x*.5f,-7,7);
            rect.localRotation=Quaternion.Euler(0,0,turn+sign*pose.ToeIn+sway);
        }
        DrawPalm(paw,hands.OneHand?hands.RemainingSide:hands.Side,false);
        if(doughHelper)DrawPalm(doughHelper,-hands.Side,true);
        doughGuide.SetVerticesDirty();
        doughSurface.SetVerticesDirty();
        hint.text=d.Hint;
    }
}
