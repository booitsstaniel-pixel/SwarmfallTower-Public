using System;

namespace Swarmfall
{
    sealed partial class Terrain
    {
        public const float ValleyWaterLevel=0;
        public float ValleyFloor(float x,float z)
        {
            if(LayoutVersion>0)return WaterCityFloor(x,z);
            float r=M.Hypot(x,z);
            float gx=Math.Abs(x-(float)Math.Round(x/32)*32),gz=Math.Abs(z-(float)Math.Round(z/32)*32);
            float street=1-M.Smoothstep(3.5f,7,M.Min(gx,gz));
            street=M.Max(street,1-M.Smoothstep(10,14,r));
            float floor=-0.65f+street*1.0f;
            float hills=M.Smoothstep(79,112,r)*(9+3*M.Sin(x*0.045f)+2*M.Cos(z*0.06f));
            return floor+hills;
        }
        public bool InValleyWater(float x,float z)
        {
            return IsValley && HeightAt(x,z)<ValleyWaterLevel-0.05f;
        }
        void BuildValley()
        {
            if(LayoutVersion>0){BuildCityBlocks();return;}
            Colliders.Clear();
            // Sixteen roofless city blocks surround a connected network of raised stone streets.
            for(int row=-2;row<2;row++)for(int col=-2;col<2;col++)
            {
                float cx=col*32+16,cz=row*32+16;
                for(int corner=0;corner<4;corner++)
                {
                    float x=cx+(corner%2==0?-8:8),z=cz+(corner<2?-8:8),y=HeightAt(x,z);
                    float height=3.5f+((row+col+corner+8)%3)*1.5f;
                    Colliders.Add(new Collider { X=x,Z=z,R=2.3f,Base=y,Top=y+height,Tall=false });
                }
                // One broken side wall leaves several wide entrances into every flooded courtyard.
                float wx=cx+8,wy=HeightAt(wx,cz);
                Colliders.Add(new Collider { X=wx,Z=cz,R=2.8f,Base=wy,Top=wy+2.5f,Tall=false });
                for(int side=-1;side<=1;side+=2)
                {
                    float x=cx+side*5,z=cz+8,y=HeightAt(x,z);
                    Colliders.Add(new Collider { X=x,Z=z,R=2,Base=y,Top=y+2.3f,Tall=false });
                }
            }
            Props.RemoveAll(p=>M.Hypot(p.X,p.Z)<12 || Math.Abs(p.X)<5 || Math.Abs(p.Z)<5);
            foreach(Prop p in Props) { p.Y=HeightAt(p.X,p.Z);p.Glow=false; }
        }
    }
}
