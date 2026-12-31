using System.Collections.Generic;
using UnityEngine;

namespace GrayplanetsDelight;

// World sprites have a fixed pixel grid. Artwork for the two minigames is separate.
internal static class DessertIcons
{
    static readonly Dictionary<string,Sprite> sprites=new();
    static Sprite Make(string name,string[] rows,bool cocoa=false,Color32[] shell=null)
    {
        const string keys=".XSDMIWcCsraAgtBRG";
        string[] colors={"00000000","191f2aff","354154ff","465670ff","71839aff","a9bed0ff","eff7f6ff",
            cocoa?"653527ff":"b6c590ff",cocoa?"98543bff":"e6f9baff",cocoa?"d9915fff":"ffffd9ff",
            "7a4022ff","be753aff","efb75dff","346769ff","53a5a1ff","7bdddaff","ff544aff","88f466ff"};
        var palette=new Color[colors.Length];
        for(int i=0;i<colors.Length;i++)ColorUtility.TryParseHtmlString("#"+colors[i],out palette[i]);
        int w=rows[0].Length,h=rows.Length;
        var texture=new Texture2D(w,h,TextureFormat.RGBA32,false){name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            char pixel=rows[y][x];
            texture.SetPixel(x,h-1-y,pixel=='='?(Color)shell[(h-1-y)*w+x]:palette[keys.IndexOf(pixel)]);
        }
        texture.Apply(false,true);
        var sprite=Sprite.Create(texture,new Rect(0,0,w,h),new Vector2(.5f,.5f),8,0,SpriteMeshType.FullRect);
        sprite.name=name;
        texture.hideFlags=sprite.hideFlags=HideFlags.HideAndDontSave;
        return sprites[name]=sprite;
    }
    internal static Sprite Find(string id)=>id!=null && sprites.TryGetValue(id,out var sprite)?sprite:null;
    internal static Sprite Icon(string id)=>Find(Desserts.IsBowl(id)?id+"_full":id);

    // Use the installed game's cereal bowl. Only the contents vary by flavor
    // and serving size. No vanilla texture is shipped in the mod.
    static Color32[] BowlShell()
    {
        var prefab=Resources.Load<GameObject>("bowlofcereal");
        var sprite=prefab?prefab.GetComponent<SpriteRenderer>()?.sprite:null;
        if(!sprite||sprite.rect.width!=8||sprite.rect.height!=8)return null;
        var previous=RenderTexture.active;
        RenderTexture rt=null;
        Texture2D pixels=null;
        try{
            var t=sprite.texture;
            rt=RenderTexture.GetTemporary(t.width,t.height,0,RenderTextureFormat.ARGB32);
            Graphics.Blit(t,rt);
            RenderTexture.active=rt;
            pixels=new Texture2D(8,8,TextureFormat.RGBA32,false);
            pixels.ReadPixels(sprite.textureRect,0,0,false);
            return pixels.GetPixels32();
        }catch(System.Exception ex){
            Plugin.Trace("Cereal bowl unavailable: "+ex.Message);
            return null;
        }finally{
            RenderTexture.active=previous;
            if(rt)RenderTexture.ReleaseTemporary(rt);
            if(pixels)Object.Destroy(pixels);
        }
    }
    internal static void Init()
    {
        foreach(var (light,lamps) in new[]{("","SMS"),("_red","RMS"),("_green","SMG")})
            Make(Desserts.Machine+light,new[]{
                "...MIIIIM...",
                "..IMMMMMDM..",
                "..MD....SD..",
                ".IIIWIIIIMD.",
                $".IMMM{lamps}MDD.",
                $".MMDD{lamps}MDD.",
                ".MDDDDDDDDS.",
                ".MDS.SMMMS..",
                ".MDS..IIM...",
                ".MDS..DD....",
                ".IMMMIIIMMD.",
                ".DDMMMDDDDD."});
        var shell=BowlShell();
        foreach(bool dark in new[]{false,true}){
            string id=dark?Desserts.DarkCone:Desserts.Cone;
            foreach(bool bitten in new[]{false,true})Make(id+(bitten?"_half":""),new[]{
                bitten?"........":"....c...",bitten?"........":"...sC...",bitten?"........":"..sCCc..",
                bitten?"........":"..cCCc..",bitten?"..c.....":".sCssCc.",bitten?".cCssCc.":".sCCCcc.",
                ".crrrrc.",".rAAaar.","..aAar..","..aaar..","...Ar...","...r...."},dark);
            string bowl=dark?Desserts.DarkBowl:Desserts.Bowl;
            // The rim and foot stay in the same place through all three sips.
            void Serving(string state,string top,string middle,string front)
            {
                var rows=shell!=null
                    ?new[]{top,middle,front,"========","========","========","========","========"}
                    :new[]{top.Replace('=','.'),middle.Replace('=','.'),front.Replace('=','.'),"ggttttgg","gtBttttg",".gttttg.",".ggttgg.","..gggg.."};
                Make(bowl+state,rows,dark,shell);
            }
            Serving("_full","...ss...","==sCCc==","=sCCsCc=");
            Serving("_two","========","===sc===","=sCsCCc=");
            Serving("_one","========","===..===","=.sCCc.=");
            Serving("","========","===..===","=......=");
        }
        Make("gpd_bowlfill",new[]{"........","...WW...",".WWWWWW.","........","........","........","........","........"});
    }
    internal static float Fill(string id,float amount)=>Desserts.IsBowl(id)&&amount>0?.625f+amount*.25f:amount;
    internal static bool ServingName(string name)=>name!=null &&
        (name.StartsWith(Desserts.Bowl+"_")||name.StartsWith(Desserts.DarkBowl+"_")) && Find(name);
    internal static bool Pure(WaterContainerItem w)=>w && w.stack?.Count==1 && w.stack[0].liquidId is Desserts.Snow or Desserts.DarkSnow;
    static Sprite BowlSprite(string id,WaterContainerItem w)
    {
        if(!Pure(w))return Find(id);
        bool dark=w.stack[0].liquidId==Desserts.DarkSnow;
        float ml=w.CurrentTotal;
        if(ml>200.001f)return Find(dark?Desserts.DarkBowl+"_full":Desserts.Bowl+"_full");
        if(ml>100.001f)return Find(dark?Desserts.DarkBowl+"_two":Desserts.Bowl+"_two");
        if(ml>0)return Find(dark?Desserts.DarkBowl+"_one":Desserts.Bowl+"_one");
        return Find(id);
    }
    internal static Sprite Current(Item item)
    {
        if(Desserts.IsCone(item.id)){
            if(item.condition>.5f)return Find(item.id);
            return Find(item.id==Desserts.Cone?Desserts.Cone+"_half":Desserts.DarkCone+"_half");
        }
        return BowlSprite(item.id,item.GetComponent<WaterContainerItem>());
    }
    static void Set(Item item,Sprite sprite)
    {
        if(sprite && item.TryGetComponent<SpriteRenderer>(out var art)&&art.sprite!=sprite)art.sprite=sprite;
    }
    internal static void Bowl(Item i,WaterContainerItem w)
    {
        if(i&&Desserts.IsBowl(i.id)&&w)Set(i,BowlSprite(i.id,w));
    }
    internal static void UpdateCone(Item item)
    {
        if(item && Desserts.IsCone(item.id))Set(item,Current(item));
    }
}
