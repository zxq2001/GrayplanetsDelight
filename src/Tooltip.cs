using System;
using System.Linq;
using System.Text;
using HarmonyLib;

namespace GrayplanetsDelight;

[HarmonyPatch(typeof(PlayerCamera),"ItemHoverDescription")]
internal static class Tooltip
{
    static readonly string[] Colors={"C0392B","E67E22","B79562","E0E0E0","69D67E","55AAFF","C084FC","FFD54F"};
    static string Grade(Batch b)
    {
        int rank=Plugin.Rules.Rank(b);
        string title=rank==7?L.T("grade.7"):L.Label("grade."+rank,Plugin.Rules.Name(b.score));
        return $"<color=#{Colors[rank]}>{title}</color>";
    }
    // Keep effect names and values together. Use the same width as the native tooltip.
    static readonly System.Collections.Generic.Dictionary<string,float> widths=new();
    static TMPro.TMP_FontAsset measuredFont;
    static float measuredSize;
    static float Width(TMPro.TextMeshProUGUI label,string entry)
    {
        if(measuredFont!=label.font || measuredSize!=label.fontSize || widths.Count>256){
            widths.Clear();measuredFont=label.font;measuredSize=label.fontSize;
        }
        if(!widths.TryGetValue(entry,out var width))widths[entry]=width=label.GetPreferredValues(entry).x;
        return width;
    }
    static void Append(StringBuilder output,string entry,ref float used,ref int count)
    {
        var label=GlobalDark.main?GlobalDark.main.tooltipDescObj:null;
        float available=label && label.font?label.rectTransform.rect.width-label.margin.x-label.margin.z:0;
        float width=available>0?Width(label,entry):0;
        float gap=label?label.fontSize:0;
        if(count==0 || count==3 || available<=0 || used+gap+width>available){
            output.Append('\n');used=0;count=0;
        }else{output.Append('　');used+=gap;}
        output.Append(entry);
        used+=width;count++;
    }
    static string F(double x)=>Math.Round(x,2,MidpointRounding.AwayFromZero).ToString("0.##");
    static string Signed(double x)=>x==0?"0":(x<0?"−":"+")+(Math.Abs(x)<.01?"<0.01":F(Math.Abs(x)));
    static string Entry(int i,double v,int tier=0,double? recovery=null,bool flat=false,bool brief=false)
    {
        var g=Plugin.Rules.Groups[i];
        string id=RuleBook.Keys[i];
        string stat=L.T("stat."+id);
        string label=tier==0?"":L.F("tooltip.tier",L.Label("trait."+id+(tier>0?".positive":".negative"),
            tier>0?g.positiveLabel:g.negativeLabel),L.Tier(Math.Abs(tier)));
        string color=tier==4?"FFD54F":RuleBook.Bad(i,v)?"FF9980":"91DEAA";
        if(brief)return $"<color=#{color}>{label}</color>";
        string unit=flat?"":i==0||i==1||i==2||i==6?"%":i==5?"°C":"";
        string value=Signed(v)+unit;
        if(i==6 && v>0){
            var body=PlayerCamera.main?PlayerCamera.main.body:null;
            string actual=body?Signed(Eating.WeightPercent(v,body.weightOffset))+unit:"";
            value=L.F("tooltip.balanced",actual,F(v)).Trim();
            if(flat)value=value.Replace("%","");
        }
        if(recovery.HasValue)value=F(recovery.Value)+" ("+value+")";
        string effect=tier==0?L.F("tooltip.stat",stat,value):L.F("tooltip.entry",label,stat,value);
        return $"<color=#{color}>{effect}</color>";
    }
    static string Preview(WaterContainerItem w,Payload p,float size)
    {
        var rules=Plugin.Rules;
        float total=w.CurrentTotal;
        if(total<=0)return null;
        double ml=Math.Min(total,size);
        var changes=new double[8];
        double fixedWeight=0;
        double[] basis=new double[2], extra=new double[2];
        bool[] known={true,true};
        double[] flat=new double[8];
        bool massBase=false;
        bool[] hasFlat=new bool[8];
        foreach(var row in w.stack){
            string id=row.liquidId;
            p.drinks.TryGetValue(id,out var b);
            double ratio=row.amount/(double)total;
            for(int i=0;i<2;i++){
                if(!Catalog.Base.TryGetValue(id,out var amounts)){known[i]=false;continue;}
                double baseValue=amounts[i]*ratio*ml/100;
                basis[i]+=baseValue;
                extra[i]+=baseValue*(b?.v[i]??0)/100;
            }
            if(b==null)continue;
            int mask=Catalog.LiquidBaseMask(id);
            if((mask&64)!=0)massBase=true;
            foreach(int index in new[]{0,1,6})
                if((mask&(1<<index))==0 && b.v[index]!=0){
                    hasFlat[index]=true;
                    flat[index]+=rules.Flat(index,b.v[index])*ratio*ml/rules.Serving;
                }
            // Different liquids retain separate effects. A fixed penalty cannot
            // cancel a weight-dependent benefit before the eater is known.
            for(int i=0;i<8;i++){
                if(i==6 && b.v[i]<0)fixedWeight+=b.v[i]*ratio;
                else changes[i]+=b.v[i]*ratio;
            }
        }
        for(int i=0;i<2;i++)if(known[i] && basis[i]>0){
            extra[i]+=flat[i];
            changes[i]=extra[i]*100/basis[i];
        }
        if(changes[6]==0){changes[6]=fixedWeight;fixedWeight=0;}
        for(int i=0;i<2;i++)
            if(hasFlat[i] && known[i] && basis[i]==0)changes[i]=rules.Flat(i,flat[i]*rules.Serving/ml,true);
        if(hasFlat[6] && !massBase){
            changes[6]=rules.Flat(6,flat[6]*rules.Serving/ml,true);
            fixedWeight=0;
        }
        var order=rules.Order(changes);
        var net=(double[])changes.Clone();
        net[6]+=fixedWeight;
        var rating=rules.Rate(net);
        var preview=new StringBuilder(Grade(rating));
        float used=0;int count=0;
        for(int n=0;n<order.Length;n++){
            int i=order[n];
            double value=RuleBook.Fixed.Contains(i)?changes[i]*ml/rules.Serving:changes[i];
            bool useFlat=hasFlat[i] && (i<2?known[i] && basis[i]==0:i==6 && !massBase);
            if(useFlat)value=flat[i];
            Append(preview,Entry(i,value,rating.t[i],i<2 && known[i] && basis[i]>0?basis[i]+extra[i]:null,useFlat),ref used,ref count);
        }
        if(fixedWeight<0)Append(preview,Entry(6,fixedWeight),ref used,ref count);
        return preview.ToString();
    }
    internal static string Details(string text,WaterContainerItem bottle,Payload payload)
    {
        if(string.IsNullOrEmpty(text))return text;
        int start=0;
        foreach(var row in bottle.stack){
            if(!Liquids.Registry.TryGetValue(row.liquidId,out var type))continue;
            string name=type.localeFromItem?Locale.GetItem(row.liquidId):Locale.GetOther(type.localeName);
            string marker=name+" ("+UnityEngine.Mathf.FloorToInt(row.amount)+"mL)";
            int at=text.IndexOf(marker,start,StringComparison.Ordinal);
            if(at<0)continue;
            start=at+marker.Length;
            if(!payload.drinks.TryGetValue(row.liquidId,out var batch))continue;
            var rated=Plugin.Rules.Rate(batch.v);
            var labels=new StringBuilder();
            foreach(int i in Plugin.Rules.Order(batch.v))
                if(rated.t[i]!=0)labels.Append("  ").Append(Entry(i,batch.v[i],rated.t[i],null,false,true));
            text=text.Insert(start,labels.ToString());
            start+=labels.Length;
        }
        return text;
    }
    [HarmonyPostfix,HarmonyPriority(Priority.Last)]
    static void Show(Item __0,ref ValueTuple<string,string> __result)
    {
        var p=Quality.Get(__0);
        if(p==null || !__0.Stats.rec.recognizable)return;
        string text=null;
        if(p.solid is Batch b){
            var preview=new StringBuilder(Grade(b));
            float used=0;int count=0;
            Catalog.Items.TryGetValue(__0.id,out int mask);
            foreach(int i in Plugin.Rules.Order(b.v)){
                bool flat=(i==0 || i==1 || i==6) && (mask&(1<<i))==0;
                Append(preview,Entry(i,flat?Plugin.Rules.Flat(i,b.v[i]):b.v[i],b.t[i],null,flat),ref used,ref count);
            }
            text=preview.ToString();
        }else if(p.drinks!=null && __0.TryGetComponent<WaterContainerItem>(out var w))
        {
            text=Preview(w,p,Catalog.Sip.TryGetValue(__0.id,out float amount)?amount:100);
            if(w.stack.Count>1 && (PlayerCamera.alwaysExpandDescriptions ||
                UnityEngine.Input.GetKey(KeyBinds.GetBind("expanddesc"))))
                __result.Item2=Details(__result.Item2,w,p);
        }
        if(text!=null)__result.Item2=text+"\n\n"+__result.Item2;
    }
}
