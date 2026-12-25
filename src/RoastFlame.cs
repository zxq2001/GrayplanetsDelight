using UnityEngine;
namespace GrayplanetsDelight;

// Small point-filtered surfaces retain the pixel scale of the original canvas.
// Both layers run on the same continuous clock and reuse their upload buffers.
internal sealed class RoastFlame
{
    internal readonly Texture2D Texture;
    readonly int w,h;
    readonly Color32[] pixels;
    static readonly Color32[] palette={new(91,91,91,255),new(174,174,174,255),new(244,244,244,255)};
    internal RoastFlame(int width,int height){
        w=width;h=height;
        Texture=new Texture2D(w,h,TextureFormat.RGBA32,false){
            filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        pixels=new Color32[w*h];
    }
    internal void Draw(float time,bool foreground){
        System.Array.Clear(pixels,0,pixels.Length);
        if(foreground){Licks(time,-1);Licks(time,1);}
        else Fire(time);
        Texture.SetPixels32(pixels);Texture.Apply(false);
    }
    // The strength of the fire only scales the envelope. Its phase depends on
    // the clock alone, so heating and cooling never make the flames jump.
    internal void Simmer(float t,float heat,bool front)
    {
        System.Array.Clear(pixels,0,pixels.Length);
        for(int i=0;i<(front?5:11);i++){
            int n=i-(front?2:5);
            float phase=t*(4.2f+1.15f*Mathf.Sin(i*4.9f))+i*4+(front?1.9f:0);
            float bend=3.7f*Mathf.Sin(phase*.68f);
            float flutter=.92f+.22f*Mathf.Sin(phase)+.14f*Mathf.Cos(1.93f*phase);
            float peak=(front?10+28*heat:19+46*heat)*(flutter-.018f*Mathf.Abs(n));
            float width=((front?7.8f:8.2f)+.7f*Mathf.Cos(i*3.8f))*(.81f+.42f*heat);
            float x0=w*.5f+n*(front?12:9);
            int y0=h-1-48-(front?52:51)-Mathf.RoundToInt(2*Mathf.Sin(1.6f*i));
            for(int layer=0;layer<3;layer++){
                float high=peak*(1-.21f*layer);
                for(int j=0;j<high && y0+j<h;j++){
                    float f=j/high,x=x0+f*(bend+3*Mathf.Sin(phase+f*7));
                    float r=width*(1-.23f*layer)*Mathf.Pow(1-f,.71f)*(.93f+.18f*Mathf.Cos(phase+11*f));
                    int start=Mathf.RoundToInt(x-r),end=start+Mathf.Max(1,Mathf.RoundToInt(2*r));
                    int row=(y0+j)*w;
                    for(int k=Mathf.Max(0,start);k<Mathf.Min(w,end);k++)
                        if(pixels[row+k].r<palette[layer].r)pixels[row+k]=palette[layer];
                }
            }
        }
        Texture.SetPixels32(pixels);Texture.Apply(false);
    }
    void Fire(float t){
        for(int j=0;j<11;j++){
            int n=j-5;
            float a=t*(4.2f+1.15f*Mathf.Sin(j*4.9f))+j*4;
            float peak=45-5*Mathf.Abs(n)+8*Mathf.Sin(a)+3*Mathf.Cos(1.93f*a);
            float bend=7*Mathf.Sin(.68f*a),width=9+Mathf.Cos(j*3.8f);
            for(int layer=0;layer<3;layer++){
                float height=peak*(1-.24f*layer);
                for(int k=0;k<height;k++){
                    float u=k/height;
                    float x=52+n*(7-layer)+u*(bend+4*Mathf.Sin(a+7*u));
                    float r=width*Mathf.Pow(1-u,.68f)*(.9f+.19f*Mathf.Cos(11*u+a));
                    int row=(h-1-65+k)*w;
                    int start=Mathf.Max(0,Mathf.RoundToInt(x-r)),end=Mathf.Min(w,Mathf.RoundToInt(x+r));
                    for(int i=start;i<end;i++)if(pixels[row+i].r<palette[layer].r)pixels[row+i]=palette[layer];
                }
            }
        }
    }
    void Licks(float t,int side){
        for(int j=0;j<3;j++){
            float a=t*(4.2f+j*.55f)+j*2.7f+side*1.86f;
            float pulse=Mathf.Clamp01(.43f+.47f*Mathf.Sin(a)+.23f*Mathf.Sin(a*1.77f+1));
            if(pulse<=0)continue;
            float x0=160+38*j+5*Mathf.Cos(a*.76f);
            float height=59*Mathf.Sqrt(pulse),width=23*Mathf.Sqrt(pulse);
            for(int y=0;y<h;y++){
                float u=(Mid(x0,side)-(220+y*2))/height;
                if(u<0||u>=1)continue;
                float center=x0+u*(6*Mathf.Sin(a+u*5)+3*Mathf.Cos(a*2));
                float r=width*Mathf.Pow(1-u,.65f);
                for(int i=1;i<w-1;i++){
                    float x=136+i*2,edge=(x-center)/r;
                    if(Mathf.Abs(edge)>=1)continue;
                    float depth=(1-edge*edge)*pulse;
                    float bottom=Mid(x,side)-12+12*depth;
                    if(side<0)bottom=Mathf.Min(bottom,Mid(x,1)-12);
                    if(222+y*2>bottom)continue;
                    float heat=depth+.38f*(1-u);
                    int index=(h-1-y)*w+i;
                    Color32 color=palette[heat>.84f?2:heat>.47f?1:0];
                    if(pixels[index].r<color.r)pixels[index]=color;
                }
            }
        }
    }
    static float Mid(float x,int side)=>side>0?315+(x-264)*.28755f:317-(x-132)*.28755f;
}
