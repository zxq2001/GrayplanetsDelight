using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GrayplanetsDelight;

// The native bandage minigame uses a light cloth face, thin grey folds and
// overlapping wound edges. Follow the arm profile and bend over the shank.
// All coordinates belong to the same 256 x 630 space as the native grip.
internal sealed class WrenchDressing:MaskableGraphic
{
    const int Across=80,Depth=20;
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        // Two turns from the far side and a diagonal locking pass.
        Wind(mesh,182,16,21,.93f,0);
        Wind(mesh,204,19,24,.965f,1);
        Wind(mesh,195,-30,19,1,2);
    }

    static void Wind(VertexHelper m,float at,float slope,float thickness,float light,int turn)
    {
        for(int i=0;i<=Across;i++){
            float u=i/(float)Across;
            float arc=2*u-1;
            float face=Sqrt(Max(0,1-arc*arc));
            // The cloth rolls under the arm at both sides and flattens on steel.
            float ridge=SmoothStep(0,1,InverseLerp(.14f,.27f,u))*SmoothStep(0,1,InverseLerp(.71f,.57f,u));
            float drift=.44f*Sin(7*u+turn)+.19f*Sin(23*u+turn*5);
            float mid=at+slope*(u-.5f)+3.4f*(1-face)-ridge*1.45f+drift;
            float span=thickness*(.85f+.15f*face)+.8f*Sin(u*9+turn*3);
            float key=.78f+.105f*face+.015f*ridge-.016f*arc;
            for(int j=0;j<=Depth+2;j++){
                float v=Clamp01((j-1f)/Depth);
                bool shadow=j==0||j==Depth+2;
                float selvedge=Abs(2*v-1);
                float y=mid+(v-.5f)*span+selvedge*selvedge*(.27f*Sin(51*u+turn*4+v)+.35f*Sin(i*2.4f+j));
                if(shadow)y+=j==0?-1.25f:2.1f;
                float l=31.5f+.225f*(y-183),r=111.8f+.43f*(y-183);
                float x=Lerp(l,r,u)+arc*(1.8f-3*selvedge*selvedge);
                float tone=key*light;
                // A faint weave, flat cloth and a narrow edge between turns.
                tone+=.006f*Sin(i*2.7f+v*6)+.005f*Sin(j*2.45f+u*7);
                if(j==1)tone+=.036f;
                if(j==Depth+1)tone-=.125f;
                if(i==0||i==Across)tone*=.84f;
                var tint=shadow?new Color(.18f,.18f,.18f,j==0?.34f:.45f):new Color(tone,tone,tone,1);
                int n=m.currentVertCount;
                m.AddVert(new Vector3(x-128,315-y),tint,Vector2.zero);
                if(i==0||j==0)continue;
                int prev=n-(Depth+3);
                m.AddTriangle(prev-1,n-1,n);
                m.AddTriangle(prev-1,n,prev);
            }
        }
    }
}
