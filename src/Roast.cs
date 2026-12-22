using UnityEngine;
using UnityEngine.UI;
using static GrayplanetsDelight.WrapGuide;

namespace GrayplanetsDelight;

internal sealed class RoastPath
{
    internal readonly FryWindow Window;
    internal Vector2 Point=new(187,124);
    internal float Clock,Rate,Heat,Finish,Rock;
    internal bool Held,Finished;
    internal bool Done=>Finished&&Finish>=.55f;
    internal int Score=>Mathf.RoundToInt((float)Window.Score(Heat));
    internal float Phase=>(float)Window.Doneness(Heat);
    readonly string startHint=L.F("roast.start",L.Attack());
    internal string Hint=>Finished?(Score>=92?L.T("hint.perfect"):Score>=75?L.T("hint.good"):Heat<Window.Target?L.T("roast.raw"):L.T("roast.over")):
        !Held?startHint:Rate==0?L.T("roast.closer"):"";
    internal RoastPath(System.Random rng,int intelligence){Window=new FryWindow(rng,intelligence,.45);}
    internal static float Power(Vector2 pos){
        float d=new Vector2((pos.x-200)*.96f,283-pos.y).magnitude;
        return Mathf.Pow(Mathf.Clamp01((184-d)/147),1.5f);
    }
    internal void Advance(Vector2 pos,bool held,float dt,Vector2 velocity,float penalty){
        Clock+=dt;
        if(Finished){
            Finish+=dt;
            Point=Vector2.Lerp(Point,new Vector2(201,128),1-Mathf.Exp(-9*dt));
            return;
        }
        // Keep the hand at its original grip. Rock the skewer about that grip,
        // then cook at the same meat position that the player sees.
        if(penalty>0){
            float angle=26.36f+Mathf.Clamp(velocity.y*.65f,-7,7);
            float target=7*Mathf.Sin(Clock*4.3f)+Mathf.Clamp(velocity.x*.45f,-5.5f,5.5f);
            Rock=Mathf.Lerp(Rock,penalty*target,1-Mathf.Exp(-10*dt));
            Vector2 Arm(float a)=>new Vector2(Mathf.Cos(a*Mathf.Deg2Rad),-Mathf.Sin(a*Mathf.Deg2Rad))*143;
            pos+=Arm(angle)-Arm(angle+Rock);
        }
        Point=pos;
        Rate=held?Power(Point):0;
        if(held)Heat=Mathf.Min(1,Heat+Rate*(float)Window.Speed*dt);
        if(Heat>=1||(!held&&Held&&Heat>=.002f))Finished=true;
        if(!held&&!Finished)Heat=0;
        Held=held&&!Finished;
    }
}

internal sealed partial class KitchenView
{
    RawImage fireSheet,frontSheet,meatSheet;
    RoastEffects roastFX;
    RawImage logs;
    RoastFlame coreFlame,logFlame;
    RawImage LiveFlame(string id,int tw,int th,int w,int h,float x,float y,out RoastFlame flame){
        var image=Layer<RawImage>(root,id,w*WrapPath.Scale,h*WrapPath.Scale);
        flame=new RoastFlame(tw,th);
        image.texture=flame.Texture;
        image.rectTransform.anchoredPosition=WrapPath.Screen(new Vector2(x,y));
        return image;
    }
    RawImage Sheet(string id,int w,int h,float x,float y){
        var image=Layer<RawImage>(root,id,w*WrapPath.Scale,h*WrapPath.Scale);
        image.texture=SpriteFor(id).texture;
        image.rectTransform.anchoredPosition=WrapPath.Screen(new Vector2(x,y));
        return image;
    }
    static void Frame(RawImage image,int i,int cols,int rows){
        image.uvRect=new Rect((i%cols)/(float)cols,1-(i/cols+1)/(float)rows,1f/cols,1f/rows);
    }
    internal void Roast(RoastPath p,Vector2 velocity){
        coreFlame.Draw(p.Clock,false);
        logFlame.Draw(p.Clock,true);
        Frame(meatSheet,Mathf.RoundToInt(p.Phase*6),5,5);
        var front=frontSheet.transform;
        if(p.Held && front.GetSiblingIndex()<meatSheet.transform.GetSiblingIndex())
            front.SetSiblingIndex(meatSheet.transform.GetSiblingIndex());
        if(!p.Held && front.GetSiblingIndex()>meatSheet.transform.GetSiblingIndex())
            front.SetSiblingIndex(logs.transform.GetSiblingIndex()+1);
        float angle=26.36f+Mathf.Clamp(velocity.y*.65f,-7,7)+p.Rock;
        var rot=Quaternion.Euler(0,0,angle);
        var center=WrapPath.Screen(p.Point);
        tool.rectTransform.anchoredPosition=center;
        tool.rectTransform.localRotation=rot;
        meatSheet.rectTransform.anchoredPosition=center;
        meatSheet.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Clamp(-velocity.x,-6,6)+p.Rock*.7f);

        var r=paw.rectTransform;
        r.sizeDelta=new Vector2(142,350)*(1.25f*WrapPath.Scale);
        r.pivot=hands.Stump?StumpPivot:new Vector2(.24f,.854f);
        r.anchoredPosition=center+(Vector2)(rot*Vector3.right)*(143*WrapPath.Scale);
        r.localRotation=Quaternion.Euler(0,0,angle+29.8f);
        bar.gameObject.SetActive(p.Held||p.Finished);
        cursor.anchoredPosition=new Vector2(700*(p.Heat-.5f),0);
        hint.text=p.Hint;
        roastFX.SetVerticesDirty();
    }
}
internal sealed class RoastEffects:MaskableGraphic
{
    internal RoastPath Path;
    protected override void OnPopulateMesh(VertexHelper m){
        m.Clear();var p=Path;if(p==null)return;
        for(int j=0;j<12;j++){
            float t=Mathf.Repeat(p.Clock*(.86f+.05f*j)+.38f*j,1);
            var pos=new Vector2(200+57*Mathf.Sin(37*j+1)+t*12*Mathf.Sin(j+t*4),272-t*(62+3*j));
            Line(m,pos,pos+Vector2.up*3,1.4f,new Color(1,1,1,(1-t)*.87f));
        }
        if(p.Phase<.46f)return;
        for(int j=0;j<6;j++){
            float t=Mathf.Repeat(p.Clock*.95f+.37f*j,1);
            Vector2 start=p.Point+new Vector2(-32+j*12,-23-t*44);
            float gray=p.Phase>2.5f?.6f:.92f;
            var tint=new Color(gray,gray,gray,(1-t)*Mathf.Clamp01((p.Phase-.46f)*.51f));
            for(int k=0;k<10;k++){
                Vector2 pt=start+new Vector2(4*Mathf.Sin(6*t+k*.56f),-2*k);
                Line(m,pt,pt+Vector2.up*2,p.Phase>2.5f?5:2,tint);
            }
        }
        if(p.Rate>.06f){
            float t=Mathf.Repeat(p.Clock*2.6f,1);
            var drip=p.Point+new Vector2(22*Mathf.Sin(Mathf.Floor(p.Clock*2.6f)*14),26);
            drip.y=Mathf.Lerp(drip.y,286,t*t);
            Dot(m,drip,1.8f,Color.white);
            if(t>.83f)for(int i=-2;i<=2;i++){
                float age=t-.83f;
                Dot(m,new Vector2(drip.x+i*age*55,285-age*(160-23*Mathf.Abs(i))),1,Color.white);
            }
        }
    }
}