using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GrayplanetsDelight;

// Immutable once assigned. Mixed drinks carry signed concentrations, never a list of batches.
internal sealed class Batch
{
    public double[] v = new double[8];
    public int[] t = new int[8];
    public int score;
    public bool mixed;
    public bool Empty() => v.All(x => Math.Abs(x) < 1e-9);
    public static bool Equal(Batch a, Batch b) => a == b || (a != null && b != null &&
        a.mixed == b.mixed && a.score == b.score && a.t.SequenceEqual(b.t) && a.v.SequenceEqual(b.v));

    public static Batch Mix(Batch old, double before, Batch incoming, double added,string liquidId=null)
    {
        if (added <= 0 || Equal(old, incoming)) return old;
        if (before <= 0) return incoming;
        var r = new Batch { mixed = true };
        int mask=liquidId==null?255:Catalog.LiquidBaseMask(liquidId);
        for(int i=0;i<8;i++){
            double a=old?.v[i]??0,b=incoming?.v[i]??0;
            bool fixedUnits=(i==0 || i==1 || i==6) && (mask&(1<<i))==0;
            if(fixedUnits){
                a=Plugin.Rules.Flat(i,a);
                b=Plugin.Rules.Flat(i,b);
            }
            double mean=(a*before+b*added)/(before+added);
            r.v[i]=fixedUnits?Plugin.Rules.Flat(i,mean,true):mean;
        }
        return r.Empty() ? null : r;
    }
}

internal sealed partial class RuleBook
{
    public static readonly string[] Keys = {"hungerPercent","hydrationPercent","decayRatePercent","happiness","energy","temperatureC","weightGainPercent","sicknessAmount"};
    public static readonly int[] Fixed = {3,4,5,7};
    internal sealed class Group
    {
        public int weight { get; set; }
        public int[] pointsMagnitude { get; set; }
        public string positiveLabel { get; set; }
        public string negativeLabel { get; set; }
        public double[] positiveValues { get; set; }
        public double[] negativeValues { get; set; }
        public double Value(int tier) => (tier > 0 ? positiveValues : negativeValues)[Math.Abs(tier)-1];
    }
    // Before draft 5, decay tiers had different values and quality points.
    static readonly int[] OldPoints={2,4,7}, OldFresh={-25,-40,-60}, OldRot={25,50,100};
    static readonly int[] NewPoints={1,2,4}, NewFresh={-30,-50,-70}, NewRot={50,100,200};
    static readonly int[] OldNutrition={15,30,50}, BalancedV6={25,50,75}, NewNutrition={33,66,100};
    internal static void UpgradeNutrition(Batch batch,int version)
    {
        // Mixed drinks have no recoverable tier. Keep their stored concentration.
        if(batch?.t?.Length!=8 || batch.v?.Length!=8 || batch.mixed)return;
        int level=batch.t[6]-1;
        if(level>=0 && level<3 && batch.v[6]==(version==1?OldNutrition:BalancedV6)[level])
            batch.v[6]=NewNutrition[level];
    }
    internal static bool UpgradeBalance(JObject root)
    {
        int draft=root.Value<int>("draftVersion");
        if(draft>=8)return false;
        static void Upgrade(JToken group,string key,int[] old,int[] replacement)
        {
            if(group?[key] is not JArray values || values.Count!=3)return;
            for(int i=0;i<3;i++)
                if(values[i].Value<double>()==old[i])values[i]=replacement[i];
        }
        if(draft<5){
            var decay=root["groups"]?["decayRatePercent"];
            Upgrade(decay,"pointsMagnitude",OldPoints,NewPoints);
            Upgrade(decay,"positiveValues",OldFresh,NewFresh);
            Upgrade(decay,"negativeValues",OldRot,NewRot);
        }
        var nutrition=root["groups"]?["weightGainPercent"];
        if((string)nutrition?["positiveLabel"]=="营养丰富")nutrition["positiveLabel"]="营养均衡";
        if(draft<7)Upgrade(nutrition,"positiveValues",draft<6?OldNutrition:BalancedV6,NewNutrition);
        root["finestMinimum"]??=25;
        int[] values={100,100,-90,6,12,1,150,-8}, points={15,15,8,10,10,6,6,8};
        for(int i=0;i<Keys.Length;i++){
            var group=root["groups"]?[Keys[i]];
            if(group?["positiveValues"] is JArray v && v.Count==3)v.Add(values[i]);
            if(group?["pointsMagnitude"] is JArray p && p.Count==3)p.Add(points[i]);
        }
        root["draftVersion"]=8;
        return true;
    }
    public readonly Group[] Groups;
    public readonly double[] Slots;
    public readonly int[] TierWeights;
    readonly int[][] positiveTiers,negativeTiers;
    public readonly int Serving;
    public readonly double WarmLimit;
    readonly Dictionary<string,double> curve;
    readonly SortedDictionary<int,string> grades;
    readonly Random random;

    public RuleBook(JObject root, Random rng)
    {
        random = rng;
        FinestMinimum=root.Value<int?>("finestMinimum")??25;
        Slots = root["slotRolls"].ToObject<double[]>();
        TierWeights = root["tierWeights"].ToObject<int[]>();
        // Rows at 0, 20, 40, 60, 80 and 100. Non-game crafts use the configured 60-point row.
        positiveTiers=new[]{new[]{84,15,1},new[]{70,24,6},new[]{55,33,12},TierWeights,new[]{35,35,30},new[]{25,35,40}};
        negativeTiers=new[]{new[]{10,20,70},new[]{20,35,45},new[]{30,40,30},TierWeights,new[]{55,35,10},new[]{65,30,5}};
        curve = root["positiveChance"].ToObject<Dictionary<string,double>>();
        grades = root["gradesByLowerBound"].ToObject<SortedDictionary<int,string>>();
        Serving = root.Value<int>("liquidServingMl");
        WarmLimit = root.Value<double>("warmingCeilingC");
        Groups = Keys.Select(k=>root["groups"][k].ToObject<Group>()).ToArray();
        if (Slots.Length!=3 || Slots.Any(x=>!(x>=0 && x<=1)) || TierWeights.Length!=3 ||
            TierWeights.Any(x=>x<0) || TierWeights.Sum()<=0 || Serving<1 ||
            grades.Count!=7 || WarmLimit<0 || WarmLimit>50 ||
            Groups.Any(g=>g.weight<=0 || g.weight>10000 || g.pointsMagnitude.Length!=4 ||
            g.pointsMagnitude.Any(x=>x<1 || x>100) || g.positiveValues.Length!=4 || g.negativeValues.Length!=3 ||
            g.positiveValues.Concat(g.negativeValues).Any(x=>!(Math.Abs(x)<=1000))) ||
            Groups[2].positiveValues.Any(x=>x<=-100)) throw new FormatException("Invalid balance settings");
        Chance(10,1,true); Chance(10,1,false);
    }
    public int Grade(int score) => Math.Max(0,grades.Keys.Count(k=>k<=score)-1);
    public string Name(int score) => grades.Values.ElementAt(Grade(score));
    public double Chance(int intel, int difficulty, bool known, int cookingScore=60,PotBonus bonus=null)
    {
        double d = Math.Max(0,difficulty);
        double b = known ? Math.Min(curve["blueprintCap"], d*curve["blueprintPerDifficulty"]) : 0;
        double p = curve["base"] + (intel-curve["intBaseline"])*curve["perInt"] +
                   (intel-d)*curve["perIntAboveBaseDifficulty"] + b;
        double lo=curve["minimum"], hi=curve[known?"maximumWithBlueprint":"maximum"];
        int s=Math.Clamp(cookingScore,0,100);
        double adjustment=s<40?-.40+s*.0075:s<60?(s-60)*.005:(s-60)*.0025;
        return Math.Min(hi,Math.Clamp(Math.Clamp(p,lo,hi)+adjustment,lo,hi)+(bonus?.Positive??0));
    }
    internal (double one,double two,double three) TierChances(int score,bool positive)
    {
        int s=Math.Clamp(score,0,100);
        var rows=positive?positiveTiers:negativeTiers;
        int i=Math.Min(s/20,4);
        var a=rows[i];var b=rows[i+1];
        double t=(s-20*i)/20d;
        double left=(1-t)/(a[0]+a[1]+a[2]),right=t/(b[0]+b[1]+b[2]);
        return (a[0]*left+b[0]*right,a[1]*left+b[1]*right,a[2]*left+b[2]*right);
    }
    internal double SlotChance(int index,int intel)
    {
        if(index==3)return intel<15?0:Math.Min(.60,.10+(intel-15)*.05);
        // Keep custom base rates even when they already exceed the default cap.
        double cap=index==0?1:index==1?.80:.50;
        return Math.Min(Math.Max(Slots[index],cap),Slots[index]+Math.Max(0d,intel-10d)*.02);
    }
    internal (double one,double two,double three,double four) Distribution(int score,bool positive,PotBonus bonus)
    {
        var (one,two,three)=TierChances(score,positive);
        if(!positive)return (one,two,three,0);
        double fourth=FourthChance(score);
        if(bonus!=null){
            double shift=bonus.Second+bonus.Third;
            double scale=shift>one?one/shift:1;
            one=Math.Max(0,one-shift*scale);
            two+=bonus.Second*scale;
            three+=bonus.Third*scale;
            if(score>=95)fourth+=bonus.Fourth;
        }
        fourth=Math.Min(three,fourth);
        return (one,two,three-fourth,fourth);
    }
    public Batch Roll(int mask, double p, int cookingScore=60, int intel=10,PotBonus bonus=null)
    {
        var b = new Batch();
        for(int index=0;index<4 && mask!=0;index++)
        {
            double chance=SlotChance(index,intel);
            if(chance<=0 || random.NextDouble()>=chance)continue;
            int total=0;
            for(int i=0;i<8;i++) if ((mask & (1<<i))!=0) total+=Groups[i].weight;
            int draw=random.Next(total);
            for(int i=0;i<8;i++)
            {
                var g=Groups[i];
                if ((mask & (1<<i))==0 || (draw-=g.weight)>=0) continue;
                mask &= ~(1<<i);
                int sign=random.NextDouble()<p?1:-1;
                var chances=Distribution(cookingScore,sign>0,bonus);
                double r=random.NextDouble();
                int tier=r<chances.one?1:r<chances.one+chances.two?2:
                    r>=1-chances.four?4:3;
                b.t[i]=tier*sign;
                b.v[i]=g.Value(b.t[i]);
                b.score+=sign*g.pointsMagnitude[tier-1];
                break;
            }
        }
        return b.Empty()?null:b;
    }

    public bool Valid(Batch b, bool liquid, bool strict=false)
    {
        if (b==null || b.t?.Length!=8 || b.v?.Length!=8 || b.Empty() || (!liquid && b.mixed) ||
            (liquid && b.v[2]!=0) || b.score < -800 || b.score > 800) return false;
        int score=0;
        int? legacyDelta=null;
        bool currentValues=true;
        for (int i=0;i<8;i++)
        {
            int t=b.t[i]; var g=Groups[i]; double v=b.v[i];
            if (t< -3 || t>4 || !(Math.Abs(v)<=1000) || (i==2 && v<=-100)) return false;
            if (b.mixed)
            {
                if (t!=0 || b.score!=0 || (strict && (v>Math.Max(g.positiveValues.Max(),g.negativeValues.Max())+1e-7 ||
                    v<Math.Min(g.positiveValues.Min(),g.negativeValues.Min())-1e-7))) return false;
            }
            else if(t==0) { if(v!=0)return false; }
            else
            {
                int tier=Math.Abs(t)-1;
                bool matches=Math.Abs(v-g.Value(t))<=1e-7;
                if(strict && i==2 && tier<3 && b.t.Count(x=>x!=0)<=3){
                    // A legacy snapshot must match the old value and score together.
                    var old=t>0?OldFresh:OldRot;
                    var defaults=t>0?NewFresh:NewRot;
                    double prior=g.Value(t)==defaults[tier]?old[tier]:g.Value(t);
                    if(Math.Abs(v-prior)<=1e-7){
                        int points=g.pointsMagnitude[tier];
                        legacyDelta=points==NewPoints[tier]?Math.Sign(t)*(OldPoints[tier]-points):0;
                    }
                }
                if(!matches)currentValues=false;
                if(strict && !matches && (i!=2 || !legacyDelta.HasValue))return false;
                score+=Math.Sign(t)*g.pointsMagnitude[tier];
            }
        }
        return !strict || (currentValues && score==b.score) || score+legacyDelta==b.score;
    }
    public double[] Dose(Batch b, double ml)
    {
        double[] delta=new double[8];
        foreach(int i in Fixed) delta[i]=b.v[i]*ml/Serving;
        return delta;
    }
    public int[] Order(double[] effects)
    {
        return Enumerable.Range(0,8).Where(i=>Math.Abs(effects[i])>1e-9)
            .OrderByDescending(i=>Math.Abs(effects[i])/Math.Max(1e-9,Math.Abs(Groups[i].Value(effects[i]*Groups[i].Value(3)>0?3:-3)))).ToArray();
    }
    public static bool Bad(int i,double v) => (i==2 || i==7)? v>0 : v<0;
}
