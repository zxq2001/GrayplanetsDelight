using System;
using System.Collections.Generic;

namespace GrayplanetsDelight;

/// <summary>For workstations bypassing both the stock and Together spawn functions. Call on the game thread.</summary>
public static class CraftApi
{
    /// <summary>Register a late recipe after setup and before a blueprint can change its INT.</summary>
    public static void Register(Recipe recipe)=>Craft.Register(recipe);

    /// <summary>Call once with the actual, newly produced solid items of one successful craft.</summary>
    public static void Complete(Body crafter, Recipe recipe, IEnumerable<Item> products)
        =>Complete(crafter,recipe,products,null);

    public static void Complete(Body crafter,Recipe recipe,IEnumerable<Item> products,CraftIngredients inputs)
    {
        if(!crafter || recipe?.result==null || recipe.result.isLiquid || products==null || Online.Client)return;
        Craft.Register(recipe);
        Craft.Start(recipe.result,recipe.INT,crafter,out var previous,inputs);
        try{
            foreach(Item item in products)if(item && Quality.Get(item)==null)Craft.Pick(item);
        }finally{Craft.End(previous);}
    }

    /// <summary>Wrap synchronous AddLiquid calls for one batch. The supplied action performs the actual filling.</summary>
    public static void Fill(Body crafter, Recipe recipe, Action fill)
        =>Fill(crafter,recipe,fill,null);

    public static void Fill(Body crafter,Recipe recipe,Action fill,CraftIngredients inputs)
    {
        if(fill==null)throw new ArgumentNullException(nameof(fill));
        if(!crafter || recipe?.result==null || !recipe.result.isLiquid || Online.Client){fill();return;}
        Craft.Register(recipe);
        Craft.Start(recipe.result,recipe.INT,crafter,out var previous,inputs);
        try{fill();}finally{Craft.End(previous);}
    }
}
