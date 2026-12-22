using System;
using System.Linq;
using System.Text;
using HarmonyLib;

namespace GrayplanetsDelight;

[HarmonyPatch(typeof(PlayerCamera),"ItemHoverDescription")]
internal static class Tooltip
{
    static readonly string[] Labels={"饱食","补水","腐坏速度","心情","精力","额外温度","增重","恶心"};
    static readonly string[] Colors={"C0392B","E67E22","B79562","E0E0E0","69D67E","55AAFF","C084FC"};
    static string Grade(Batch b)=>b==null || b.mixed?"<color=#83D6DF>混合</color>":
        $"<color=#{Colors[Plugin.Rules.Grade(b.score)]}>{Plugin.Rules.Name(b.score)}</color>";
    static string F(double x)=>Math.Round(x,2,MidpointRounding.AwayFromZero).ToString("0.##");
    static string Signed(double x)=>(x<0?"−":"+")+(Math.Abs(x)<.01?"<0.01":F(Math.Abs(x)));
    static string Entry(int i,double v,int tier=0,double? recovery=null)
    {
        var g=Plugin.Rules.Groups[i];
        string label=tier==0?"":(tier>0?g.positiveLabel:g.negativeLabel)+"ⅠⅡⅢ"[Math.Abs(tier)-1]+" ";
        string unit=i==0||i==1||i==2||i==6?"%":i==5?"°C":"";
        string value=Signed(v)+unit;
        if(recovery.HasValue)value=F(recovery.Value)+" ("+value+")";
        return $"<color=#{(RuleBook.Bad(i,v)?"FF9980":"91DEAA")}>{label}{Labels[i]} {value}</color>";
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
        for(int n=0;n<order.Length;n++){
            int i=order[n];
            double value=RuleBook.Fixed.Contains(i)?changes[i]*ml/rules.Serving:changes[i];
            preview.Append(n%3==0?'\n':'　');
            preview.Append(Entry(i,value,pure?.t[i]??0,i<2 && known[i] && basis[i]>0?basis[i]+extra[i]:null));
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
            text=Grade(b)+"\n"+string.Join("　",Plugin.Rules.Order(b.v).Select(i=>Entry(i,b.v[i],b.t[i])));
        }else if(p.drinks!=null && __0.TryGetComponent<WaterContainerItem>(out var w))
            text=Preview(w,p,Catalog.Sip.TryGetValue(__0.id,out float amount)?amount:100);
        if(text!=null)__result.Item2=text+"\n\n"+__result.Item2;
    }
}
