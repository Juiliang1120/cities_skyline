using System;
using System.IO;

namespace Metropolis.Foundation
{
    // TWD97 / TM2 zone 121. X east, Z north. The source contains terrain, not bathymetry.
    public sealed class TaipeiTerrain
    {
        public const int Pitch=20, Radius=4000;
        public readonly int East,North;
        public const float WaterLevel=.8f;
        const int Side=2*Radius/Pitch+1;
        readonly float[] samples=new float[Side*Side];

        public TaipeiTerrain(byte[] bytes,CityMap map=CityMap.Keelung)
        {
            if(map==CityMap.Keelung) { East=306200; North=2774600; }
            else if(map==CityMap.Tamsui) { East=301560; North=2773100; }
            else throw new ArgumentOutOfRangeException(nameof(map));
            if(bytes==null || bytes.Length!=16+samples.Length*4)
                throw new InvalidDataException("Incomplete Taipei elevation grid.");
            using var reader=new BinaryReader(new MemoryStream(bytes,false));
            if(reader.ReadUInt32()!=0x30325754 || reader.ReadInt32()!=East ||
                reader.ReadInt32()!=North || reader.ReadInt32()!=Side)
                throw new InvalidDataException("Unexpected Taipei grid registration.");
            for(int i=0;i<samples.Length;i++)
            {
                float h=reader.ReadSingle();
                if(!(h>=-100 && h<=4000)) throw new InvalidDataException("Invalid elevation.");
                samples[i]=h;
            }
        }

        public float Elevation(float x,float z)
        {
            if(Math.Abs(x)>Radius || Math.Abs(z)>Radius) throw new ArgumentOutOfRangeException();
            float u=(x+Radius)/Pitch, v=(z+Radius)/Pitch;
            int i=Math.Min((int)u,Side-2), j=Math.Min((int)v,Side-2);
            int k=j*Side+i;
            u-=i; v-=j;
            float south=samples[k]*(1-u)+samples[k+1]*u;
            float north=samples[k+Side]*(1-u)+samples[k+Side+1]*u;
            return south*(1-v)+north*v;
        }
    }
}
