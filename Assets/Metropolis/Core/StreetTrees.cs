using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    public sealed partial class RoadGeometry
    {
        public readonly struct Canopy
        {
            public readonly V Point;
            public readonly float Height, Radius;
            public Canopy(V point,float height,float radius)
            { Point=point; Height=height; Radius=radius; }
        }
        public readonly List<Canopy> Canopies=new List<Canopy>();

        // Seed at the planting position so rebuilding a district or joining
        // reversed segments cannot reshuffle its trees. All parts share the batch.
        void Tree(V p,float level,bool sidewalk=false)
        {
            uint seed=unchecked((uint)(int)MathF.Round(p.X*10)*73856093u ^
                                (uint)(int)MathF.Round(p.Y*10)*19349663u);
            float Next()
            {
                seed=unchecked(seed*1664525u+1013904223u);
                return (seed>>8)*(1f/16777216);
            }

            float ground=map.Surface(p.X,p.Y)+level+.38f;
            float height=6.7f+Next()*1.7f, radius=2.05f+Next()*.59f;
            float angle=Next()*2*MathF.PI;
            Canopies.Add(new Canopy(p,height,radius));
            if(sidewalk)
            {
                // Soil and a narrow stone collar conform to the local grade.
                const int sides=10;
                int start=Vertices.Count;
                Add(p,level+.43f,0x5c4b3a);
                for(int i=0;i<sides;i++)
                {
                    V axis=Unit(i*(2*MathF.PI/sides));
                    Add(p+axis*.65f,level+.43f,0x776448);
                    Add(p+axis*.76f,level+.46f,0x8c8777);
                    int n=start+1+i*2,m=start+1+((i+1)%sides)*2;
                    Triangle(start,n,m); Triangle(n,n+1,m); Triangle(m,n+1,m+1);
                }
            }
            // Tapered trunk, forked scaffold and clustered broadleaf crown.
            V fork=p+Unit(angle)*.13f;
            Wood(p,ground-.19f,.21f,fork,ground+2.6f,.13f,5);
            float hue=Next();
            Cluster(fork,ground+height-1.74f,radius*.83f,1.84f,1.08f);
            for(int j=0;j<3;j++)
            {
                V axis=Unit(angle+j*(2*MathF.PI/3));
                V centre=fork+axis*(radius*(.46f+.14f*Next()));
                float y=ground+height*(.57f+.09f*Next());
                Wood(fork,ground+2.38f,.115f,centre,y,.052f,3);
                Cluster(centre,y,radius*.66f,1.45f+Next()*.4f,.83f+.17f*Next());
            }

            void Wood(V a,float bottom,float width,V b,float top,float end,int sides)
            {
                int start=Vertices.Count;
                for(int i=0;i<sides;i++)
                {
                    V dir=Unit(angle+i*(2*MathF.PI/sides));
                    Vertices.Add(new Vertex(a+dir*width,bottom,0x483930,255));
                    Vertices.Add(new Vertex(b+dir*end,top,0x806446,255));
                    int n=start+2*i,m=start+2*((i+1)%sides);
                    Triangle(n,m,n+1); Triangle(n+1,m,m+1);
                }
            }

            void Cluster(V centre,float y,float r,float half,float light)
            {
                const int sides=6;
                int start=Vertices.Count;
                Leaf(centre,y+half,V.Zero,1.16f);
                Leaf(centre,y-half,V.Zero,.44f);
                for(int i=0;i<sides;i++)
                {
                    float phase=angle+i*(2*MathF.PI/sides);
                    V high=Unit(phase),low=Unit(phase+.38f);
                    Leaf(centre+high*(r*(.68f+.3f*Next())),y+half*(.29f+.3f*Next()),high*.84f,1+.13f*Next());
                    Leaf(centre+low*(r*(.79f+.32f*Next())),y-half*(.21f+.3f*Next()),low*.97f,.59f+.2f*Next());
                    int n=start+2+i*2,m=start+2+((i+1)%sides)*2;
                    Triangle(start,n,m); Triangle(n,m,n+1); Triangle(n+1,m,m+1); Triangle(start+1,m+1,n+1);
                }
                // Small outer sprays share the crown's shading and batch. Do not
                // consume any random samples that would move the other branches.
                for(int i=0;i<4;i++)
                {
                    float phase=angle+(i+.15f)*MathF.PI*.5f+light;
                    V axis=Unit(phase),across=Normal(axis);
                    V tip=centre+axis*(r*.83f);
                    float z=y+half*(.11f+.36f*MathF.Cos(phase*3));
                    int a=Vertices.Count;
                    Leaf(tip,z+half*.56f,axis*.49f,1.05f);
                    Leaf(tip,z-half*.55f,axis*.83f,.56f);
                    Leaf(tip+axis*(r*.46f),z,axis*.96f,.85f);
                    Leaf(tip+across*(r*.48f),z+half*.15f,axis*.63f+across*.51f,.94f);
                    Leaf(tip-axis*(r*.45f),z,axis*.29f,.81f);
                    Leaf(tip-across*(r*.45f),z-half*.09f,axis*.69f-across*.51f,.72f);
                    for(int j=0;j<4;j++)
                    {
                        int n=a+2+j,m=a+2+(j+1)%4;
                        Triangle(a,n,m); Triangle(a+1,m,n);
                    }
                }
                void Leaf(V point,float h,V direction,float value)
                {
                    float k=light*value;
                    int rgb=((int)((65+46*hue)*k)<<16)|((int)((106+25*hue)*k)<<8)|(int)((70-13*hue)*k);
                    Vertices.Add(new Vertex(point,h,rgb,direction));
                }
            }
        }
    }
}
