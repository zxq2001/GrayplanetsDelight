using UnityEngine;
using UnityEngine.UI;

namespace GrayplanetsDelight;

internal sealed partial class KitchenView
{
    Image support;
    Vector2 bracePoint,braceVelocity,retreat;
    float braceAlpha;
    int previousCut=-1;
    Vector2 oldContact;
    float oldTurn;
    void MakeSupport(RectTransform parent,float width)
    {
        support=Layer<Image>(parent,"SupportingPaw",width,width*630/256);
        support.rectTransform.localScale=new Vector3(-hands.Side,1,1);
    }
    void Brace(Vector2 at,float turn,float opacity,bool grip=false)
    {
        support.enabled=opacity>.005f;
        support.sprite=host.handSprites[hands.SupportStump?10:grip?2:0];
        support.color=new Color(1,1,1,opacity);
        var r=support.rectTransform;
        r.pivot=hands.SupportStump?StumpPivot:new Vector2(66f/256,1-(grip?104:92)/630f);
        r.anchoredPosition=WrapPath.Screen(at);
        r.localRotation=Quaternion.Euler(0,0,turn);
    }
    void BracePot(StirPath path,bool dipped)
    {
        float rock=dipped?Mathf.Sin((float)path.Spin*2):0;
        var grip=WrapPath.Local(new Vector2(-hands.Side*(hands.SupportStump?446:422),Center));
        Brace(grip,-hands.Side*(52+rock*2),.84f,true);
    }
    void BraceFruit(JuicePath j,float dt)
    {
        bool aiming=j.Focus!=null && !j.Complete && j.Lock<=0;
        var away=new Vector2(-hands.Side,.32f).normalized;
        if(aiming){
            float clearance=hands.SupportStump?33:59;
            var target=j.Focus.Pos+away*(clearance+Mathf.Clamp01(j.Charge)*10);
            if(braceAlpha<=.005f){
                bracePoint=target+away*50;
                braceVelocity=Vector2.zero;
            }
            retreat=target+away*65;
            bracePoint=Vector2.SmoothDamp(bracePoint,target,ref braceVelocity,.058f,1800,dt);
        }else if(braceAlpha>0){
            bracePoint=Vector2.SmoothDamp(bracePoint,retreat,ref braceVelocity,.08f,1500,dt);
        }
        braceAlpha=Mathf.MoveTowards(braceAlpha,aiming?.6f:0,dt*5);
        Brace(bracePoint,-hands.Side*58,braceAlpha);
    }
    void BraceCut(PemmicanPath p)
    {
        if(p.Press){support.enabled=false;return;}
        var axis=p.Cuts[p.Stage];
        // Use the outer edge of the ingredient. The final stroke runs
        // horizontally, so brace from above and away from the moving blade.
        var normal=p.Stage==2?axis.Normal:axis.Normal*(-hands.Side*Mathf.Sign(axis.Normal.x));
        int index=p.Stage==2?(hands.Side==1?0:1):p.Stage;
        var center=p.Stage==2?(p.FoodCenter(0)+p.FoodCenter(1))*.5f:p.FoodCenter(index);
        float spacing=(index==0?40:49)+(hands.SupportStump?1:29);
        if(p.Stage==2)spacing=hands.SupportStump?34:74;
        support.rectTransform.sizeDelta=new Vector2(256,630)*((p.Stage==2?545:455)/256f);
        var target=center+normal*spacing;
        float turn=Mathf.Atan2(normal.x,normal.y)*Mathf.Rad2Deg+hands.Side*12;
        if(previousCut!=p.Stage){
            oldContact=previousCut<0?target:WrapPath.Local(support.rectTransform.anchoredPosition);
            oldTurn=previousCut<0?turn:support.rectTransform.localEulerAngles.z;
            previousCut=p.Stage;
        }
        float t=Mathf.Clamp01(p.Age/.16f);
        float u=Mathf.SmoothStep(0,1,t);
        var pos=Vector2.Lerp(oldContact,target,u);
        if(p.Stage>0)pos+=Vector2.down*(Mathf.Sin(t*Mathf.PI)*22);
        Brace(pos,Mathf.LerpAngle(oldTurn,turn,u),.6f);
    }
}
