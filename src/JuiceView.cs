using UnityEngine;
using UnityEngine.UI;
using static GrayplanetsDelight.WrapGuide;

namespace GrayplanetsDelight;

internal sealed partial class KitchenView
{
    readonly RectTransform juiceRoot;
    readonly Image[] produce;
    readonly JuiceGraphic pool,guideJuice;
    internal void Squeeze(JuicePath j,Vector2 hand,float dt)
    {
        const float scale=WrapPath.Scale;
        var point=WrapPath.Local(hand);
        BraceFruit(j,dt);
        for(int i=0;i<3;i++){
            var p=j.Pieces[i];
            var image=produce[i];
            image.enabled=!p.Gone || p.BounceAge>=0;
            if(!image.enabled)continue;
            var r=image.rectTransform;
            r.anchoredPosition=WrapPath.Screen(p.Pos-Vector2.up*p.Lift);
            r.localRotation=Quaternion.Euler(0,0,-p.Angle*Mathf.Rad2Deg);
            r.localScale=p.Softened?new Vector3(1.06f,.84f,1):Vector3.one;
        }
        float shake=j.Lock>0?3*Mathf.Exp(-14*(.29f-j.Lock)):0;
        juiceRoot.anchoredPosition=JuicePath.Dir(j.Clock*164)*(shake*scale);
        float t=Mathf.Clamp01((.29f-j.Lock)/.23f);
        float back=Mathf.SmoothStep(0,1,t);
        var anchor=Vector2.Lerp(j.Impact,point,back);
        float lift=j.Lock>0?back*51+Mathf.Sin(t*Mathf.PI)*24:51+j.Charge*21;
        paw.enabled=!j.Complete || j.Lock>.06f;
        HandTool(false);
        if(mount)mount.gameObject.SetActive(!j.Complete || j.Lock>.06f);
        var grip=paw.rectTransform;
        grip.anchoredPosition=WrapPath.Screen(anchor+new Vector2(.99f*side,-.39f)*lift);
        grip.localRotation=native.rectTransform.localRotation*Quaternion.Euler(0,0,side*(.93f-.011f*lift)*Mathf.Rad2Deg);
        float size=1+lift*.0008f;
        grip.localScale=new Vector3(size*side,size,1);
        guideJuice.Hand=point;
        pool.SetVerticesDirty();guideJuice.SetVerticesDirty();
        hint.text=j.Hint;
    }
}

internal sealed class JuiceGraphic : MaskableGraphic
{
    internal JuicePath Path;
    internal bool Foreground;
    internal Vector2 Hand;
    static Color Gray(float g,float a=1)=>new(g,g,g,a);
    static void Circle(VertexHelper m,Vector2 p,float radius,float w,bool dashed=false)
    {
        Ring(m,p,radius,w+2.3f,Color.black,dashed);
        Ring(m,p,radius,w,Color.white,dashed);
    }
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        var j=Path;
        if(j==null)return;
        if(Foreground){
            if(!j.Complete && j.Lock<=0){
                foreach(var p in j.Pieces){
                    if(p.Gone || (j.Charging && j.Focus!=p))continue;
                    Circle(m,p.Pos,14,j.Focus==p?1.9f:1.2f,!j.Charging);
                }
                float radius=j.Charging?Mathf.Max(3,14+(1-j.Charge)*31):6;
                Circle(m,Hand,radius,Mathf.Abs(j.Charge-1)<.11f?3:1.4f);
            }
        }else if(j.Fill>.02f){
            float r=69*Mathf.Sqrt(j.Fill);
            var center=JuicePath.Center;
            Dot(m,center,r,Gray(.34f));
            Ring(m,center,r,1.6f,Gray(.5f),false);
            for(int i=0;i<22;i++){
                var spot=center+JuicePath.Dir(i*2.4f+j.Clock*.045f)*((.68f+i%6*.045f)*r);
                Dot(m,spot,1+i%3,Gray(.65f));Dot(m,spot,.3f+i%3,Gray(.27f));
            }
        }
        for(int i=0;i<3;i++){
            var p=j.Pieces[i];
            if(!p.Crushed)continue;
            float age=j.Clock-p.CrushedAt;
            if(Foreground && age>.54f)continue;
            if(!Foreground && age<.45f)
                Ring(m,p.Pos,22+80*age,1.6f,Gray(1,1-age/.45f),false);
            int count=Foreground?(p.Overhit?49:23):24;
            for(int k=0;k<count;k++){
                float noise=j.Noise[k+i*33];
                var direction=JuicePath.Dir(k*2.4f+i);
                if(Foreground){
                    float life=.2f+noise*.34f;
                    if(age>=life)continue;
                    float speed=36+j.Noise[k+62]*(p.Overhit?279:119);
                    var pos=p.Pos+direction*(age*speed)+Vector2.up*(age*(50-150*age));
                    Dot(m,pos,(.8f+noise*2)*Mathf.Clamp01((life-age)*7),Gray(.9f));
                }else{
                    var pos=p.Pos+direction*(noise*34);
                    var width=Vector2.right*(2+k%5);
                    Line(m,pos-width,pos+width,4+k%6,Gray(.35f+.31f*j.Noise[k+70]));
                }
            }
        }
    }
}
