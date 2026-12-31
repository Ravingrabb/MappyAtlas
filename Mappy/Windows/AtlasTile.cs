using System;
using System.Numerics;

namespace Mappy.Windows;

// Local coordinates are in 300-unit squares. Positions are schematic, not world space.
internal record AtlasTile(uint Id, float X, float Y, float Size, int LabelX, int LabelY, int[] Outline)
{
    internal Vector2 Point(float x, float y) => new Vector2(X,Y) + new Vector2(x,y)*(Size/2048f);
    internal Vector2 Label => new Vector2(X,Y)+new Vector2(LabelX,LabelY)*(Size/300);
    internal static readonly AtlasTile[] Tiles = [
        new(18,-208,-167,300,122,169,[5,220,43,205,35,80,74,45,144,82,211,113,225,171,287,194,284,251,197,245,159,223,150,279,12,283]),
        new(19,-47,-236,300,151,174,[42,140,87,126,112,117,129,139,174,130,180,89,199,97,225,132,278,166,272,216,170,219,83,226,40,216]),
        new(30,-47,-244,300,139,75,[69,116,94,49,121,39,130,8,207,8,198,79,201,135,166,128,135,138,111,157,86,159]),
        new(17,91,-183,300,186,141,[64,152,119,94,227,85,294,145,294,253,210,293,168,292,166,213,147,284,107,285,73,219]),
        new(15,0,0,300,116,107,[37,101,64,43,143,17,214,78,211,205,194,218,122,189,95,133,35,125]),
        new(16,7,122,300,182,156,[98,85,125,61,207,62,222,31,266,48,274,142,221,169,221,279,148,299,57,256,61,193,116,148,68,124,71,99]),
        new(12,-15,80,195,105,143,[4,126,98,118,117,66,182,66,209,128,199,183,181,238,55,248,3,179]),
        new(11,-15,80,195,108,137,[61,111,118,45,174,43,204,131,175,220,100,234,61,192])
    ];


    internal static readonly AtlasTile[] Forest = [
        new(4,194,245,300,150,149,[40,96,79,67,142,88,207,73,239,107,239,174,205,216,185,260,127,226,109,191,47,175]),
        new(7,20,39,300,150,180,[60,139,145,106,223,116,253,189,190,258,94,241]),
        new(5,371,116,300,150,150,[29,141,95,119,145,35,244,36,267,125,183,246,74,236]),
        new(6,291,399,300,150,150,[63,88,149,101,207,77,277,174,201,200,141,246,90,286,61,237,85,157]),
        new(3,217,180,210,150,95,[31,73,143,39,227,35,251,86,206,146,78,158]),
        new(2,217,195,210,150,163,[77,132,112,118,193,119,237,152,229,209,124,206,68,181])
    ];

    internal static Vector2 ZoomCenter(Vector2 center, Vector2 cursor, float before, float after)
        => center + cursor*(1/before-1/after);

    // Rasterize the contour at quarter resolution, feather both edges, apply to game RGBA.
    internal void Mask(byte[] pixels)
    {
        const int n=512;
        if(pixels.Length!=2048*2048*4) throw new InvalidOperationException("Unexpected map dimensions");
        var a=new float[n*n]; var b=new float[n*n];
        for(int y=0;y<n;y++){
            float v=y*300f/n;
            for(int x=0;x<n;x++){
                float u=x*300f/n;
                bool inside=false;
                for(int i=0,j=Outline.Length-2;i<Outline.Length;j=i,i+=2){
                    int yi=Outline[i+1], yj=Outline[j+1];
                    if((yi>v)!=(yj>v) && u<Outline[i]+(v-yi)*(Outline[j]-Outline[i])/(yj-yi)) inside=!inside;
                }
                if(inside) a[y*n+x]=255;
            }
        }
        for(int pass=0;pass<4;pass++){
            for(int y=0;y<n;y++){
                float sum=0;
                for(int x=-11;x<n;x++){
                    if(x+11<n) sum+=a[y*n+x+11];
                    if(x>=12) sum-=a[y*n+x-12];
                    if(x>=0) b[x*n+y]=sum/23;
                }
            }
            (a,b)=(b,a);
        }
        for(int y=0;y<2048;y++) for(int x=0;x<2048;x++){
            var i=(y*2048+x)*4+3;
            float edge=Math.Min(Math.Min(x,2047-x),Math.Min(y,2047-y));
            pixels[i]=(byte)(pixels[i]*Math.Min(1,edge/110)*Math.Clamp(a[(y/4)*n+x/4]/255,0,1));
        }
    }
}


