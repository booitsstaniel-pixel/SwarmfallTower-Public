using System;

namespace Swarmfall
{
    sealed partial class Terrain
    {
        public float BoundaryStart { get { return Compact ? RushRadius : IsCrystal?92:102; } }
        public float BoundaryRise(float radius)
        {
            return 6*M.Smoothstep(0,3.5f,radius-BoundaryStart);
        }
        void ApplyLowRims()
        {
            float[] original=(float[])Heights.Clone();
            for(int z=0;z<GridSize;z++)for(int x=0;x<GridSize;x++)
            {
                float wx=x*Step-Half,wz=z*Step-Half,r=M.Hypot(wx,wz);
                if(r<=BoundaryStart)continue;
                float foot=SampleHeight(original,wx/r*BoundaryStart,wz/r*BoundaryStart);
                Heights[z*GridSize+x]=foot+BoundaryRise(r);
            }
        }
        void PlaceInsideRim(ref float x,ref float z,float radius)
        {
            float r=M.Hypot(x,z),limit=BoundaryStart+4-radius;
            if(r>limit){x*=limit/r;z*=limit/r;}
        }
        // Contact uses the rendered heightfield, body radius and foot height, not a fixed-distance wall.
        public void ResolveRimMotion(float oldX,float oldZ,ref float x,ref float z,float footY,float radius,bool grounded,float dt)
        {
            if(IsMesa || M.Hypot(x,z)<BoundaryStart-2)return;
            float gx=(HeightAt(x+0.4f,z)-HeightAt(x-0.4f,z))/0.8f;
            float gz=(HeightAt(x,z+0.4f)-HeightAt(x,z-0.4f))/0.8f;
            float steep=M.Hypot(gx,gz);if(steep<=1.25f)return;
            float nx=gx/steep,nz=gz/steep;
            float contact=HeightAt(x+nx*radius,z+nz*radius);
            if(contact<=footY+0.6f)return;
            float into=(x-oldX)*nx+(z-oldZ)*nz;
            if(into>0){x-=nx*into;z-=nz*into;}
            // Standing on a steep face slides back down, including after jumping onto it.
            if(grounded){x-=nx*dt*4;z-=nz*dt*4;}
        }
    }
}
