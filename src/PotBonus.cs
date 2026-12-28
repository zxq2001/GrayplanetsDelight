using System;
using BepInEx.Configuration;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrayplanetsDelight;

internal sealed class PotBonus
{
    internal static PotBonus Local,Remote;
    internal static PotBonus Current=>Online.Client?Remote:Local;
    internal bool Enabled,Protect;
    internal float Radius;
    internal double Positive,Second,Third,Fourth;

    internal static void Load(ConfigFile config)
    {
        const string section="CookingPot";
        float Number(string key,float value,float max,string help){
            float n=config.Bind(section,key,value,new ConfigDescription(help,new AcceptableValueRange<float>(0,max))).Value;
            return float.IsNaN(n)?value:n;
        }
        Local=new PotBonus{
            Enabled=config.Bind(section,"EnablePotBonus",true,"Enable pot bonuses. Host setting. / 启用锅具加成，联机由房主决定。").Value,
            Positive=Number("PotPositiveBonus",5,100,"Extra positive chance in percentage points. / 正面概率增加的百分点。")/100d,
            Second=Number("PotTier2Bonus",2,100,"Shift positive I to II, in points. / 正面Ⅰ转至Ⅱ的百分点。")/100d,
            Third=Number("PotTier3Bonus",4,100,"Shift positive I to III, in points. / 正面Ⅰ转至Ⅲ的百分点。")/100d,
            Fourth=Number("PotTier4Bonus",.5f,100,"Shift III to IV at scores 95+, in points. / 95 分起从正面Ⅲ转至Ⅳ的百分点。")/100d,
            Radius=Number("PotDetectionRadius",10,10,"Ground radius, limited by pickup reach. / 地面锅具判定范围，受原版拾取距离限制。")
        };
    }
    internal JArray Pack()=>new(Enabled,Radius,Positive,Second,Third,Fourth,Plugin.Protect.Value);
    internal static PotBonus Unpack(JToken token)
    {
        if(token is not JArray a || a.Count!=7 || a[0].Type!=JTokenType.Boolean || a[6].Type!=JTokenType.Boolean)return null;
        for(int i=1;i<6;i++){
            if(a[i].Type is not (JTokenType.Float or JTokenType.Integer))return null;
            if(!((double)a[i]>=0 && (double)a[i]<=(i==1?10:1)))return null;
        }
        return new PotBonus{Enabled=(bool)a[0],Radius=(float)a[1],Positive=(double)a[2],
            Second=(double)a[3],Third=(double)a[4],Fourth=(double)a[5],Protect=(bool)a[6]};
    }

    internal static bool Eligible(RecipeResult r)=>r.isLiquid?r.id is "soup" or "refinedjuice":r.id is "pancake" or "pemmican";
    internal bool Nearby(Body body)
    {
        if(!Enabled || !body)return false;
        foreach(var it in body.GetAllItemsThorough())if(it && it.id==CookingPot.Id)return true;
        if(Radius<=0)return false;
        var pos=body.transform.position;
        foreach(var hit in Physics2D.OverlapCircleAll(pos,Radius,LayerMask.GetMask("Item"))){
            if(!hit || hit.transform.parent || !hit.TryGetComponent<Item>(out var it) || it.id!=CookingPot.Id)continue;
            if((it.transform.position-pos).sqrMagnitude<=Radius*Radius && body.DoPickupCheck(it,true))return true;
        }
        return false;
    }
    internal static PotBonus ForCraft(RecipeResult r,Body body,CraftIngredients inputs,Cooking.Ticket ticket)
    {
        if(!Local.Enabled)return null;
        if(inputs?.Pot!=null && inputs.Pot.Target)return Local;
        return ticket!=null && ticket.Body==body && ticket.Recipe.result==r && ticket.Kind==Accident.None &&
            Eligible(r) && Local.Nearby(body)?Local:null;
    }
}

internal sealed partial class ZzzCookingMinigame
{
    float nextPotCheck;
    void UpdatePot()
    {
        if(!PotBonus.Eligible(recipe.result))return;
        if(accident==Accident.None && Time.unscaledTime<nextPotCheck)return;
        nextPotCheck=Time.unscaledTime+.4f;
        bool active=accident==Accident.None && PotBonus.Current?.Nearby(owner)==true;
        if(Stirring)path.PotAssisted=active;
        view.ShowPot(active);
    }
}

internal sealed partial class KitchenView
{
    GameObject potBadge;
    internal void ShowPot(bool show)
    {
        if(show && !potBadge){
            var panel=Layer<Image>(root,"PotBonus",228,52,379,419);
            panel.color=new Color(0,0,0,.77f);
            potBadge=panel.gameObject;
            var icon=Layer<Image>(panel.transform,"Pot",62,38,-74,0);
            icon.sprite=CookingPot.Icon;icon.preserveAspect=true;
            var label=Layer<TextMeshProUGUI>(panel.transform,"Bonus",140,44,33,0);
            label.font=host.guideText.font;
            label.alignment=TextAlignmentOptions.Center;
            label.enableAutoSizing=true;label.fontSizeMin=17;label.fontSizeMax=30;
            label.color=new Color32(145,222,170,255);
            label.text=L.T("pot.bonus");
        }
        if(potBadge)potBadge.SetActive(show);
    }
}
