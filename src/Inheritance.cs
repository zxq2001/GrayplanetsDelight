using System;
using System.Collections.Generic;
using System.Linq;

namespace GrayplanetsDelight;

internal sealed partial class RuleBook
{
    internal readonly int FinestMinimum;
    internal static double FourthChance(int score)=>Math.Clamp(score-94,0,6)*.005;
    internal int Rank(Batch b)=>b.score>=FinestMinimum && b.t.Contains(4)?7:Grade(b.score);

    // Each equal-tier pair gets one independent attempt. Failures stay at
    // their tier and cannot pair again. Only successes enter the next tier.
    int Highest(int[] counts)
    {
        int carry=0,highest=0;
        for(int level=1;level<counts.Length || carry>0;level++){
            int count=carry+(level<counts.Length?counts[level]:0);
            if(count>0)highest=level;
            carry=0;
            for(int pairs=count/2;pairs>0;pairs--)
                if(random.Next(3)==0)carry++;
        }
        return highest;
    }
    internal Batch Merge(Batch fresh,CraftIngredients inputs,bool decay)
    {
        if(inputs==null)return fresh;
        var rows=inputs.Contributions().ToList();
        if(rows.Count==0)return fresh;
        if(fresh!=null)rows.Add(fresh);
        var result=new Batch();
        for(int i=0;i<8;i++){
            if(i==2 && !decay)continue;
            int[] pos=new int[5],neg=new int[4];
            foreach(var row in rows){
                int t=row.t[i];
                if(t>0)pos[t]++;
                if(t<0)neg[-t]++;
            }
            int tier=Math.Clamp(Highest(pos)-Highest(neg),-3,4);
            if(tier==0)continue;
            result.t[i]=tier;
            result.v[i]=Groups[i].Value(tier);
            result.score+=Math.Sign(tier)*Groups[i].pointsMagnitude[Math.Abs(tier)-1];
        }
        return result.Empty()?null:result;
    }

    // Liquid storage keeps exact concentrations. Ratings are derived views only.
    internal Batch Rate(double[] values)
    {
        var result=new Batch{v=values};
        for(int i=0;i<8;i++){
            double v=values[i];
            if(Math.Abs(v)<1e-9)continue;
            int sign=Bad(i,v)?-1:1;
            var g=Groups[i];
            double best=Math.Abs(v);
            for(int n=1;n<=(sign>0?4:3);n++){
                double distance=Math.Abs(v-g.Value(sign*n));
                if(distance>best+1e-8)continue;
                best=distance;
                result.t[i]=sign*n;
            }
            if(result.t[i]!=0)result.score+=sign*g.pointsMagnitude[Math.Abs(result.t[i])-1];
        }
        return result;
    }

    static readonly double[] Recovery={.5,1,2,4}, Mass={.1,.2,.3,.6}, Loss={.05,.1,.2};
    // Interpolate fixed bonuses for diluted drinks between adjacent standard tiers.
    internal double Flat(int i,double v,bool inverse=false)
    {
        if(v==0)return 0;
        var units=i==6?(v>0?Mass:Loss):Recovery;
        var steps=v>0?Groups[i].positiveValues:Groups[i].negativeValues;
        double last=0,amount=0;
        for(int n=0;n<steps.Length;n++){
            double end=inverse?units[n]:Math.Abs(steps[n]);
            double target=inverse?Math.Abs(steps[n]):units[n];
            if(end<=last)continue;
            if(Math.Abs(v)<=end)return Math.Sign(v)*(amount+(target-amount)*(Math.Abs(v)-last)/(end-last));
            last=end;amount=target;
        }
        return Math.Sign(v)*amount;
    }
}
