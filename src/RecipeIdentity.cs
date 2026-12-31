using System.Runtime.CompilerServices;
using CUCoreLib.Registries;
using HarmonyLib;
using Newtonsoft.Json.Linq;

namespace GrayplanetsDelight;

// CUCoreLib and food quality saves both identify recipes by their ingredients.
// Keep both keys before adjusting a registered recipe for the current run.
[HarmonyPatch]
internal static class RecipeIdentity
{
    sealed class Identity {internal string Key;internal JObject Description;}
    static readonly ConditionalWeakTable<Recipe,Identity> original=new();
    internal static JObject Original(Recipe r)=>original.TryGetValue(r,out var o)?o.Description:null;
    internal static void Preserve(Recipe recipe)
    {
        if(original.TryGetValue(recipe,out _))return;
        var key=AccessTools.Method(typeof(RecipeRegistry),"BuildRecipeKey");
        original.Add(recipe,new Identity{Key=(string)key.Invoke(null,new object[]{recipe}),Description=Catalog.Describe(recipe)});
    }

    [HarmonyPatch(typeof(RecipeRegistry),"BuildRecipeKey"),HarmonyPrefix]
    static bool Key(Recipe __0,ref string __result)
    {
        if(__0==null||!original.TryGetValue(__0,out var o))return true;
        __result=o.Key;return false;
    }
}
