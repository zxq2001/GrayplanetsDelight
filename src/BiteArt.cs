using System.Collections.Generic;
using UnityEngine;

namespace GrayplanetsDelight;

// Never put a visual under an InventorySlot. Vanilla determines occupancy by
// child count, including objects with no Item component.
internal sealed partial class BitePose
{
    readonly SpriteRenderer[] originals=new SpriteRenderer[3],images=new SpriteRenderer[3];
    readonly List<SpriteRenderer> hidden=new(),parts=new(),overlays=new();
    readonly List<Renderer> heldArt=new(),masked=new();
    SpriteRenderer food,fill;
    Material fillMaterial;
    int overlayCount;

    SpriteRenderer NewImage(string label)
    {
        var image=new GameObject("Bite."+label).AddComponent<SpriteRenderer>();
        image.enabled=false;
        image.transform.SetParent(transform,false);
        return image;
    }

    void Mirror(SpriteRenderer copy,SpriteRenderer source)
    {
        copy.gameObject.layer=source.gameObject.layer;
        copy.sharedMaterial=source.sharedMaterial;
        copy.sprite=source.sprite;
        copy.color=source.color;
        copy.flipX=source.flipX;copy.flipY=source.flipY;
        copy.sortingLayerID=source.sortingLayerID;
        copy.sortingOrder=source.sortingOrder;
        source.forceRenderingOff=true;
        hidden.Add(source);
        copy.enabled=true;
    }

    void Hide(Item item)
    {
        if(!item)return;
        item.GetComponentsInChildren(true,heldArt);
        foreach(var r in heldArt){
            if(!r || r.forceRenderingOff)continue;
            // Hide the item's artwork, including nested liquid fills. Leave
            // real light sources, particle systems, scripts and physics alone.
            if(r is not SpriteRenderer && r is not MeshRenderer)continue;
            r.forceRenderingOff=true;
            masked.Add(r);
        }
    }

    void ShowArm()
    {
        Hide(carried);
        if(meal.Source!=carried && meal.Source && meal.Source.GetComponentInParent<Body>()==body)Hide(meal.Source);
        for(int i=0;i<3;i++){
            var src=originals[i];
            if(!images[i])images[i]=NewImage(src.name);
            Mirror(images[i],src);
            src.GetComponentsInChildren(false,parts);
            foreach(var layer in parts){
                if(layer==src || !layer.enabled || layer.forceRenderingOff ||
                   layer.GetComponentInParent<InventorySlot>())continue;
                if(overlayCount==overlays.Count)overlays.Add(NewImage("Overlay"));
                var copy=overlays[overlayCount++];
                copy.transform.SetParent(images[i].transform,false);
                copy.transform.localPosition=src.transform.InverseTransformPoint(layer.transform.position);
                copy.transform.localRotation=Quaternion.Inverse(src.transform.rotation)*layer.transform.rotation;
                var scale=src.transform.lossyScale;
                var world=layer.transform.lossyScale;
                copy.transform.localScale=new Vector3(world.x/scale.x,world.y/scale.y,1);
                Mirror(copy,layer);
            }
        }
        if(!food)food=NewImage("Food");
        food.gameObject.layer=meal.Layer;
        food.sharedMaterial=meal.Material;
        food.color=meal.Tint;
        food.sortingLayerID=originals[2].sortingLayerID;
        // The rear slot normally draws in front of its paw. At the mouth
        // that hides the entire grip, so put the paw over the near edge.
        food.sortingOrder=Mathf.Min(body.slots[slot].spriteSortOrder,originals[2].sortingOrder-1);
        if(!meal.Mask)return;
        if(!fillMaterial)fillMaterial=new Material(Resources.Load<Material>("Special/LiquidFillMaterial"));
        if(!fill){
            fill=NewImage("Liquid");
            fill.transform.SetParent(food.transform,false);
        }
        fill.gameObject.layer=food.gameObject.layer;
        fill.sortingLayerID=food.sortingLayerID;
        fill.sortingOrder=food.sortingOrder-1;
        fill.sharedMaterial=fillMaterial;
        fill.color=meal.LiquidColor;
        fill.sprite=meal.Mask;
    }

    void ShowFood(float raise,float angle,Vector2 support,float pour)
    {
        food.sprite=contact?meal.AfterSprite:meal.BeforeSprite;
        food.enabled=food.sprite;
        food.transform.localPosition=images[2].transform.localPosition+(Vector3)(support*raise);
        food.transform.localRotation=Rotate(angle);
        if(fill && meal.Mask){
            float amount=Mathf.Lerp(meal.FromFill,meal.ToFill,pour);
            fill.enabled=food.enabled && amount>0;
            fillMaterial.SetFloat("_FillAmount",DessertIcons.Fill(meal.Id,amount));
        }
    }

    void Restore()
    {
        foreach(var r in hidden)if(r)r.forceRenderingOff=false;
        foreach(var r in masked)if(r)r.forceRenderingOff=false;
        hidden.Clear();masked.Clear();parts.Clear();heldArt.Clear();
        for(int i=0;i<overlayCount;i++)if(overlays[i])overlays[i].enabled=false;
        overlayCount=0;
        foreach(var r in images)if(r)r.enabled=false;
        if(food)food.enabled=false;
        if(fill)fill.enabled=false;
    }

    void OnDestroy()
    {
        if(fillMaterial)Destroy(fillMaterial);
        if(food)Destroy(food.gameObject);
        foreach(var image in images)if(image)Destroy(image.gameObject);
    }
}
