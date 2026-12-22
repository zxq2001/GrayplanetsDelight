using System;
using BepInEx.Configuration;
using Newtonsoft.Json.Linq;

namespace GrayplanetsDelight;

// Snapshot for one minigame. Never persist the host's settings into the client's cfg.
internal sealed class AccidentSettings
{
    internal static AccidentSettings Local,Remote;
    internal static AccidentSettings Current=>Online.Client?Remote:Local;
    internal bool Enabled,Injuries,Cuts,Burns,Blows,Spills,Tears;
    internal float Damage,Bleeding,Sensitivity,MinLoss,MaxLoss;
    internal static AccidentSettings Load(ConfigFile file)
    {
        const string section="CookingAccidents";
        bool Flag(string name,string help)=>file.Bind(section,name,true,help).Value;
        float Number(string name,float value,string help,float min=0,float max=5){
            float n=file.Bind(section,name,value,new ConfigDescription(help,new AcceptableValueRange<float>(min,max))).Value;
            return float.IsNaN(n)?value:n;
        }
        var s=new AccidentSettings{
            Enabled=Flag("Enabled","Enable cooking accidents. The host controls this section. / 启用烹饪事故。联机时本节由房主决定。"),
            Injuries=Flag("EnableInjuries","Apply injury damage. Disabling this keeps animations, cancellations, score penalties and spills. / 启用事故造成的身体伤害。关闭后保留动画、制作取消、评分与减产。"),
            Cuts=Flag("EnableCuts","Enable cutting accidents. / 干肉饼切割事故。"),
            Burns=Flag("EnableBurns","Enable pan and fire burns. Disabling also prevents scalding from spills without disabling spills. / 煎饼、干肉饼及篝火烫伤。关闭也免除翻锅的烫伤，翻锅本身由独立开关控制。"),
            Blows=Flag("EnableBluntInjuries","Enable wrench injuries when making produce juice. / 粗制果汁扳手砸伤事故。"),
            Spills=Flag("EnablePotSpill","Enable pot impacts and spills. / 肉汤与精制果汁撞锅、翻锅。"),
            Tears=Flag("EnableDoughTear","Enable dough tears. / 面团撕裂。"),
            Damage=Number("DamageMultiplier",1,"Scale skin damage, muscle damage and pain. / 皮肤、肌肉和疼痛倍率。"),
            Bleeding=Number("BleedingMultiplier",1,"Scale bleeding from cuts. / 割伤流血倍率。"),
            Sensitivity=Number("AccidentSensitivity",1,"Higher values make accidents more likely. / 事故灵敏度。值越大越容易失误。",.25f,2),
            MinLoss=Number("SpillLossMin",.30f,"Minimum fraction lost when spilling. / 翻锅最小损失比例。",0,1),
            MaxLoss=Number("SpillLossMax",.70f,"Maximum fraction lost when spilling. / 翻锅最大损失比例。",0,1)
        };
        if(s.MinLoss>s.MaxLoss)(s.MinLoss,s.MaxLoss)=(s.MaxLoss,s.MinLoss);
        return s;
    }
    internal bool Allows(Accident a)=>Enabled && (a switch {
        Accident.Cut or Accident.DeepCut=>Cuts,
        Accident.Blow or Accident.HeavyBlow=>Blows,
        Accident.Pancake or Accident.Fire or Accident.Fat=>Burns,
        Accident.Soup or Accident.Juice=>Spills,
        _=>false
    });
    internal bool Injures(Accident a)=>Allows(a) && Injuries && (!KitchenInjury.Spill(a)||Burns);
    internal bool Matches(Accident a,Recipe r)
    {
        if(!Allows(a) || r?.result==null)return false;
        var id=r.result.id;
        if(r.result.isLiquid)return a switch {
            Accident.Soup=>id=="soup",Accident.Juice=>id=="refinedjuice",
            Accident.Blow or Accident.HeavyBlow=>id=="producejuice",_=>false
        };
        return a switch {
            Accident.Cut or Accident.DeepCut or Accident.Fat=>id=="pemmican",
            Accident.Fire=>id=="cookedanimalflesh",Accident.Pancake=>id=="pancake",_=>false
        };
    }
    internal JArray Pack()=>new(Enabled,Injuries,Cuts,Burns,Blows,Spills,Tears,Damage,Bleeding,Sensitivity,MinLoss,MaxLoss);
    internal static AccidentSettings Unpack(JToken token)
    {
        if(token is not JArray j || j.Count!=12)return null;
        for(int i=0;i<j.Count;i++){
            if(i<7){if(j[i].Type!=JTokenType.Boolean)return null;}
            else if(j[i].Type is not (JTokenType.Float or JTokenType.Integer))return null;
        }
        var s=new AccidentSettings{
            Enabled=(bool)j[0],Injuries=(bool)j[1],Cuts=(bool)j[2],Burns=(bool)j[3],
            Blows=(bool)j[4],Spills=(bool)j[5],Tears=(bool)j[6],Damage=(float)j[7],
            Bleeding=(float)j[8],Sensitivity=(float)j[9],MinLoss=(float)j[10],MaxLoss=(float)j[11]
        };
        return s.Damage>=0 && s.Damage<=5 && s.Bleeding>=0 && s.Bleeding<=5 &&
            s.Sensitivity>=.25f && s.Sensitivity<=2 && s.MinLoss>=0 && s.MinLoss<=s.MaxLoss && s.MaxLoss<=1?s:null;
    }
}
