using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace GrayplanetsDelight;

[BepInPlugin(Id, "灰星乐事 · Grayplanet's Delight", PluginVersion)]
[BepInIncompatibility("zxq.cu.foodquality")]
[BepInDependency("net.cucorelib")]
[BepInDependency("CasualtiesMP", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("org.bepinex.plugins.qol_unknown", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Id="zxq.cu.grayplanetsdelight";
    internal const string PluginVersion="2.3.1";
    internal static ManualLogSource Log;
    internal static ConfigEntry<bool> Protect, Infer, Export, DebugMode;
    internal static ConfigEntry<bool> CookingGames,LimbVisuals,LimbPenalties,EatingAnimations;
    internal static ConfigEntry<float> LimbMultiplier;
    internal static RuleBook Rules;
    internal static string Folder;
    internal static Harmony H;
    internal static bool Together;
    static string Resource(string file)
    {
        using var s=typeof(Plugin).Assembly.GetManifestResourceStream(file);
        using var reader=new StreamReader(s);
        return reader.ReadToEnd();
    }
    static JObject Read(string file)
    {
        string path=Path.Combine(Folder,file);
        if (!File.Exists(path)) File.WriteAllText(path,Resource(file));
        return JObject.Parse(File.ReadAllText(path));
    }
    void ImportLegacySettings()
    {
        var old=Path.Combine(Paths.ConfigPath,"zxq.cu.foodquality.cfg");
        if(!File.Exists(Config.ConfigFilePath) && File.Exists(old)){
            File.Copy(old,Config.ConfigFilePath);
            Config.Reload();
        }
        var previous=Path.Combine(Paths.ConfigPath,"FoodQuality");
        if(Directory.Exists(Folder) || !Directory.Exists(previous))return;
        Directory.CreateDirectory(Folder);
        foreach(var file in Directory.GetFiles(previous,"*.json"))
            File.Copy(file,Path.Combine(Folder,Path.GetFileName(file)));
    }
    void Awake()
    {
        Log=Logger;
        Folder=Path.Combine(Paths.ConfigPath,"GrayplanetsDelight");
        ImportLegacySettings();
        L.Init(Config);
        PotBonus.Load(Config);
        EatingAnimations=Config.Bind("Eating","EnableEatingAnimations",true,"Animate eating and drinking on this screen. / 在本机显示进食和饮用动作。");
        AccidentSettings.Local=AccidentSettings.Load(Config);
        CookingGames=Config.Bind("Crafting","CookingMinigames",true,"Enable cooking minigames, including pot recipes, cones and shaved ice. Match this setting across players. / 制作肉汤、煎饼、叶片餐、干肉饼、面包、营养棒、汉堡、烤熟的动物肉块、谷物碗、粗制果汁、精制果汁、锅制水、锅制脂肪、甜筒与冰沙时进入烹饪小游戏。联机双方应保持一致。");
        LimbVisuals=Config.Bind("CookingLimbSystem","EnableLimbVisuals",true,"Show missing limbs. Prostheses use the regular hand sprite. / 使用原版断肢贴图。已装义肢使用正常手型。");
        LimbPenalties=Config.Bind("CookingLimbSystem","EnableLimbPenalties",true,"Adjust controls for missing hands. / 根据缺失的手调整烹饪操作手感。");
        LimbMultiplier=Config.Bind("CookingLimbSystem","LimbPenaltyMultiplier",1f,
            new ConfigDescription("Missing limb penalty scale. 0 disables penalties, 1 is standard. / 断肢操作影响倍率，0 关闭，1 默认。",new AcceptableValueRange<float>(0,2)));
        Protect=Config.Bind("Crafting","ProtectHighQualityDrinks",false,"Keep high-quality drinks separate during automatic filling. Manual pours are unaffected. Host setting. / 保护精品及以上品质的饮品。自动装瓶时分开不同效果，手动倒液不受限制。联机由房主决定。");
        Infer=Config.Bind("Crafting","InferLegacyBlueprints",true,"Infer learned blueprints from zero requirements in older saves. / 旧存档中，基础难度大于零而读档后要求为零的配方按已学蓝图处理。");
        Export=Config.Bind("Crafting","ExportRecipes",false,"Export Recipes.export.json after recipe setup to help configure exclusions. / 配方初始化后导出 Recipes.export.json，供配置黑名单参考。");
        DebugMode=Config.Bind("Diagnostics","LogCrafts",false,"Log crafting and save diagnostics. / 记录食品制作与存档诊断。");
        Directory.CreateDirectory(Folder);
        try {
            JObject balance=Read("Balance.json");
            int previousDraft=balance.Value<int>("draftVersion");
            bool upgraded=RuleBook.UpgradeBalance(balance);
            Rules=new RuleBook(balance,new System.Random());
            Catalog.Load(Read("Foods.json"),balance);
            if(upgraded){
                string path=Path.Combine(Folder,"Balance.json");
                try {
                    string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                    File.WriteAllText(temp,balance.ToString());
                    File.Replace(temp,path,path+".v"+previousDraft+".bak");
                }catch(Exception e){Log.LogWarning("Balance upgrade active in memory only. "+e.Message);}
            }
        } catch(Exception e) {
            Log.LogWarning("Invalid config, using embedded defaults. "+e.Message);
            var b=JObject.Parse(Resource("Balance.json"));
            Rules=new RuleBook(b,new System.Random());
            Catalog.Load(JObject.Parse(Resource("Foods.json")),b);
        }
        H=new Harmony(Id);
        Together=Chainloader.PluginInfos.ContainsKey("CasualtiesMP") && AccessTools.TypeByName("Together.CraftCommit")!=null;
        try {
            H.PatchAll(typeof(Plugin).Assembly);
            CookingPot.Register();
            Desserts.Register();
            if(Chainloader.PluginInfos.ContainsKey("org.bepinex.plugins.qol_unknown")) { Storage.Install(); Cooking.InstallQoL(); PotPlanning.Install(); DessertOrder.QoL(); }
            if (Together) { Craft.Install(); Online.Install(); CookingWire.Install(); KitchenNetwork.Install(); DessertNet.Install(); BiteSync.Install(); }
            Log.LogInfo($"Grayplanet's Delight {PluginVersion} ready. Items={Catalog.Items.Count}, liquids={Catalog.Liquids.Count}, Together={Together}, protection={Protect.Value}, minigames={CookingGames.Value}");
            ready=true;
        } catch(Exception e) {
            Log.LogError("Grayplanet's Delight failed to install. Removing its patches. "+e);
            H.UnpatchSelf();
        }
    }
    bool ready;
    void LateUpdate()
    {
        if(ready){Desserts.Cool(UnityEngine.Time.deltaTime);Freezer.Tick(UnityEngine.Time.deltaTime);}
        if(ready && Together){Online.Tick();Cooking.PollWaiting();}
    }
    internal static HarmonyMethod Hook(Type t,string name,int priority=Priority.Normal) =>
        new HarmonyMethod(AccessTools.Method(t,name) ?? throw new MissingMethodException(t.Name,name)){priority=priority};
    internal static void Trace(string msg){ if(DebugMode.Value) Log.LogInfo(msg); }
}

internal static class Catalog
{
    internal static readonly Dictionary<string,int> Items=new(), Liquids=new();
    internal static readonly Dictionary<string,double[]> Base=new();
    internal static readonly Dictionary<string,float> Sip=new();
    internal static readonly List<JObject> Deny=new();
    static readonly string[] Aliases={"hunger","hydration","decay","taste","energy","temperature","nutrition","digestion"};
    // Direct weight gain affects inherited nutrition but does not expand the roll pool.
    internal static int LiquidBaseMask(string id)
    {
        if(!Liquids.TryGetValue(id,out int mask))return 255;
        return id is "applejuice" or "orangejuice" or "lemonade" or "icetea" or "coffee" or
            "energydrink" or "sportsdrink" or "soda"?mask|64:mask;
    }
    static int Mask(JToken list)
    {
        int mask=0;
        foreach(string id in list.Values<string>()){
            int i=Array.IndexOf(Aliases,id);
            if(i<0)i=Array.IndexOf(RuleBook.Keys,id);
            if(i<0)throw new FormatException("Unknown food group "+id);
            mask|=1<<i;
        }
        return mask;
    }
    internal static void Load(JObject foods,JObject balance)
    {
        Items.Clear();Liquids.Clear();Base.Clear();Sip.Clear();Deny.Clear();
        // Seed only the new entries for existing installations. Explicit opt-outs below win.
        using(var input=typeof(Plugin).Assembly.GetManifestResourceStream("Foods.json"))
        using(var reader=new StreamReader(input)){
            var defaults=JObject.Parse(reader.ReadToEnd());
            foreach(var key in new[]{"items","liquids"})
                foreach(var prop in ((JObject)defaults[key]).Properties().ToList())
                    if(!Desserts.Product(prop.Name) && prop.Name is not (Desserts.Cocoa or Desserts.Snow or Desserts.DarkSnow))prop.Remove();
            Merge(new JObject{["items"]=defaults["items"],["liquids"]=defaults["liquids"]});
        }
        Merge(foods);
        if(balance["liquidOverrides"] is JObject overrides)
            foreach(var prop in overrides.Properties()) if(Liquids.ContainsKey(prop.Name)) Liquids[prop.Name]=Mask(prop.Value["groups"]) & ~4;
        foreach(var file in Directory.GetFiles(Plugin.Folder,"*.food.json").OrderBy(x=>x,StringComparer.Ordinal))
            try{Merge(JObject.Parse(File.ReadAllText(file)));}
            catch(Exception e){Plugin.Log.LogWarning(file+" "+e.Message);}
    }
    static void Merge(JObject root)
    {
        foreach(bool liquid in new[]{false,true}){
            if(!(root[liquid?"liquids":"items"] is JObject map)) continue;
            var dest=liquid?Liquids:Items;
            foreach(var p in map.Properties()){
                var row=p.Value;
                if(row.Type==JTokenType.Null || row.Value<bool?>("enabled")==false){dest.Remove(p.Name);continue;}
                int mask;
                if(row["groups"]!=null) mask=Mask(row["groups"]);
                else {
                    mask=Mask(row["effects"]) | 8 | 32;
                    if((mask&1)!=0) mask|=16|128;
                }
                dest[p.Name]=liquid?mask&~4:mask;
                if(liquid && row["water100"]!=null)
                    Base[p.Name]=new[]{row.Value<double>("hunger100"),row.Value<double>("water100")};
            }
        }
        if(root["sipMl"] is JObject sizes)
            foreach(var p in sizes.Properties()) if(p.Value.Value<float>()>0)Sip[p.Name]=p.Value.Value<float>();
        if(root["recipeBlacklist"] is JArray rules) Deny.AddRange(rules.OfType<JObject>());
    }
    static JObject Ingredient(RecipeItem i)
    {
        var obj=new JObject {["consumed"]=i.destroyItem,["minimum"]=i.minimumCondition,["noMax"]=i.noMaxCondition};
        if(i.specific || !string.IsNullOrEmpty(i.specificId)){
            obj[i.isLiquid?"liquidId":"itemId"]=i.specificId;
            if(i.isLiquid)obj["ml"]=i.minimumCondition;
        } else {
            obj[i.isLiquid?"liquidQuality":"itemQuality"]=i.quality?.id;
            obj["amount"]=i.quality?.amount;
        }
        return obj;
    }
    internal static JObject Describe(Recipe r)
    {
        var a=r.result;
        var result=new JObject{[a.isLiquid?"liquidId":"itemId"]=a.id,["count"]=a.amount,
            [a.isLiquid?"ml":"condition"]=a.resultCondition,["keepContents"]=a.dontDrainResultLiquid};
        return new JObject{["result"]=result,["ingredients"]=new JArray((r.items??new List<RecipeItem>())
            .Select(Ingredient).OrderBy(o=>o.ToString(Formatting.None),StringComparer.Ordinal))};
    }
    static bool Match(JObject actual,JObject filter)
    {
        if(actual==null || filter==null)return false;
        foreach(var p in filter.Properties()){
            JToken v=actual[p.Name];
            if(v==null)return false;
            if(v.Type==JTokenType.Float || v.Type==JTokenType.Integer){
                if((p.Value.Type!=JTokenType.Float && p.Value.Type!=JTokenType.Integer) ||
                   Math.Abs(v.Value<double>()-p.Value.Value<double>())>0.0001)return false;
            }else if(!JToken.DeepEquals(v,p.Value))return false;
        }
        return true;
    }
    static bool MatchList(JArray actual,JArray filter)
    {
        if(filter==null || filter.Count!=actual.Count)return false;
        // Bipartite matching also handles duplicate ingredients and partial filters.
        int[] used=Enumerable.Repeat(-1,actual.Count).ToArray();
        bool Find(int k,bool[] seen){
            for(int i=0;i<actual.Count;i++){
                if(seen[i] || !Match(actual[i] as JObject,filter[k] as JObject))continue;
                seen[i]=true;
                if(used[i]<0 || Find(used[i],seen)){used[i]=k;return true;}
            }
            return false;
        }
        for(int i=0;i<used.Length;i++) if(!Find(i,new bool[used.Length]))return false;
        return true;
    }
    internal static bool Blocked(JObject desc) => Deny.Any(d=>Match(desc["result"] as JObject,d["result"] as JObject)
        && MatchList((JArray)desc["ingredients"],d["ingredients"] as JArray));
}
