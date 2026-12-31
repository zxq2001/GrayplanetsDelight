using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
namespace GrayplanetsDelight;

internal sealed partial class KitchenView
{
    const float Zoom=1.36f;
    internal static Vector2 Cold(float x,float y)=>new(x*Zoom,(318-y)*Zoom);
    internal static Vector2 LocalCold(Vector2 p)=>new(p.x/Zoom,318-p.y/Zoom);
    Image coneBack,wrapFace,point,spout,dropped,board,plate,film,cup,frostCup,emptyCup;
    readonly Image[,] bands=new Image[3,3];
    IceGraphic marks,powder,falling;
    CreamJet jet;
    Image SheetCold(string name,float w,float h,float px=.5f,float py=.5f)
    {
        var im=Draw("cold"+name,w*Zoom,h*Zoom);
        im.rectTransform.pivot=new Vector2(px,1-py);
        return im;
    }
    static void Place(Image i,float x,float y,float tilt=0,int flip=1,float size=1)
    {
        var r=i.rectTransform;
        r.anchoredPosition=Cold(x,y);r.localRotation=Quaternion.Euler(0,0,tilt);
        r.localScale=new Vector3(flip*size,size,1);
    }
    void NativeGrip(Image i,bool secondary,float x,float y,float tilt,float w,bool close)
    {
        bool stump=secondary?hands.SupportStump:hands.Stump;
        i.sprite=host.handSprites[stump?10:close?2:0];
        i.rectTransform.pivot=stump?StumpPivot:new Vector2(.24f,close?.832f:.852f);
        i.rectTransform.sizeDelta=new Vector2(w,w*630/256)*Zoom;
        int flip=secondary?-side:side;
        Place(i,x,y,tilt*flip,flip);
    }
    void Nozzle(string suffix)
    {
        jet=Layer<CreamJet>(root,"SoftServe",1048,1048);
        jet.texture=SpriteFor("coldJet"+suffix).texture;
        spout=SheetCold("Nozzle",132,115,.5f,174/180f);
    }
    // Change the grip inside the minigame only, never the player's equipped slot.
    bool HelperHolds=>hands.Stump&&!hands.SupportStump;
    int HoldingSide=>HelperHolds?-side:side;
    RectTransform remainingCream;
    const float GaugeHeight=384;
    void MakeCreamGauge()
    {
        // Keep the meter clear of the forearm when the main hand is swapped.
        var frame=Layer<Image>(root,"Cream meter",30,GaugeHeight+12,-HoldingSide*397,8);
        frame.color=new Color32(220,220,220,255);
        var well=Layer<Image>(frame.transform,"Well",25,GaugeHeight+7);
        well.color=new Color32(15,15,15,255);
        remainingCream=Layer<Image>(well.transform,"Remaining",19,GaugeHeight,0,-GaugeHeight/2).rectTransform;
        remainingCream.pivot=new Vector2(.5f,0);
        for(int i=1;i<4;i++){
            float y=GaugeHeight*(i*.25f-.5f);
            Layer<Image>(frame.transform,"Tick",9,3,-11,y).color=Color.black;
            Layer<Image>(frame.transform,"Tick",9,3,11,y).color=Color.black;
        }
    }
    void MakeSwirl(string suffix)
    {
        coneBack=SheetCold("Rim",214,32);
        dropped=SheetCold("Roll"+suffix,171,72);dropped.enabled=false;
        Nozzle(suffix);
        for(int k=0;k<3;k++){
            bands[k,0]=SheetCold("Return"+suffix,188,78);
            bands[k,1]=SheetCold("Return"+suffix,188,78);
            if(k==2)point=SheetCold("Point"+suffix,100,100,.5f,.78f);
            bands[k,2]=SheetCold("Roll"+suffix,188,78);
        }
        wrapFace=SheetCold("Wrap",214,228,.5f,4/228f);
    }
    internal void Swirl(SoftServe c)
    {
        float exit=SmoothStep(0,1,c.Finish/.55f);
        float x=Lerp(c.X,0,exit),y=Lerp(c.Y,320,exit),angle=-c.Lean*Rad2Deg;
        int facing=HoldingSide;
        Place(coneBack,x,y,angle);Place(wrapFace,x,y,angle,facing);
        float width=IceGripWidth/.78f;
        float tilt=Clamp(host.handVelocity.x*.5f,-12,12)*(1-exit);
        if(hands.Stump){
            // The main arm props up the narrow end from behind. With two
            // stumps, the other one presses against the opposite face.
            if(paw.transform.GetSiblingIndex()!=0)paw.transform.SetAsFirstSibling();
            float height=hands.SupportStump?149:175;
            NativeGrip(paw,false,x+side*(hands.SupportStump?28:22)-height*c.Lean,
                y+height,38+(angle+tilt*.35f)*side,width*.83f,true);
            if(hands.SupportStump)NativeGrip(support,true,x-side*32-134*c.Lean,
                y+134,40-(angle+tilt*.35f)*side,width*.83f,true);
        }
        if(!hands.Stump||HelperHolds){
            Image holder=HelperHolds?support:paw;
            var grip=holder.rectTransform;
            bool open=((DessertGrip)holder).Hold(host.handSprites[8]);
            if(!open)holder.sprite=host.handSprites[2];
            var hand=native.rectTransform;
            grip.sizeDelta=hand.rect.size*(.88f*coneBack.rectTransform.rect.width/312f);
            grip.pivot=open?new Vector2(68f/256,1-194f/630):hand.pivot;
            grip.anchoredPosition=Cold(x,y+SoftServe.GripDepth);
            grip.localScale=new Vector3(facing,1,1);
            grip.localRotation=Quaternion.Euler(0,0,facing*(open?9:40)+tilt);
            holder.color=native.color;
        }
        if(marks)marks.SetVerticesDirty();
        remainingCream.localScale=new Vector3(1,Clamp01(1-c.Used),1);
        dropped.enabled=c.Slip>0&&c.Slip<.8f;
        if(dropped.enabled)Place(dropped,c.DropX+c.Side*(39+c.Slip*310),c.DropY+c.Slip*c.Slip*1140,-c.Side*c.Slip*140);
        spout.enabled=exit<1;
        Place(spout,0,128+3*c.Flow-210*exit);
        float top=y,mid=x,land=x+c.Contact;
        for(int i=0;i<3;i++){
            var r=c.Rows[i];
            float u=Clamp01(r.Mass/.11f),h=r.Height*.77f;
            float xx=x+c.Stress*c.Side*(i+1)*7+r.Base*c.Lean;
            float yy=y-r.Base+c.Stress*c.Stress*7;
            float size=(i==0?1:i==1?.91f:.82f)*SmoothStep(0,1,u);
            void Roll(int pass,float a,float b,float level,float slope,float show){
                var band=bands[i,pass];
                band.enabled=show>.001f&&r.Mass>0;
                if(!band.enabled)return;
                a=SoftServe.FoldEdge(i,r.Center,a);
                b=SoftServe.FoldEdge(i,r.Center,b);
                float span=Abs(b-a),pool=1-InverseLerp(10,57,r.Right-r.Left);
                float swelling=pass==2?pool*Clamp01(r.Mass):0;
                float width=span+size*(64+62*swelling);
                float tall=Min(99,(pass==2?78:70)*size*(1-.12f*r.Pinch)+swelling*19);
                band.rectTransform.sizeDelta=new Vector2(width,tall)*Zoom;
                Place(band,xx+(a+b)/2,yy-level,angle+slope*Clamp01(span/38)-c.Stress*7*c.Side);
                band.color=new Color(1,1,1,show);
            }
            float back=SmoothStep(0,1,InverseLerp(3,22,r.Return));
            Roll(0,r.First,r.Anchor,Min(6,h*.2f),r.Slope*8,1);
            Roll(1,r.Turn,r.Turn+r.Sign*r.Return,h*.86f,r.Slope*11,back);
            Roll(2,r.Anchor,r.Turn,h*.56f,-r.Slope*10,1);
            if(r.Mass>0){
                top=yy-h;mid=xx+r.Center;
                // End the stream on the same projection as the swept ribbon.
                land=xx+SoftServe.FoldEdge(i,r.Center,c.Contact);
            }
        }
        float tip=Max(Clamp01(c.Top/.61f),c.Tip);
        point.enabled=tip>.01f&&c.Caught>.08f;
        if(point.enabled){
            point.rectTransform.sizeDelta=new Vector2(96*SmoothStep(0,1,tip/.48f),tip*(69+28*c.Tip))*Zoom;
            Place(point,mid,top+12,-c.TipX*.7f);
        }
        float tail=Lerp(Max(131,top+9-tip*42),y+127,c.Off);
        float drag=c.Drag;
        land=Lerp(land,mid,tip)*(1-c.Off)*drag;
        jet.Flow(Cold(0,125),Cold(land,tail),c.Open,c.Cut,Zoom*28*(1-.28f*tip),Clamp(c.Lean*260,-26,26)*drag,c.Used*6);
    }

    // Same reference hand as the cone, pulled back to show the whole ice tray.
    float IceGripWidth=>native.rectTransform.rect.width*(.88f*214/312f)*.78f;

    void MakeTray(CrushedIce g,string suffix)
    {
        board=SheetCold("Bag",552,416);
        plate=SheetCold("Plate",448,316);
        powder=Layer<IceGraphic>(root,"Fine ice",1048,1048);
        powder.Ice=g;powder.Powder=true;powder.frost=SpriteFor("coldFrost").texture;
        marks=Layer<IceGraphic>(root,"Cracks and chips",1048,1048);marks.Ice=g;
        film=SheetCold("Film",510,360);
        MakeSupport(root,IceGripWidth*Zoom);
        Nozzle(suffix);
        emptyCup=SheetCold("Empty",344,210,.5f,96/210f);
        falling=Layer<IceGraphic>(root,"Falling ice",1048,1048);
        falling.Ice=g;falling.Pouring=true;
        cup=SheetCold("Bowl"+suffix,344,210,.5f,96/210f);
        if(suffix!="")frostCup=SheetCold("Bowl",344,210,.5f,96/210f);
    }
    internal void Crush(CrushedIce g)
    {
        float t=g.Finish;
        bool tray=t<.27f;
        marks.enabled=powder.enabled=plate.enabled=board.enabled=film.enabled=support.enabled=tray;
        emptyCup.enabled=cup.enabled=spout.enabled=jet.enabled=!tray;
        falling.enabled=!tray&&t<.97f;
        if(frostCup)frostCup.enabled=!tray&&t<1.68f;
        if(tray){
            float dx=g.TrayOffset.x,dy=g.TrayOffset.y+800*Pow(t/.27f,2);
            Place(board,dx,314+dy,0,side);Place(plate,dx,314+dy);Place(film,dx,314+dy);
            marks.rectTransform.anchoredPosition=powder.rectTransform.anchoredPosition=new Vector2(dx,-dy)*Zoom;
            marks.SetVerticesDirty();powder.SetVerticesDirty();
            float width=IceGripWidth;
            NativeGrip(support,true,dx-side*(hands.SupportStump?293:305),341+dy,44,width,true);
            float lift=(1-g.Angle)*(g.Swing>0?26*Clamp01(1-g.Swing/.18f):26);
            float x=dx+g.Hand.x+lift*side,y=314+g.Hand.y-lift*.75f+dy;
            // Use the game's two wrench poses for every hammering tool.
            paw.enabled=!hands.Stump;
            paw.rectTransform.sizeDelta=new Vector2(width,width*630/256f)*Zoom;
            HandTool(false);if(mount)mount.gameObject.SetActive(true);
            paw.rectTransform.pivot=new Vector2(45f/169,1-46f/416);
            Place(paw,x,y,side*Lerp(49-lift*.53f,83,g.Angle),side);
        }else ServeBowl(t);
    }

    void ServeBowl(float t)
    {
        if(mount)mount.gameObject.SetActive(false);
        paw.enabled=true;
        int facing=HoldingSide;
        bool both=hands.Stump&&hands.SupportStump;
        bool open=!both&&((DessertGrip)paw).Hold(host.handSprites[8]);
        if(paw.rectTransform.GetSiblingIndex()!=0)paw.rectTransform.SetAsFirstSibling();
        var pose=new ServingPose(t,facing);
        // Both ends rotate about the same bowl, behind its lower edge.
        float a=pose.Tilt*Deg2Rad;
        Vector2 Under(float x,float y)=>new(pose.X+x*Cos(a)+y*Sin(a),pose.Y+y*Cos(a)-x*Sin(a));
        if(both){
            support.enabled=true;
            void Prop(Image img,bool secondary,int direction){
                var p=Under(direction*65,88);
                NativeGrip(img,secondary,p.x,p.y,40+pose.Tilt*direction,IceGripWidth,true);
            }
            Prop(paw,false,side);Prop(support,true,-side);
        }else if(open){
            var p=Under(facing*39,88);
            float width=IceGripWidth*1.12f;
            paw.rectTransform.sizeDelta=new Vector2(width,width*630/256)*Zoom;
            paw.rectTransform.pivot=new Vector2(68f/256,1-194f/630);
            Place(paw,p.x,p.y,facing*19+pose.Tilt,facing);
        }else{
            var p=Under(facing*66,118);
            NativeGrip(paw,HelperHolds,p.x,p.y,46+pose.Tilt*facing,IceGripWidth*1.12f,true);
        }
        Place(emptyCup,pose.X,pose.Y,pose.Tilt,facing);
        if(falling.enabled){
            falling.Bowl=pose;
            falling.SetVerticesDirty();
        }
        // The pile and the chocolate coating share a silhouette and move together.
        void Heap(Image layer){
            Place(layer,pose.X+pose.Lag,pose.Y,pose.Tilt+pose.Lag*.22f,facing);
            layer.rectTransform.localScale=new Vector3(facing*pose.Width,pose.Height,1);
        }
        Heap(cup);
        if(frostCup){
            Heap(frostCup);
            frostCup.color=new Color(1,1,1,1-pose.Cream);
        }
        float rise=SmoothStep(0,1,InverseLerp(.29f,.69f,t));
        float retract=SmoothStep(0,1,InverseLerp(1.41f,1.88f,t));
        float outlet=SoftServe.Nozzle-208*(1-rise+retract);
        spout.enabled=retract<1;
        Place(spout,0,outlet);
        jet.Flow(Cold(0,outlet-3),Cold(0,pose.Y-80*pose.Height+6),
            InverseLerp(.74f,.93f,t),InverseLerp(1.3f,1.56f,t),Zoom*27,0,t);
    }
}

// Seconds since the ice was finished. The wrist absorbs the weight of the ice
// then gives the bowl a small settling motion. The contents trail the rim.
internal readonly struct ServingPose
{
    internal readonly float X,Y,Tilt,Lag,Width,Height,Cream;
    static float Impulse(float elapsed,float rate,float damping)=>
        elapsed<=0?0:Sin(elapsed*rate)*Exp(-elapsed*damping);
    internal ServingPose(float t,int side)
    {
        float lift=1-SmoothStep(0,1,InverseLerp(.27f,.65f,t));
        float weight=Impulse(t-.58f,18,8);
        float wrist=t-1.34f;
        float rock=SmoothStep(0,1,wrist/.065f)*Impulse(wrist,18,5.5f);
        float turn=SmoothStep(0,1,(wrist-.052f)/.055f)*Impulse(wrist-.052f,18,6.2f);
        float end=1-SmoothStep(0,1,InverseLerp(1.92f,2.13f,t));
        X=side*(50*lift+24*rock*end);
        Y=342+lift*392+11*weight+end*(6*turn-11*rock*rock);
        Tilt=side*(-8*lift+2*weight+6*turn*end);
        Lag=side*end*(Impulse(wrist-.084f,18,5.8f)-rock)*4;
        float ice=SmoothStep(0,1,InverseLerp(.48f,.88f,t));
        Cream=SmoothStep(0,1,InverseLerp(.92f,1.48f,t));
        Width=Sqrt(ice);
        Height=ice*(.66f+.34f*Cream-.025f*weight+.04f*turn*end);
    }
}
