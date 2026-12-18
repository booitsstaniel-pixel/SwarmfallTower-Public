using System;

namespace Swarmfall
{
    sealed partial class Terrain
    {
        public static readonly GroundPatch[] LegacyMesaPits=MakeMesaPits();
        public readonly GroundPatch[] MesaPits;
        static GroundPatch[] MakeMesaPits()
        {
            var pits=new GroundPatch[8];
            pits[0]=new GroundPatch { X=-15,Z=-12,Radius=3.8f };pits[1]=new GroundPatch { X=17,Z=14,Radius=4.2f };
            for(int i=0;i<6;i++)
            {
                float a=i*M.Tau/6,dx=M.Cos(a),dz=M.Sin(a);
                pits[i+2]=new GroundPatch { X=dx*68-dz*10,Z=dz*68+dx*10,Radius=3.6f };
            }
            return pits;
        }
        // One broad central mesa, six outlying mesas and six continuous stone causeways.
        // Positive clearance means inside the union of plateau disks and bridge capsules.
        public float MesaClearance(float x,float z)
        {
            float best=LayoutVersion>0?LayoutClearance(x,z):34-M.Hypot(x,z);
            for(int i=0;LayoutVersion==0 && i<6;i++)
            {
                float a=i*M.Tau/6,dx=M.Cos(a),dz=M.Sin(a);
                best=M.Max(best,26-M.Hypot(x-dx*68,z-dz*68));
                float along=M.Clamp(x*dx+z*dz,0,68);
                best=M.Max(best,9-M.Hypot(x-dx*along,z-dz*along));
            }
            foreach(GroundPatch p in MesaPits)
            {
                float d=M.Hypot(x-p.X,z-p.Z);
                if(d-p.Radius*1.12f>=best)continue;
                best=M.Min(best,d-p.Edge((float)Math.Atan2(z-p.Z,x-p.X)));
            }
            return best;
        }
        public static float MesaTop(float x,float z) { return 0.65f*M.Sin(x*0.035f)*M.Cos(z*0.04f); }

        void BuildMesas()
        {
            // No tall generic columns on the causeways or near cliff edges.
            Colliders.RemoveAll(c=>MesaClearance(c.X,c.Z)<c.R+7 || MesaOnCauseway(c.X,c.Z));
            foreach(Collider c in Colliders)
            {
                c.Base=MesaTop(c.X,c.Z);
                c.Top=c.Base+(c.Tall?7.5f:1.3f);
            }
            Props.RemoveAll(p=>MesaClearance(p.X,p.Z)<3.5f || MesaOnCauseway(p.X,p.Z));
            foreach(Prop p in Props) { p.Y=MesaTop(p.X,p.Z);p.Glow=false; }
            for(int i=0;i<12;i++)
            {
                float a=i*M.Tau/12+0.22f,d=145+(i%3)*24;
                Colliders.Add(new Collider { X=M.Cos(a)*d,Z=M.Sin(a)*d,R=19+(i%4)*6,Base=-72,Top=-9+(i%5)*6,Tall=true,Scenery=true,Sides=12 });
            }
        }
        public bool SafeMesaLedge(float x,float z,float y,float radius)
        {
            if(MesaClearance(x,z)>radius+4 && y>-2)return true;
            foreach(Collider c in Colliders)if(c.Scenery && c.Contains(x,z,radius+3) && Math.Abs(y-c.Top)<0.8f)return true;
            return false;
        }
        public float SweepSceneryTop(float x,float z,float fromY,float toY)
        {
            foreach(Collider c in Colliders)
                if(c.Scenery && fromY>=c.Top && toY<=c.Top && c.Contains(x,z))toY=M.Max(toY,c.Top);
            return toY;
        }
        bool MesaOnCauseway(float x,float z)
        {
            if(LayoutVersion>0)return RoadClearance(x,z)>-2;
            float r=M.Hypot(x,z);if(r<27 || r>49) return false;
            for(int i=0;i<6;i++)
            {
                float a=i*M.Tau/6;
                if(x*M.Cos(a)+z*M.Sin(a)>0 && Math.Abs(x*M.Sin(a)-z*M.Cos(a))<11) return true;
            }
            return false;
        }
        public void ClampToMesa(ref float x,ref float z,float radius)
        {
            float margin=radius+3;
            if(MesaClearance(x,z)>=margin) return;
            float ox=x,oz=z,best=float.MaxValue,bx=0,bz=0;
            if(LayoutVersion>0){ProjectToLayout(ref x,ref z,margin);bx=x;bz=z;}
            else
            {
            MesaCandidate(ox,oz,0,0,34-margin,ref best,ref bx,ref bz);
            for(int i=0;i<6;i++)
            {
                float a=i*M.Tau/6,dx=M.Cos(a),dz=M.Sin(a);
                MesaCandidate(ox,oz,dx*68,dz*68,26-margin,ref best,ref bx,ref bz);
                float along=M.Clamp(ox*dx+oz*dz,0,68);
                MesaCandidate(ox,oz,dx*along,dz*along,M.Max(0.5f,9-margin),ref best,ref bx,ref bz);
            }
            }
            x=bx;z=bz;
            foreach(GroundPatch p in MesaPits)
            {
                float dx=x-p.X,dz=z-p.Z,d=M.Hypot(dx,dz),limit=p.Radius*1.12f+margin+0.1f;
                if(d<limit) { if(d<0.001f) { dx=1;dz=0;d=1; }x=p.X+dx/d*limit;z=p.Z+dz/d*limit; }
            }
        }
        static void MesaCandidate(float x,float z,float cx,float cz,float r,ref float best,ref float bx,ref float bz)
        {
            float dx=x-cx,dz=z-cz,d=M.Hypot(dx,dz),scale=d>r?r/M.Max(d,0.001f):1;
            float px=cx+dx*scale,pz=cz+dz*scale,dist=(x-px)*(x-px)+(z-pz)*(z-pz);
            if(dist<best) { best=dist;bx=px;bz=pz; }
        }
        bool MesaLine(float x,float z,float tx,float tz,float margin=1.8f)
        {
            int steps=(int)(M.Hypot(tx-x,tz-z)/0.75f)+1;
            bool clearStart=NavigationClear(x,z,margin),escaped=clearStart;
            for(int i=1;i<=steps;i++)
            {
                float px=M.Lerp(x,tx,i/(float)steps),pz=M.Lerp(z,tz,i/(float)steps);
                bool clear=NavigationClear(px,pz,margin);
                if(clear)escaped=true;
                else if(escaped || !NavigationClear(px,pz,0.7f))return false;
            }
            return escaped;
        }
        bool[] mesaWalk;
        int[] mesaFlow,mesaQueue;
        byte[] navLinks;
        int mesaTarget=-1;
        float routeTargetX=float.NaN,routeTargetZ=float.NaN;
        const int MesaGrid=61;
        readonly float[] nodeDistances=new float[121],routeScores=new float[49];
        readonly int[] nodeCandidates=new int[121],routeCandidates=new int[49];
        int MesaNode(float x,float z)
        {
            int gx=(int)M.Clamp((float)Math.Round((x+120)/4),0,60),gz=(int)M.Clamp((float)Math.Round((z+120)/4),0,60);
            int found=gz*MesaGrid+gx,count=0;
            // Check nearest candidates first. This selects the same nearest visible
            // node without ray-testing every successively closer node in scan order.
            for(int j=-5;j<=5;j++)for(int i=-5;i<=5;i++)
            {
                int nx=gx+i,nz=gz+j;if(nx<0||nz<0||nx>=MesaGrid||nz>=MesaGrid)continue;
                int at=nz*MesaGrid+nx;if(!mesaWalk[at])continue;
                nodeCandidates[count]=at;nodeDistances[count]=(x-(nx*4-120))*(x-(nx*4-120))+(z-(nz*4-120))*(z-(nz*4-120));count++;
            }
            Array.Sort(nodeDistances,nodeCandidates,0,count);steppedOut=false;
            for(int i=0;i<count;i++)
            {
                int at=nodeCandidates[i];
                if(MesaLine(x,z,at%MesaGrid*4-120,at/MesaGrid*4-120))return at;
            }
            if(count==0)
            {
                // Deep among trees there may be no open cell nearby at all: head for the closest one on the map.
                float best=float.MaxValue;
                for(int at=0;at<mesaWalk.Length;at++)
                {
                    if(!mesaWalk[at])continue;
                    float dx=at%MesaGrid*4-120-x,dz=at/MesaGrid*4-120-z,d=dx*dx+dz*dz;
                    if(d<best){best=d;found=at;}
                }
                return found;
            }
            // Pressed against a rock or at a ledge, every line is refused at its first step. Look from the closest
            // open ground instead; returning the blocked cell itself would leave the whole horde without a route.
            int seen=count;
            for(float reach=1;reach<=6 && seen==count;reach+=reach<2?0.5f:1)for(int i=0;i<12;i++)
            {
                float ox=x+M.Cos(i*M.Tau/12)*reach,oz=z+M.Sin(i*M.Tau/12)*reach;
                if(!NavigationClear(ox,oz,0.7f) || !BodyLine(x,z,ox,oz))continue;
                for(int k=0;k<seen;k++)
                {
                    int at=nodeCandidates[k];
                    if(MesaLine(ox,oz,at%MesaGrid*4-120,at/MesaGrid*4-120)){seen=k;steppedOut=true;stepX=ox;stepZ=oz;break;}
                }
            }
            return nodeCandidates[seen<count?seen:0];
        }
        bool steppedOut;
        float stepX,stepZ;
        // Whether a body can move along this short line without going through a rock: the open ground must be on its side.
        bool BodyLine(float x,float z,float tx,float tz)
        {
            float dx=tx-x,dz=tz-z,len2=M.Max(0.0001f,dx*dx+dz*dz);
            foreach(Collider c in Colliders)
            {
                if(c.Scenery)continue;
                float t=M.Clamp(((c.X-x)*dx+(c.Z-z)*dz)/len2,0,1),ox=x+dx*t-c.X,oz=z+dz*t-c.Z,r=c.R+0.2f;
                if(ox*ox+oz*oz<r*r)return false;
            }
            return true;
        }
        // Keeps only the largest connected area. A few cells between a rock and the rim can be open but cut off;
        // routing to one of those would also leave every enemy without a route.
        void DropPockets()
        {
            var area=new int[mesaWalk.Length];int best=0,bestSize=0,areas=0;
            for(int first=0;first<mesaWalk.Length;first++)
            {
                if(!mesaWalk[first]||area[first]!=0)continue;
                int head=0,tail=0;mesaQueue[tail++]=first;area[first]=++areas;
                while(head<tail)
                {
                    int at=mesaQueue[head++],bit=0;
                    for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
                    {
                        if(i==0&&j==0)continue;if((navLinks[at]&(1<<bit++))==0)continue;
                        int to=at+j*MesaGrid+i;if(area[to]!=0)continue;
                        area[to]=areas;mesaQueue[tail++]=to;
                    }
                }
                if(tail>bestSize){bestSize=tail;best=areas;}
            }
            for(int at=0;at<mesaWalk.Length;at++)if(area[at]!=best)mesaWalk[at]=false;
        }
        public string NavigationDebug(float x,float z)
        {
            if(mesaWalk==null)return " direct";int n=MesaNode(x,z);return " clear="+NavigationClear(x,z)+" node="+(n%MesaGrid*4-120)+","+(n/MesaGrid*4-120)+" walk="+mesaWalk[n]+" flow="+mesaFlow[n]+" depth="+CanalDepth(x,z);
        }
        public bool MesaRoute(float x,float z,float tx,float tz,out float wx,out float wz)
        {
            wx=tx;wz=tz;if(MesaLine(x,z,tx,tz))return false;
            if(mesaWalk==null)
            {
                mesaWalk=new bool[MesaGrid*MesaGrid];mesaFlow=new int[mesaWalk.Length];mesaQueue=new int[mesaWalk.Length];
                for(int j=0;j<MesaGrid;j++) for(int i=0;i<MesaGrid;i++)
                {
                    float px=i*4-120,pz=j*4-120;
                    mesaWalk[j*MesaGrid+i]=NavigationClear(px,pz);
                }
            }
            if(navLinks==null)
            {
                navLinks=new byte[mesaWalk.Length];
                for(int at=0;at<mesaWalk.Length;at++)
                {
                    if(!mesaWalk[at])continue;int cx=at%MesaGrid,cz=at/MesaGrid,bit=0;
                    for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
                    {
                        if(i==0&&j==0)continue;int mask=1<<bit++,nx=cx+i,nz=cz+j;
                        if(nx<0||nz<0||nx>=MesaGrid||nz>=MesaGrid||!mesaWalk[nz*MesaGrid+nx])continue;
                        if(i!=0&&j!=0&&(!mesaWalk[cz*MesaGrid+nx]||!mesaWalk[nz*MesaGrid+cx]))continue;
                        if(MesaLine(cx*4-120,cz*4-120,nx*4-120,nz*4-120,3))navLinks[at]|=(byte)mask;
                    }
                }
                DropPockets();
            }
            int target=tx==routeTargetX && tz==routeTargetZ?mesaTarget:MesaNode(tx,tz);
            routeTargetX=tx;routeTargetZ=tz;
            if(target!=mesaTarget)
            {
                mesaTarget=target;
                for(int i=0;i<mesaFlow.Length;i++)mesaFlow[i]=-1;
                int head=0,tail=0;mesaQueue[tail++]=target;mesaFlow[target]=0;
                while(head<tail)
                {
                    int at=mesaQueue[head++],cx=at%MesaGrid,cz=at/MesaGrid,bit=0;
                    for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
                    {
                        if(i==0&&j==0)continue;int mask=1<<bit++,nx=cx+i,nz=cz+j;
                        if((navLinks[at]&mask)==0)continue;
                        if(nx<0||nz<0||nx>=MesaGrid||nz>=MesaGrid)continue;
                        int next=nz*MesaGrid+nx;
                        if(!mesaWalk[next]||mesaFlow[next]>=0)continue;
                        if(i!=0&&j!=0&&(!mesaWalk[cz*MesaGrid+nx]||!mesaWalk[nz*MesaGrid+cx]))continue;
                        mesaFlow[next]=mesaFlow[at]+1;mesaQueue[tail++]=next;
                    }
                }
            }
            int start=MesaNode(x,z),bestNode=start;
            // Step clear of the rock first; from there the normal route works.
            bool stepOut=steppedOut && M.Hypot(stepX-x,stepZ-z)>0.05f;
            float outX=stepX,outZ=stepZ;
            int sx=(int)M.Clamp((float)Math.Round((x+120)/4),0,60),sz=(int)M.Clamp((float)Math.Round((z+120)/4),0,60),candidateCount=0;
            for(int j=-3;j<=3;j++)for(int i=-3;i<=3;i++)
            {
                int nx=sx+i,nz=sz+j;if(nx<0||nz<0||nx>=MesaGrid||nz>=MesaGrid)continue;
                int at=nz*MesaGrid+nx;if(mesaFlow[at]<0)continue;
                routeScores[candidateCount]=mesaFlow[at]*6+M.Hypot(nx*4-120-x,nz*4-120-z);
                routeCandidates[candidateCount++]=at;
            }
            Array.Sort(routeScores,routeCandidates,0,candidateCount);
            for(int i=0;i<candidateCount;i++)
            {
                int at=routeCandidates[i];
                if(MesaLine(x,z,at%MesaGrid*4-120,at/MesaGrid*4-120)){bestNode=at;break;}
            }
            wx=(bestNode%MesaGrid)*4-120;wz=(bestNode/MesaGrid)*4-120;
            // The last stretch to a target no node can see (it is against a rock or a ledge): walk straight at it.
            if(bestNode==target)
            {
                float left=M.Hypot(tx-x,tz-z);
                if(M.Hypot(wx-x,wz-z)<1.2f || left<M.Hypot(tx-wx,tz-wz)+0.5f){wx=tx;wz=tz;stepOut=false;}
            }
            if(stepOut){wx=outX;wz=outZ;}
            return true;
        }
    }
}
