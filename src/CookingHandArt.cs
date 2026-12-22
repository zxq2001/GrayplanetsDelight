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

    // Blade and wrench include a painted hand. On a missing hand, sample only the
    // metal head from the game's texture, keeping the original pivot and hit point.
    // No readback, duplicate textures or game assets in the plugin package.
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
        var head=Layer<RawImage>(mount,"ToolHead",256,y,0,315-y*.5f);
        head.texture=host.handSprites[blade?13:8].texture;
        head.uvRect=new Rect(0,1-y/630,1,y/630);
        void Strip(float dx,float dy,float w,float h,float gray,float tilt){
            var band=Layer<Image>(mount,"Binding",w,h,x-128+dx,315-y-dy);
            band.color=new Color(gray,gray,gray);
            band.rectTransform.localRotation=Quaternion.Euler(0,0,tilt);
        }
        Strip(0,33,30,76,.8f,0);
        Strip(0,33,24,76,.2f,0);
        Strip(2,36,66,9,.71f,9);
        Strip(4,49,69,10,.52f,-6);
        Strip(7,62,72,8,.76f,8);
    }
}
