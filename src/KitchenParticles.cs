using UnityEngine;
using UnityEngine.UI;

namespace GrayplanetsDelight;

// One masked mesh per depth plane. Deterministic phases keep the stove independent
// of Unity's random stream, with no spawning or destruction during cooking.
internal sealed class KitchenParticles : MaskableGraphic
{
    internal enum Effect { Bubbles,Oil,Vapor,Ripple }
    internal Effect Kind;
    float clock,hot,spin,smoke;
    internal void Tick(float dt,float intensity,float swirl,float burn)
    {
        clock+=dt;
        hot=intensity;
        spin=swirl;
        smoke=burn;
        SetVerticesDirty();
    }
    static Color Gray(float value,float alpha)=>new(value,value,value,alpha);
    static void Quad(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint)
    {
        int n=mesh.currentVertCount;
        mesh.AddVert(a,tint,Vector2.zero);
        mesh.AddVert(b,tint,Vector2.zero);
        mesh.AddVert(c,tint,Vector2.zero);
        mesh.AddVert(d,tint,Vector2.zero);
        mesh.AddTriangle(n,n+1,n+2);
        mesh.AddTriangle(n,n+2,n+3);
    }
    static Vector2 Heading(float angle)=>new(Mathf.Cos(angle),Mathf.Sin(angle));
    static void Ring(VertexHelper mesh,Vector2 center,float radius,float width,float alpha)
    {
        float inner=Mathf.Max(0,radius-width);
        Vector2 prev=Vector2.right;
        for(int n=1;n<=10;n++){
            Vector2 next=Heading(n*Mathf.PI*.2f);
            Quad(mesh,center+prev*inner,center+prev*radius,center+next*radius,center+next*inner,
                Gray(n<=4?1:.73f,alpha));
            prev=next;
        }
    }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if(hot<=0)return;
        if(Kind==Effect.Ripple){
            for(int i=0;i<2;i++){
                float t=Mathf.Repeat(clock*1.05f+spin*.16f+i*.5f,1);
                float radius=22+21*t;
                var tint=Gray(.92f,.78f*(1-t));
                for(int j=0;j<20;j++){
                    if(j==3 || j==4 || j==12)continue;
                    var a=Vector2.Scale(Heading(j*Mathf.PI*.1f),new Vector2(1,.44f));
                    var b=Vector2.Scale(Heading((j+1)*Mathf.PI*.1f),new Vector2(1,.44f));
                    Quad(mesh,a*(radius-5),a*radius,b*radius,b*(radius-5),tint);
                }
            }
            return;
        }
        if(Kind==Effect.Vapor){
            for(int i=0;i<6;i++){
                float phase=Mathf.Repeat(clock*(.53f+.037f*i)+i*.618f,1);
                float opacity=Mathf.Sin(phase*Mathf.PI)*hot;
                float x=(i-2.5f)*68+14*Mathf.Sin(phase*5+i*3);
                float y=48+(i%3)*28+phase*184;
                var p=new Vector2(x,y);
                for(int j=1;j<=8;j++){
                    float f=j/8f;
                    float width=(2.6f+smoke*8)*(1+phase*.65f);
                    var q=new Vector2(x+Mathf.Sin(6*f+clock*3+i*5)*12+smoke*25*f,y+f*80);
                    Vector2 u=Vector2.right*width;
                    Quad(mesh,p-u,p+u,q+u,q-u,Gray(1-.53f*smoke,
                        opacity*(.28f+.49f*smoke)*Mathf.Sin((f-.0625f)*Mathf.PI)));
                    p=q;
                }
            }
            return;
        }
        for(int i=0;i<18+smoke*18;i++){
            float phase=Mathf.Repeat(i*.618f+clock*(.72f+(i%5)*.19f),1);
            float angle=i*2.4f;
            if(Kind==Effect.Bubbles){
                float distance=42+(i*73%212);
                var pos=Heading(angle-spin)*distance+Vector2.up*(phase*14);
                Ring(mesh,pos,3+phase*(7+i%6),2.6f,.58f*Mathf.Sin(phase*Mathf.PI));
            }else{
                float angleStep=angle+.035f*Mathf.Sin(clock*4+i);
                var pos=Heading(angleStep)*(237+i*17%61+smoke*phase*140);
                pos+=Vector2.up*(phase*(1-phase)*(84+12*(i%4)));
                Ring(mesh,pos,3+i%5,i%3==0?2:8,.83f*hot*Mathf.Sin(phase*Mathf.PI));
            }
        }
    }
}
