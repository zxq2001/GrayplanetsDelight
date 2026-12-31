using System;
using UnityEngine;

namespace GrayplanetsDelight;

[DefaultExecutionOrder(1000)]
internal sealed partial class BitePose : MonoBehaviour
{
    const float Duration=.50f,Contact=.30f;
    Body body;
    FacialExpression face;
    int slot;
    Meal meal;
    Item carried;
    bool contact,wasHolding,canEmpty;
    double started;
    float initialRaise,raised,initialPush,pushed,loweredAt;
    Vector2 foodOffset,grip;
    float biteAngle;
    bool pot,bowl;

    static bool HasHand(Body owner,int hand)
    {
        if(!owner.slots[hand])return false;
        for(int i=3+hand*3;i<6+hand*3;i++){
            var part=owner.limbs[i];
            if(!part || part.dismembered || !part.joint || !part.gameObject.activeInHierarchy)return false;
        }
        return true;
    }

    internal static int Choose(Body owner,Item food)
    {
        int main=owner.handSlot;
        if(main is not (0 or 1) || owner.slots==null || owner.slots.Length<3 ||
           owner.limbs==null || owner.limbs.Length<9 || !owner.limbs[0] || !owner.slots[2])return -1;
        int other=1-main;
        bool primary=HasHand(owner,main),secondary=HasHand(owner,other);
        if(!primary)return secondary?other:-1;
        if(!secondary)return main;
        if(food && owner.GetItem(other)==food)return other;
        return !owner.HoldingItem(main) || food && owner.GetItem(main)==food?main:other;
    }

    internal static bool Play(Meal next)
    {
        var owner=next.Owner;
        if(!Meal.Enabled || !owner || !owner.isActiveAndEnabled || !next.BeforeSprite)return false;
        BitePose pose=null;
        try{
            int hand=Choose(owner,next.Source);
            if(hand<0 || Blocked(owner,hand) ||
               !owner.limbs[0].TryGetComponent<FacialExpression>(out var head) || !head.head)return false;
            if(!owner.TryGetComponent(out pose))pose=owner.gameObject.AddComponent<BitePose>();
            bool continuing=pose.enabled && pose.meal!=null && pose.slot==hand;
            float lift=continuing?pose.raised:0,press=continuing?pose.pushed:0;
            // Rapid clicks before contact share the approaching bite. In
            // particular, the last click must not postpone contact forever.
            float resume=0;
            if(continuing && !pose.contact){
                float elapsed=(float)(Time.timeAsDouble-pose.started);
                // UseItem may run before LateUpdate on the contact frame.
                if(elapsed+Mathf.Min(Time.deltaTime*.5f,.03f)>=Contact){
                    pose.meal.ReleaseSound();
                }else{
                    resume=elapsed;
                    if(pose.meal.Source && pose.meal.Source==next.Source)
                        next.BeforeSprite=pose.meal.BeforeSprite;
                    lift=pose.initialRaise;
                    press=pose.initialPush;
                }
            }
            pose.enabled=false;
            return pose.Begin(next,head,hand,lift,press,resume);
        }catch(Exception e){
            if(pose)pose.enabled=false;
            Plugin.Log.LogWarning("Could not start eating animation: "+e.Message);
            return false;
        }
    }

    bool Begin(Meal next,FacialExpression head,int hand,float lift,float press,float resume)
    {
        body=next.Owner;face=head;slot=hand;
        for(int i=0;i<3;i++){
            var limb=body.limbs[3+slot*3+i];
            if(!limb.TryGetComponent(out originals[i]) || !originals[i].enabled ||
               originals[i].forceRenderingOff)return false;
        }
        meal=next;
        carried=body.GetItem(slot);
        wasHolding=carried;
        canEmpty=carried && carried==next.Source && !next.AfterSprite;
        contact=false;initialRaise=lift;initialPush=press;
        // A repeat skips part of the lift, but vanilla restarts the whole
        // mouth timer. Ease back to rest when that timer ends, or the stock
        // half-open mouth flashes again after the hand has dropped.
        float skip=Mathf.Max(.12f*lift,resume);
        started=Time.timeAsDouble-skip;
        loweredAt=Duration+skip;
        enabled=true;
        FitFood();
        ShowArm();
        Refresh();
        return enabled;
    }

    void OnDisable()
    {
        Restore();
        meal?.ReleaseSound(true);
        meal=null;
        carried=null;
    }

    void LateUpdate()=>Refresh();
    void Refresh()
    {
        try{
            if(!Meal.Enabled || !body || !body.isActiveAndEnabled || !face || !face.head ||
               !body.slots[2] || !HasHand(body,slot) || Blocked(body,slot)){
                enabled=false;return;
            }
            var now=body.GetItem(slot);
            if(now?now!=carried:wasHolding&&!canEmpty){
                enabled=false;return;
            }
            for(int i=0;i<3;i++)if(!originals[i] || !originals[i].enabled ||
               originals[i].transform!=body.limbs[3+slot*3+i].transform){
                enabled=false;return;
            }
            float t=(float)(Time.timeAsDouble-started);
            if(!contact && t>=Contact){
                contact=true;
                meal.ReleaseSound();
            }
            if(t>=loweredAt){
                if(body.eatTime<=Time.deltaTime+.001f && face.head.sprite==face.defaultHeadMouthHalf)Mouth(t);
                enabled=false;return;
            }
            Draw(t);
        }catch(Exception e){
            enabled=false;
            Plugin.Log.LogWarning("Eating animation stopped: "+e.Message);
        }
    }

    void FitFood()
    {
        pot=meal.Id==CookingPot.Id;
        bowl=meal.Id is "soup" or "bowlofcereal" || Desserts.IsBowl(meal.Id);
        Vector2 ext=meal.BeforeSprite.bounds.extents;
        if(meal.Drink){
            // The pivot for a sip is the bottle neck or the nearer edge of a rim.
            foodOffset=pot?new Vector2(-.78f,.28f):bowl?new Vector2(-.36f,.34f):
                new Vector2(0,ext.y-.045f);
            grip=pot?new Vector2(-.19f,.29f):bowl?new Vector2(.06f,.25f):
                new Vector2(Mathf.Max(0,ext.y-.91f),Mathf.Min(.26f,ext.x*.5f));
            biteAngle=pot?45:bowl?36:101;
        }else{
            (foodOffset,grip,biteAngle)=meal.Id switch {
                "banana"=>(new Vector2(.51f,-.32f),new Vector2(.08f,.13f),-62f),
                "bread"=>(new Vector2(.47f,-.22f),new Vector2(.08f,.18f),-23f),
                "burger"=>(new Vector2(.49f,-.26f),new Vector2(.06f,.26f),-8f),
                _ when ext.y>ext.x*1.4f=>(new Vector2(ext.y*.79f,-ext.y*.48f),new Vector2(.05f,.11f),56f),
                _=>(new Vector2(ext.x*.8f,-ext.y*.46f),new Vector2(.05f,Mathf.Min(.26f,ext.y*.45f)),-12f)
            };
        }
    }

    static float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    static Quaternion Rotate(float z)=>Quaternion.Euler(0,0,z);
    Vector2 Point(int index)
    {
        var limb=body.limbs[3+slot*3+index];
        return transform.InverseTransformPoint(limb.transform.TransformPoint(limb.joint.anchor));
    }
    void Pose(int i,Vector2 pivot,Vector2 target,Quaternion delta)
    {
        var source=originals[i].transform;
        var copy=images[i].transform;
        copy.localPosition=(Vector3)target+delta*(source.localPosition-(Vector3)pivot);
        copy.localRotation=delta*source.localRotation;
        copy.localScale=source.localScale;
    }

    void Draw(float t)
    {
        // A new bite starts at the current pose, without a queue or a snap to idle.
        raised=Mathf.Lerp(initialRaise,1,Ease(t,.12f*initialRaise,.215f))*(1-Ease(t,.325f,loweredAt));
        pushed=initialPush*(1-Ease(t,.12f*initialRaise,.206f))+
            Ease(t,.21f,.29f)*(1-Ease(t,.31f,.39f));
        Vector2 mouth=transform.InverseTransformPoint(body.slots[2].transform.position);
        float tilt=Mathf.DeltaAngle(0,body.limbs[0].transform.localEulerAngles.z);
        Vector2 lip=mouth+(Vector2)(Rotate(tilt)*new Vector2(-.04f,.14f));
        float angle=biteAngle+tilt*(meal.Drink?.45f:.7f);
        Vector2 centre;
        if(meal.Drink){
            angle-=(pot?33:bowl?27:44)*(1-pushed);
            centre=lip-(Vector2)(Rotate(angle)*foodOffset)+new Vector2(.13f,-.08f)*(1-pushed);
        }else{
            centre=lip+(Vector2)(Rotate(tilt)*(foodOffset+new Vector2(.20f,-.13f)*(1-pushed)));
        }

        Vector2 support=Rotate(tilt*.5f)*grip;
        Vector2 shoulder=Point(0),elbow=Point(1),wrist=Point(2);
        var paw=originals[2].transform;
        float rest=paw.localEulerAngles.z;
        float turn=Mathf.DeltaAngle(rest,116+tilt*.45f);
        Vector2 target=centre-support-(Vector2)(Rotate(turn)*(paw.localPosition-(Vector3)wrist));
        Vector2 reach=Vector2.Lerp(wrist,target,raised)+Vector2.right*((pot?2.65f:1.95f)*raised*(1-raised));

        // Solve both segments in mirrored body space. Preserve actual arm lengths.
        float a=(elbow-shoulder).magnitude,b=(wrist-elbow).magnitude;
        Vector2 dir=(reach-shoulder).normalized;
        float d=Mathf.Clamp((reach-shoulder).magnitude,Mathf.Abs(a-b)+.001f,a+b);
        float along=(a*a-b*b+d*d)/(2*d);
        float across=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
        Vector2 bend=shoulder+dir*along+new Vector2(dir.y,-dir.x)*across;
        reach=shoulder+dir*d;
        Pose(0,shoulder,shoulder,Rotate(Vector2.SignedAngle(elbow-shoulder,bend-shoulder)));
        Pose(1,elbow,bend,Rotate(Vector2.SignedAngle(wrist-elbow,reach-bend)));
        Pose(2,wrist,reach,Rotate(turn*raised));
        ShowFood(raised,Mathf.LerpAngle(rest+meal.RestAngle,angle,raised),support,Ease(t,.245f,.33f));
        Mouth(t);
    }
    void Mouth(float t)
    {
        if(!body.disfigured && !body.limbs[0].dislocated && !body.HoldingItem(2))
            face.head.sprite=t<.19f || t>=.37f?face.defaultHead:
                t<.23f || t>=.31f?face.defaultHeadMouthHalf:face.defaultHeadMouth;
    }
}
