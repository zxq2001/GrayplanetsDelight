using System;
using HarmonyLib;
using UnityEngine;

namespace GrayplanetsDelight;

// A real use callback owns one snapshot, even when a food both feeds and
// hydrates, or a container calls several liquid effects. Never replay use.
[HarmonyPatch]
internal sealed class Meal
{
    [ThreadStatic] internal static Meal Current;
    internal Body Owner;
    internal Item Source;
    internal string Id;
    internal Sprite BeforeSprite,AfterSprite,Mask;
    internal Material Material;
    internal Color Tint,LiquidColor;
    internal int Layer;
    internal float RestAngle,FromFill,ToFill;
    internal bool Drink;
    internal string SoundId,RemoteSound;
    WaterContainerItem water;
    float before;
    bool tasted,rejected,relay;
    AudioSource playback;
    PlayedSound cleanup;

    internal static bool Enabled=>Plugin.EatingAnimations?.Value==true;
    internal static Meal Before(Body owner,Item item,bool relay)
    {
        try{
            if(!owner || !item || !owner.isActiveAndEnabled || item.Stats.category is "medical" or "drug" ||
               (!Enabled && !Plugin.Together) || (relay && Plugin.Together && !BiteSync.SelfUse(owner)))return null;
            if(!item.TryGetComponent<SpriteRenderer>(out var art) || !art.sprite)return null;
            // This includes vanilla food without quality data and custom edible items.
            return new Meal{
                Owner=owner,Source=item,Id=item.id,BeforeSprite=art.sprite,Material=art.sharedMaterial,
                Layer=art.gameObject.layer,Tint=art.color,RestAngle=item.Stats.slotRotation,
                before=item.condition,relay=relay
            };
        }catch(Exception e){Plugin.Trace("Meal snapshot skipped: "+e.Message);return null;}
    }

    internal void Taste(Body owner,bool refused)
    {
        if(Owner!=owner)return;
        tasted=true;rejected|=refused;
    }

    internal void Sip(Body owner,WaterContainerItem container,string sound)
    {
        if(owner!=Owner || container.gameObject!=Source.gameObject)return;
        if(sound=="pills"){rejected=true;return;}
        water=container;
        before=water.CurrentTotal;
        Drink=true;
        Mask=Desserts.IsBowl(Id)&&DessertIcons.Pure(water)?null:water.fillSprite;
        if(Mask || Desserts.IsBowl(Id)){
            LiquidColor=water.AverageColor();
            FromFill=Mathf.Clamp01(before/Mathf.Max(1,water.Capacity));
        }
    }

    internal static void Finish(Body owner,Item item)
    {
        try{
            var meal=Current;
            if(meal==null || meal.rejected || !(meal.Drink?meal.before>0 && (!meal.water || meal.water.CurrentTotal<meal.before):
                meal.tasted && meal.before>0 && (!item || item.condition<meal.before || meal.Id=="exposedcore"))){
                BitePose.UsedTool(owner,item);
                return;
            }
            if(meal.water)meal.ToFill=Mathf.Clamp01(meal.water.CurrentTotal/Mathf.Max(1,meal.water.Capacity));
            // Vanilla destroys an exposed core directly without changing its condition.
            if(item && meal.Id!="exposedcore" && (item.condition>0 || !item.Stats.destroyAtZeroCondition))
                meal.AfterSprite=item.GetComponent<SpriteRenderer>().sprite;
            if(Plugin.Together && !meal.relay)BiteSync.HostUse(meal);
            if(Enabled && BitePose.Play(meal)){
                Current=null; // The pose now owns any delayed sound.
                if(!meal.AfterSprite && item)BiteParticles.Consumed(item);
            }
        }catch(Exception e){Plugin.Log.LogWarning("Meal display skipped: "+e.Message);}
    }

    // Pause only the source the game just created. Preserve the original pitch,
    // mixer and spatial settings, without drawing another random number.
    [HarmonyPatch(typeof(Sound),nameof(Sound.Play),typeof(string),typeof(Vector2),typeof(bool),typeof(bool),
        typeof(Transform),typeof(float),typeof(float),typeof(bool),typeof(bool)),HarmonyPostfix]
    static void SoundPlayed(string __0,AudioSource __result)
    {
        var m=Current;
        if(m==null || m.rejected || m.SoundId!=null)return;
        if(__0 is not ("eatFlesh" or "eatCrunch" or "drink") &&
           !(__0=="glass" && m.Id is "frigiantfruit" or "exposedcore"))return;
        m.SoundId=__0;
        if(!Enabled || !__result || !__result.TryGetComponent(out PlayedSound cleaner) || !cleaner.enabled)return;
        m.playback=__result;m.cleanup=cleaner;
        cleaner.enabled=false;
        __result.Pause();
    }

    internal void ReleaseSound(bool cancel=false)
    {
        if(RemoteSound!=null && !cancel && Owner){
            Sound.Play(RemoteSound,Owner.transform.position,false,false);
            RemoteSound=null;
        }
        if(!playback)return;
        var source=playback;playback=null;
        if(cleanup)cleanup.enabled=true;
        if(cancel)source.Stop();
        else{
            if(Owner && !source.transform.parent)source.transform.position=Owner.transform.position;
            source.UnPause();
        }
    }
}
