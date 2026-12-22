using System;
using System.Linq;
using System.Text;
using HarmonyLib;

namespace GrayplanetsDelight;

[HarmonyPatch(typeof(PlayerCamera),"ItemHoverDescription")]
internal static class Tooltip
{
    static readonly string[] Colors={"C0392B","E67E22","B79562","E0E0E0","69D67E","55AAFF","C084FC"};
    static string Grade(Batch b)
    {
        if(b==null || b.mixed)return "<color=#83D6DF>"+L.T("grade.mixed")+"</color>";
        int rank=Plugin.Rules.Grade(b.score);
        string title=L.Label("grade."+rank,Plugin.Rules.Name(b.score));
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
    static string Signed(double x)=>(x<0?"−":"+")+(Math.Abs(x)<.01?"<0.01":F(Math.Abs(x)));
    static string Entry(int i,double v,int tier=0,double? recovery=null)
    {
        var g=Plugin.Rules.Groups[i];
        string id=RuleBook.Keys[i];
        string stat=L.T("stat."+id);
        string label=tier==0?"":L.F("tooltip.tier",L.Label("trait."+id+(tier>0?".positive":".negative"),
            tier>0?g.positiveLabel:g.negativeLabel),L.Tier(Math.Abs(tier)));
        string unit=i==0||i==1||i==2||i==6?"%":i==5?"°C":"";
        string value=Signed(v)+unit;
        if(recovery.HasValue)value=F(recovery.Value)+" ("+value+")";
        string effect=tier==0?L.F("tooltip.stat",stat,value):L.F("tooltip.entry",label,stat,value);
        return $"<color=#{(RuleBook.Bad(i,v)?"FF9980":"91DEAA")}>{effect}</color>";
    }
    static string Preview(WaterContainerItem w,Payload p,float size)
    {
        var rules=Plugin.Rules;
        float total=w.CurrentTotal;
        if(total<=0)return null;
        double ml=Math.Min(total,size);
        var changes=new double[8];
        double[] basis=new double[2], extra=new double[2];
        bool[] known={true,true};
        Batch pure=null;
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
            if(w.stack.Count==1)pure=b;
            for(int i=0;i<8;i++)changes[i]+=b.v[i]*ratio;
        }
        for(int i=0;i<2;i++)if(known[i] && basis[i]>0)changes[i]=extra[i]*100/basis[i];
        var order=rules.Order(changes);
        if(order.Length==0)return null;
        var preview=new StringBuilder(Grade(pure));
        float used=0;int count=0;
        for(int n=0;n<order.Length;n++){
            int i=order[n];
            double value=RuleBook.Fixed.Contains(i)?changes[i]*ml/rules.Serving:changes[i];
            Append(preview,Entry(i,value,pure?.t[i]??0,i<2 && known[i] && basis[i]>0?basis[i]+extra[i]:null),ref used,ref count);
        }
        return preview.ToString();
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
            foreach(int i in Plugin.Rules.Order(b.v))Append(preview,Entry(i,b.v[i],b.t[i]),ref used,ref count);
            text=preview.ToString();
        }else if(p.drinks!=null && __0.TryGetComponent<WaterContainerItem>(out var w))
            text=Preview(w,p,Catalog.Sip.TryGetValue(__0.id,out float amount)?amount:100);
        if(text!=null)__result.Item2=text+"\n\n"+__result.Item2;
    }
}
