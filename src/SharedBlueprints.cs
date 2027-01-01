using System;
using System.Collections.Generic;
using System.Reflection;
using Bridge=CUCoreLib.Networking.MultiplayerBridge;

namespace GrayplanetsDelight;

// Both packages identify as CasualtiesMP 5.5.11. Detect the actual team state
// instead of guessing from the version, or sending our own unlock messages.
internal static class SharedBlueprints
{
    const BindingFlags Static=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static ISet<int> checkpoint;
    static FieldInfo baseIntel;
    static int[] baseline;

    internal static bool Active=>(checkpoint!=null || baseline!=null) && Bridge.IsRunning;

    // Coop applies pending saves and late-join packets inside RecipesCreated,
    // before Craft.Setup can see the unmodified INT. Each setup replaces this array.
    internal static void Refresh()
    {
        baseline=null;
        if(baseIntel!=null){
            try { baseline=baseIntel.GetValue(null) as int[]; }
            catch(Exception e){ Warn(e.Message); }
        }
    }

    internal static int OriginalDifficulty(int index,int current)=>
        baseline!=null && index>=0 && index<baseline.Length ? baseline[index] : current;

    // The caller also checks live INT == 0 and positive original difficulty.
    // Coop writes this same table on host learning, client notification, a full
    // team sync and restore. Its list of consumed copies is only for XP receipts.
    internal static bool Unlocked(int index)=>Active && index>=0 &&
        (checkpoint?.Contains(index) ?? (index<baseline.Length && baseline[index]>0));

    static void Note(int __0)=>Craft.Learn(__0,fromSync:true);
    static void Warn(string reason)=>Plugin.Log.LogWarning(
        "Shared blueprint integration unavailable. Keeping other features enabled. "+reason);

    internal static void Install(Assembly assembly)
    {
        try {
            var type=assembly.GetType("Together.PlayerCheckpoint");
            var note=type?.GetMethod("NoteBlueprint",Static,null,new[]{typeof(int)},null);
            if(note!=null){
                checkpoint=type.GetField("_blueprints",Static)?.GetValue(null) as ISet<int>;
                Plugin.H.Patch(note,postfix:Plugin.Hook(typeof(SharedBlueprints),nameof(Note)));
                Plugin.Log.LogInfo("Shared blueprints: Together PlayerCheckpoint.");
                return;
            }
            var field=assembly.GetType("Together.RecipeProgress")?.GetField("baseIntel",Static);
            if(field?.FieldType==typeof(int[])){
                baseIntel=field;
                Plugin.Log.LogInfo("Shared blueprints: Coop RecipeProgress.");
                return;
            }
            Warn("No supported blueprint API found.");
        }catch(Exception e){ Warn(e.Message); }
    }
}
