using UnityEngine;
using UnityEngine.UI;
using static GrayplanetsDelight.WrapGuide;

namespace GrayplanetsDelight;

internal sealed partial class KitchenView
{
    Image bun,patty,lid;
    RawImage sauce;
    Texture2D sauceMap;
    Color32[] colors;
    BurgerGuide burgerGuide;
    int revision;
    void SetupBurger(BurgerPath b){
        bun=Draw("burger0",226,160);
        patty=Draw("burger1",218,154);
        sauce=Layer<RawImage>(root,"Sauce",187,97);
        sauceMap=new Texture2D(BurgerPath.W,BurgerPath.H,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        colors=new Color32[b.Field.Length];
        sauce.texture=sauceMap;
        lid=Draw("burger2",224,170);
        burgerGuide=Layer<BurgerGuide>(root,"Burger",1048,1048);
        burgerGuide.Path=b;
    }
    internal void StackBurger(BurgerPath b){
        float scale=b.Zoom*WrapPath.Scale;
        void Place(Graphic image,Vector2 at,float w,float h,float squash=0){
            var r=image.rectTransform;
            r.anchoredPosition=WrapPath.Screen(b.Screen(at));
            r.sizeDelta=scale*new Vector2(w*(1+squash*.3f),h*(1-squash));
        }
        Place(bun,new Vector2(200,267),226,160);
        Place(patty,b.Stage==0?b.Food-Vector2.up*(20+b.Height):b.Meat,218,154,b.Stage==0?b.Squash:0);
        lid.enabled=b.Stage>=2;
        if(lid.enabled){
            Place(lid,b.Food-Vector2.up*b.Height,224,170,b.Squash);
            lid.rectTransform.localRotation=Quaternion.Euler(0,0,-b.Angle*Mathf.Rad2Deg);
        }
        sauce.enabled=b.Revision>0;
        if(sauce.enabled){
            Place(sauce,b.Meat,187,97);
            if(revision!=b.Revision){
                revision=b.Revision;
                for(int i=0;i<colors.Length;i++){
                    float a=b.Field[i],g=i+187<colors.Length?b.Field[i+187]:0;
                    int shade=a<.14f?90:a<.32f?148:a<.63f?176:a<1.3f?201:a<1.85f?222:242;
                    if(a>.18f&&g-a>.12f)shade+=30;
                    if(a>.12f&&a-g>.15f)shade-=26;
                    byte v=(byte)Mathf.Min(255,shade);
                    colors[(96-i/187)*187+i%187]=new Color32(v,v,v,a<.035f?(byte)0:(byte)(255*Mathf.Clamp01(a*10)));
                }
                sauceMap.SetPixels32(colors);sauceMap.Apply(false);
            }
        }
        burgerGuide.SetVerticesDirty();
        paw.enabled=b.Stage!=3&&!b.Falling;
        if(paw.enabled){
            bool pouring=b.Stage==1;
            Vector2 at=pouring?b.Spout+new Vector2(20+67*Mathf.Sin(b.Tilt),-16-67*Mathf.Cos(b.Tilt)):b.Hand+new Vector2(23,-8);
            MoveGrasp(WrapPath.Screen(at));
            var r=paw.rectTransform;
            r.localScale=Vector3.one;
            r.localRotation=native.rectTransform.localRotation*Quaternion.Euler(0,0,pouring?64:46);
            paw.color=new Color(1,1,1,pouring?.65f:b.Grab?.5f:.84f);
        }
        hint.text=b.Hint;
    }
}

internal sealed class BurgerGuide:MaskableGraphic
{
    internal BurgerPath Path;
    static Color Gray(float v)=>new(v,v,v,1);
    protected override void OnPopulateMesh(VertexHelper m){
        m.Clear();var b=Path;if(b==null)return;
        foreach(var drip in b.Drips){
            float age=b.Time-drip.Time;if(age>.47f)continue;
            Vector2 p=b.Screen(drip.Pos),q=p+Vector2.up*(160*age*age*b.Zoom);
            if(age<.25f)Line(m,p,q,2,Gray(.9f));
            Dot(m,q,2.7f,Color.white);
        }
        if(b.Stage==3){
            for(int j=-2;j<=2;j++){
                int x=31*j;float y=48*Mathf.Sqrt(1-x*x/(93f*93));
                float thickness=b.Field[(Mathf.RoundToInt(y*.86f)+48)*187+93+x];
                if(thickness>1.1f)Dot(m,b.Meat+new Vector2(x,y-2),Mathf.Min(8,thickness*3),Gray(.9f));
            }
            return;
        }
        if(b.Stage==1){
            Vector2 tip=b.Spout-Vector2.up*16,last=tip;
            for(int i=b.Drops.Count-1;i>=0;i--){
                var d=b.Drops[i];float t=Mathf.Clamp01((b.Time-d.Time)/.058f);
                var next=b.Screen(d.Pos)-Vector2.up*(16*(1-t*t));
                if((last-next).sqrMagnitude<1024)Line(m,last,next,2+3*b.Flow,Gray(.94f));
                Dot(m,next,2.4f,Color.white);last=next;
            }
            Vector2 axis=new(Mathf.Sin(b.Tilt),-Mathf.Cos(b.Tilt)),right=new(-axis.y,axis.x);
            void Stripe(float from,float to,float width,float shade,float offset=0){
                var p=tip+offset*right;
                Line(m,p+axis*from,p+axis*to,width,Gray(shade));
            }
            Stripe(0,20,6,.9f);Stripe(8,20,10,.65f);Stripe(20,38,29,.86f);
            Stripe(34,101,47-3*b.Flow,1);Stripe(35,100,44-3*b.Flow,.8f);
            Stripe(37,96,4,.95f,-17);Stripe(37,96,5,.61f,17);
            Stripe(20,31,26,.27f);Stripe(18,20,24,.66f);
            for(int i=-9;i<12;i+=5)Stripe(22,28,2,.55f,i);
            Stripe(39,90,7,.16f,-10);
            if(b.Stock>0)Stripe(40,40+49*b.Stock,5,1,-10);
            Ring(m,b.Spout,5,2,Color.black,false);Ring(m,b.Spout,5,1,Color.white,false);
        }else if(!b.Falling){
            var center=b.Screen(b.Goal);
            Vector2 At(float a)=>center+b.Zoom*new Vector2(90*Mathf.Cos(a),45*Mathf.Sin(a));
            for(int j=0;j<40;j++){
                float a=j*Mathf.PI/20;
                Line(m,At(a),At(a+.085f),3,Color.black);Line(m,At(a),At(a+.085f),1.5f,Color.white);
            }
            if(b.Grab){
                Line(m,center-Vector2.right*7,center+Vector2.right*7,2,Color.white);
                Line(m,center-Vector2.up*7,center+Vector2.up*7,2,Color.white);

            }else{
                var p=b.Screen(b.Food-Vector2.up*(b.Stage==0?20:18));
                Ring(m,p,11,3,Color.black,false);Ring(m,p,11,1.6f,Color.white,false);Dot(m,p,2,Color.white);
                var q=b.Screen(new Vector2(200,213));
                Line(m,q-Vector2.up*21,q,2,Gray(.6f));
                for(int j=-1;j<=1;j+=2)Line(m,q+new Vector2(7*j,-7),q,2,Gray(.6f));
            }
        }
    }
}