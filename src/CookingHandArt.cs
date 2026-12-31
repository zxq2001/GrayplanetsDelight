using UnityEngine;
using UnityEngine.UI;

namespace GrayplanetsDelight;

internal sealed partial class KitchenView
{
    readonly CookingHands hands;
    readonly MinigameBase host;
    // The native stump begins ~76 rows below the top of the original 256x630 canvas.
    static readonly Vector2 StumpPivot=new(80f/256,1-94f/630);
    RectTransform mount;
    Sprite GripSprite(bool stump)
    {
        var sprites=host.handSprites;
        if(stump)return sprites[10];
        // A healthy helper may be working alone while the hidden native image shows a stump.
        if(native.sprite==sprites[0] || native.sprite==sprites[1] || native.sprite==sprites[2])
            return native.sprite;
        return sprites[host.handClicking?2:0];
    }

    // Use the metal in the live tool pose, without the fingers painted into it.
    // The striking end keeps the same pivot as the unmodified hand.
    void HandTool(bool blade)
    {
        if(!hands.Stump){
            paw.sprite=host.handSprites[blade?13:host.handClicking?9:8];
            return;
        }
        paw.enabled=false;
        if(mount)return;
        var parent=paw.rectTransform;
        var group=new GameObject("MountedTool",typeof(RectTransform));
        group.layer=root.gameObject.layer;
        mount=(RectTransform)group.transform;
        mount.SetParent(parent,false);
        mount.sizeDelta=new Vector2(256,630);
        mount.localScale=Vector3.one*(parent.sizeDelta.x/256);
        float x=blade?90:68, y=blade?314:121;
        var end=Layer<Image>(mount,"ArmEnd",256,630,x-128,315-y-38);
        end.sprite=host.handSprites[10];
        end.rectTransform.pivot=StumpPivot;
        var texture=host.handSprites[blade?13:8].texture;
        var edges=blade?null:DessertGrip.HandleShape(texture);
        if(edges!=null){
            var inlay=Layer<WrenchInlay>(mount,"Occluded metal",256,630);
            inlay.Pixels=edges.Missing;
            var wrench=Layer<MountedWrench>(mount,"ToolHead",256,630);
            wrench.Edges=edges.Rows;
            wrench.texture=texture;
        }else{
            var head=Layer<RawImage>(mount,"ToolHead",256,y,0,315-y*.5f);
            head.texture=texture;
            head.uvRect=new Rect(0,1-y/630,1,y/630);
        }
        void Strip(float dx,float dy,float w,float h,float gray,float tilt){
            var band=Layer<Image>(mount,"Binding",w,h,x-128+dx,315-y-dy);
            band.color=new Color(gray,gray,gray);
            band.rectTransform.localRotation=Quaternion.Euler(0,0,tilt);
        }
        if(!blade){
            // Keep the tool attached if another mod changes the hand atlas.
            if(edges==null)Strip(0,39,32,82,.34f,0);
            Layer<WrenchDressing>(mount,"Binding",256,630);
        }else{
            Strip(0,33,30,76,.8f,0);
            Strip(0,33,24,76,.2f,0);
            Strip(2,36,66,9,.71f,9);
            Strip(4,49,69,10,.52f,-6);
            Strip(7,62,72,8,.76f,8);
        }
    }
}
