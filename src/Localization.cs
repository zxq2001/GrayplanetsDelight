using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace GrayplanetsDelight;

// Translation IDs and presentation choices stay local. No translated text enters a save or ticket.
internal static class L
{
    static readonly Dictionary<string,string> english=new(),chinese=new(),defaults=new();
    static readonly Regex slot=new(@"\{[0-9]\}");
    static readonly Regex code=new(@"^[a-zA-Z0-9]+(?:[-_][a-zA-Z0-9]+)*$");
    static Dictionary<string,string> active;
    static ConfigEntry<string> language;
    static string previous,previousChoice;
    static Language loaded;
    static bool isChinese;

    internal static void Init(ConfigFile config)
    {
        language=config.Bind("Localization","Language","Auto",
            "Auto follows the game. Alternatively enter EN, zh-CN or a language pack code. / Auto 跟随游戏，也可指定 EN、zh-CN 或其他语言包代码。");
        foreach(var pair in new[]{("EN",english),("zh-CN",chinese)}){
            using var file=typeof(L).Assembly.GetManifestResourceStream("Locales."+pair.Item1+".json");
            using var reader=new StreamReader(file);
            foreach(var prop in ((JObject)JObject.Parse(reader.ReadToEnd())["other"]).Properties())
                pair.Item2[prop.Name.Substring(4)]=(string)prop.Value;
        }
        // An existing Balance.json may contain user-edited labels. Compare with the
        // shipped balance, independent of future changes to the Chinese translation.
        using var data=typeof(L).Assembly.GetManifestResourceStream("Balance.json");
        using var input=new StreamReader(data);
        var balance=JObject.Parse(input.ReadToEnd());
        int n=0;
        foreach(var grade in balance["gradesByLowerBound"].ToObject<SortedDictionary<int,string>>().Values)
            defaults["grade."+n++]=grade;
        foreach(var id in RuleBook.Keys)
            foreach(var sign in new[]{"positive","negative"})
                defaults["trait."+id+"."+sign]=(string)balance["groups"][id][sign+"Label"];
    }

    static string Slots(string value)=>string.Concat(slot.Matches(value).Cast<Match>().Select(m=>m.Value).OrderBy(x=>x));
    static bool Valid(string text,string model)=>!string.IsNullOrWhiteSpace(text) && text.Length<=512 &&
        !text.Contains("<") && !slot.Replace(text,"").Any(c=>c=='{' || c=='}') && Slots(text)==Slots(model);

    // Read scoped overlays independently as well: CUCoreLib only merges the active
    // game language. A manual override must not change any other mod's locale.
    static void Overlay(string name,bool embedded=false)
    {
        string dir=Path.Combine(Paths.ConfigPath,"CUCoreLib","Locales");
        string file=Path.Combine(dir,name+"-"+Plugin.Id+".json");
        try{
            string json;
            if(embedded){
                file=typeof(L).Assembly.GetManifestResourceNames().FirstOrDefault(x=>
                    string.Equals(x,"Locales."+name+".json",StringComparison.OrdinalIgnoreCase));
                if(file==null)return;
                using var stream=typeof(L).Assembly.GetManifestResourceStream(file);
                using var reader=new StreamReader(stream);
                json=reader.ReadToEnd();
            }else{
                if(!File.Exists(file))return;
                json=File.ReadAllText(file);
            }
            var options=new JsonLoadSettings{DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error};
            var data=JObject.Parse(json,options);
            if(data["other"] is not JObject entries)throw new InvalidDataException("Missing other section");
            foreach(var prop in entries.Properties()){
                if(!prop.Name.StartsWith("gpd.",StringComparison.Ordinal))continue;
                string key=prop.Name.Substring(4);
                if(!english.TryGetValue(key,out var model))continue;
                if(prop.Value.Type==JTokenType.String && Valid((string)prop.Value,model))active[key]=(string)prop.Value;
                else{
                    active[key]=model;
                    Plugin.Log.LogWarning("Invalid translation in "+file+" for "+key);
                }
            }
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException){
            Plugin.Log.LogWarning("Skipped locale "+file+": "+ex.Message);
        }
    }

    // Community packs can use arbitrary filenames. Only sample vanilla menu
    // keys on a locale change, so the mod's own translations cannot sway the result.
    static bool ChineseMenus(Language lang)
    {
        if(lang?.other==null)return false;
        bool Has(string key,string a,string b)=>lang.other.TryGetValue(key,out var s) &&
            s!=null && (s.Contains(a) || s.Contains(b));
        int hits=0;
        if(Has("tablanguage","语言","語言"))hits++;
        if(Has("tabgame","游戏","遊戲"))hits++;
        if(Has("savecontinue","继续","繼續"))hits++;
        if(Has("back","返回","上一步"))hits++;
        if(Has("inventory","背包","物品"))hits++;
        if(Has("quit","退出","離開"))hits++;
        if(Has("startrun","冒险","冒險"))hits++;
        if(Has("runsettings","设置","遊戲"))hits++;
        if(hits>=3)return true;
        string title=lang.name??"";
        return hits>0 && (title.Contains("中文") || title.Contains("汉化") || title.Contains("漢化") ||
            title.IndexOf("Chinese",StringComparison.OrdinalIgnoreCase)>=0);
    }

    static void Ensure()
    {
        string choice=language.Value;
        bool auto=string.Equals(choice,"Auto",StringComparison.OrdinalIgnoreCase);
        string name=auto?Locale.currentLangName:choice;
        if(active!=null && previous==name && previousChoice==choice && loaded==Locale.currentLang)return;
        previousChoice=choice;
        previous=name;
        loaded=Locale.currentLang;
        if(string.IsNullOrEmpty(name) || name.Length>64 || !code.IsMatch(name))name="EN";
        string normalized=name.Replace('_','-');
        string parent=normalized.Split('-')[0];
        bool chineseCode=parent.Equals("zh",StringComparison.OrdinalIgnoreCase);
        bool inferred=auto && !chineseCode && ChineseMenus(loaded);
        isChinese=chineseCode || inferred;
        // EN may be the fallback for an invalid filename, or the prefix of a
        // renamed pack. Do not reapply English over the detected Chinese base.
        bool useParent=parent!=name && !(inferred && parent.Equals("EN",StringComparison.OrdinalIgnoreCase));
        bool englishCode=name.Equals("EN",StringComparison.OrdinalIgnoreCase);
        active=new Dictionary<string,string>(english);
        if(isChinese)foreach(var pair in chinese)active[pair.Key]=pair.Value;
        if(useParent)Overlay(parent,true);
        if(!englishCode && !name.Equals("zh-CN",StringComparison.OrdinalIgnoreCase))
            Overlay(name,true);
        if(inferred){
            // Keep overrides for the selected pack ahead of generic Chinese.
            Overlay("zh");
            Overlay("zh-CN");
        }
        if(auto && loaded?.other!=null){
            foreach(var pair in english){
                if(!loaded.other.TryGetValue("gpd."+pair.Key,out var text) || text==pair.Value)continue;
                if(Valid(text,pair.Value))active[pair.Key]=text;
            }
        }
        if(useParent)Overlay(parent);
        if(chineseCode && !name.Equals("zh-CN",StringComparison.OrdinalIgnoreCase))Overlay("zh-CN");
        if(!inferred || !englishCode)Overlay(name);
        CookingPot.RefreshLabel();
        Desserts.RefreshLabels();
    }
    internal static string T(string key){
        if(string.IsNullOrEmpty(key))return "";
        Ensure();
        return active.TryGetValue(key,out var value)?value:"…";
    }
    internal static string Label(string key,string custom)=>
        !string.IsNullOrWhiteSpace(custom) && defaults.TryGetValue(key,out var original) && custom!=original?custom:T(key);
    internal static string F(string key,params object[] args)=>
        string.Format(CultureInfo.InvariantCulture,T(key),args);
    internal static string Tier(int n){
        Ensure();
        char glyph="ⅠⅡⅢⅣ"[n-1];
        var label=GlobalDark.main?GlobalDark.main.tooltipDescObj:null;
        if(isChinese && (!label || !label.font || label.font.HasCharacter(glyph,true)))return glyph.ToString();
        return n==4?"IV":new string('I',n);
    }
    internal static string Attack()=>KeyBinds.GetBind("attack") switch {
        KeyCode.None or KeyCode.Mouse0=>T("input.left"),
        KeyCode.Mouse1=>T("input.right"),KeyCode.Mouse2=>T("input.middle"),
        KeyCode.Space=>T("input.space"),_=>KeyBinds.GetBindName("attack")
    };
}
