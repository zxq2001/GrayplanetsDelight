using UnityEngine;
using UnityEngine.UI;

namespace GrayplanetsDelight;

// Each mound grows a soft-edged patch of the same textured patty. An
// overlapping reveal avoids gaps and works in all six possible press orders.
internal sealed class PemmicanSurface : MaskableGraphic
{
    const int Cols=46,Rows=38;
    internal sealed class Field
    {
        internal readonly Vector3[] Cost=new Vector3[(Cols+1)*(Rows+1)];
        internal readonly PemmicanPath Path;
        internal Field(PemmicanPath path)
        {
            Path=path;
            for(int y=0,k=0;y<=Rows;y++)for(int x=0;x<=Cols;x++,k++){
                var offset=new Vector2(x*4-92,y*4-76);
                var p=PemmicanPath.Center+offset;
                var a=Vector2.Distance(p,path.Piles[0]);
                var b=Vector2.Distance(p,path.Piles[1]);
                var c=Vector2.Distance(p,path.Piles[2]);
                float edge=2*Mathf.Sin(x*2.16f+Mathf.Cos(y*2.8f))+2*Mathf.Cos(y*2.32f+x*.4f)+3*Mathf.Sin(y*.64f+x*1.12f);
                Cost[k]=new Vector3(a,b,c)*1.52f+Vector3.one*(edge-Mathf.Min(a,Mathf.Min(b,c)));
            }
        }
    }
    internal Field Mask;
    Texture stage;
    float opacity;
    public override Texture mainTexture=>stage;
    internal void Paint(Texture texture,float alpha)
    {
        enabled=alpha>0;
        if(!enabled)return;
        if(stage!=texture){stage=texture;SetMaterialDirty();}
        opacity=alpha;
        SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        if(Mask==null)return;
        var amount=Mask.Path.Amount;
        float Front(float v)=>v<=0?-100:78*Mathf.SmoothStep(0,1,v);
        var front=new Vector3(Front(amount[0]),Front(amount[1]),Front(amount[2]));
        bool full=amount[0]>=1 && amount[1]>=1 && amount[2]>=1;
        int nx=full?1:Cols,ny=full?1:Rows;
        for(int y=0,k=0;y<=ny;y++)for(int x=0;x<=nx;x++,k++){
            float alpha=opacity;
            if(!full){
                var d=front-Mask.Cost[k];
                alpha*=Mathf.Clamp01(Mathf.Max(d.x,Mathf.Max(d.y,d.z))*.1f);
            }
            float u=(float)x/nx,v=(float)y/ny;
            var p=PemmicanPath.Center+new Vector2(184*u-92,152*v-76);
            m.AddVert(WrapPath.Screen(p),new Color(1,1,1,alpha),new Vector2(u,1-v));
            if(x>0 && y>0){
                int a=k-nx-2;
                m.AddTriangle(a,a+1,k);m.AddTriangle(a,k,k-1);
            }
        }
    }
}

internal sealed partial class KitchenView
{
    static readonly string[] dryStages={"pemmican0","pemmican1","pemmican2","pemmican3","pemmican4"};
    Image skillet;
    PemmicanIngredient[] ingredients;
    PemmicanCrumbs crumbs;
    PemmicanSurface formed,toasted;
    PemmicanGuide dryGuide;
    void PreparePemmican(PemmicanPath path)
    {
        ingredients=new PemmicanIngredient[2];
        for(int i=0;i<2;i++){
            string name=i==0?"jerky":"geo";
            var item=ingredients[i]=Layer<PemmicanIngredient>(root,name,1048,1048);
            item.Path=path;item.Index=i;
            item.Texture=SpriteFor(name).texture;
        }
        skillet=Draw("skillet",980,980,0,WrapPath.Screen(PemmicanPath.Center).y);
        formed=Layer<PemmicanSurface>(root,"Patty",1048,1048);
        toasted=Layer<PemmicanSurface>(root,"Toasting",1048,1048);
        formed.Mask=toasted.Mask=new PemmicanSurface.Field(path);
        crumbs=Layer<PemmicanCrumbs>(root,"Mince",1048,1048);
        crumbs.Prepare(path);
        // Load all five stages before the timed press starts.
        foreach(string name in dryStages)SpriteFor(name);
    }
    internal void Pemmican(PemmicanPath path,Vector2 hand,float dt)
    {
        BraceCut(path);
        bool pan=path.Pan;
        bool burst=path.Press && path.Age>=.1f;
        foreach(var item in ingredients){
            item.enabled=!burst;
            if(!burst)item.SetVerticesDirty();
        }
        skillet.enabled=pan;
        if(pan)skillet.color=new Color(1,1,1,Mathf.Clamp01((path.Age-.38f)/.15f));
        crumbs.enabled=burst && (path.Amount[0]<1 || path.Amount[1]<1 || path.Amount[2]<1);
        if(crumbs.enabled)crumbs.SetVerticesDirty();
        float z=path.Doneness;
        if(pan && path.Amount[0]+path.Amount[1]+path.Amount[2]>0){
            int grade=Mathf.Min(3,Mathf.FloorToInt(z));
            formed.Paint(SpriteFor(dryStages[grade]).texture,1);
            toasted.Paint(SpriteFor(dryStages[grade+1]).texture,z-grade);
        }else formed.enabled=toasted.enabled=false;
        surface.Tick(dt,pan?1:0,0,Mathf.InverseLerp(.90f,1,path.Heat));
        float burn=Mathf.InverseLerp(2.42f,3.66f,z);
        float steam=Mathf.Clamp01((2-z)*1.8f);
        vapor.Tick(dt,path.Heating?Mathf.Max(steam,burn):0,0,burn);
        tool.enabled=pan;
        if(mount)mount.gameObject.SetActive(!path.Press);
        paw.enabled=!path.Press || pan;
        if(!path.Press){
            // Both native blade variants have their tip at (92,0) in a 256x630 sprite.
            int facing=path.Stage==2?-1:side;
            float bladeAngle=facing*22;
            if(path.Stage!=2){
                var normal=path.Cuts[path.Stage].Normal;
                normal*=side*Mathf.Sign(normal.x);
                float away=Mathf.Atan2(normal.x,normal.y)*Mathf.Rad2Deg;
                bladeAngle=Mathf.MoveTowardsAngle(away,side*53,36);
            }
            var r=paw.rectTransform;
            r.pivot=new Vector2(92f/256,1);
            // The native paw and blade share a sprite. Scale around the cutting tip.
            const float bladeWidth=420f;
            r.sizeDelta=new Vector2(bladeWidth,bladeWidth*630f/256);
            HandTool(true);
            r.anchoredPosition=hand;
            r.localScale=new Vector3(facing,1,1);
            r.localRotation=Quaternion.Euler(0,0,bladeAngle);
        }else if(pan){
            if(path.Sway!=0)hand=WrapPath.Screen(path.TurnerTip(WrapPath.Local(hand)));
            var rotation=Quaternion.Euler(0,0,side*35+path.Sway);
            tool.rectTransform.localRotation=rotation;
            tool.rectTransform.anchoredPosition=hand;
            PlacePaw(hand+(Vector2)(rotation*Vector3.down)*277,side,478);
        }
        dryGuide.Hand=WrapPath.Local(hand);
        dryGuide.SetVerticesDirty();
        hint.text=path.Heating?"":path.Hint;
        bar.gameObject.SetActive(path.Heating);
        cursor.anchoredPosition=new Vector2(700*(path.Heat-.5f),0);
    }
}
