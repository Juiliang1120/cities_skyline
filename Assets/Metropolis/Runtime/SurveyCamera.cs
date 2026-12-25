using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using Key = UnityEngine.InputSystem.Key;
using Keyboard = UnityEngine.InputSystem.Keyboard;
#else
using Key = UnityEngine.KeyCode;
#endif

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Metropolis.Foundation.Tests")]

namespace Metropolis.Foundation
{
    internal sealed class SurveyCamera
    {
        readonly Camera camera;
        readonly RegionMap map;
        Vector2 center, target;
        float range, yaw, pitch, targetRange, targetYaw, targetPitch;
        public bool ReducedMotion;
        public float Sensitivity = 1;
        public Vector2 Center => center;
        public Vector3 Eye => camera.transform.position;
        public float Heading => yaw;
        public float Distance => range;

        public SurveyCamera(Camera view, RegionMap region)
        {
            camera = view;
            map = region;
            camera.clearFlags = CameraClearFlags.SolidColor;
            SetSky(new Daylight(0));
            camera.fieldOfView = 46;
            camera.nearClipPlane = 1;
            camera.farClipPlane = 6800;
            Reset();
            Move(1, true);
        }

        public void SetSky(Daylight light)
        {
            // Match the far limit of AerialPerspective for low viewing angles.
            camera.backgroundColor=Color.Lerp(new Color32(42,62,86,255),new Color32(194,217,222,255),light.Strength);
        }

        public (Vector2 center,float range,float yaw,float pitch) View
        {
            get => (center,range,yaw,pitch);
            set
            {
                (target,targetRange,targetYaw,targetPitch)=value;
                Move(1,true);
            }
        }

        public void Reset()
        {
            target = new Vector2(-35, -85);
            targetYaw = 18;
            targetPitch = 48;
            targetRange = 1040;
        }

        public void Focus(float x, float z)
        {
            target = new Vector2(RegionMap.Bound(x), RegionMap.Bound(z));
        }

        public void Zoom(float delta)
        {
            targetRange = Mathf.Clamp(targetRange * Mathf.Exp(Mathf.Clamp(delta*Sensitivity,-.8f,.8f)), 65, 1710);
        }

        public void Pinch(float delta, Vector2 uv)
        {
            // Shift the pivot by the actual change in distance. This also avoids
            // drifting while pinching against either zoom limit.
            float before = targetRange;
            Zoom(delta);
            if (targetRange == before || !Pick(uv,out var point)) return;
            Vector2 anchor = new Vector2(point.x,point.z);
            Vector2 next = target + (anchor-center)*((before-targetRange)/range);
            Focus(next.x,next.y);
        }

        void Pan(float right, float forward)
        {
            float a = yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            Focus(target.x + c*right + s*forward, target.y - s*right + c*forward);
        }

        public void Drag(Vector2 delta, float panelHeight, bool orbit)
        {
            if (orbit)
            {
                targetYaw += delta.x*.27f*Sensitivity;
                targetPitch = Mathf.Clamp(targetPitch - delta.y*.22f*Sensitivity, 24, 83);
            }
            else
            {
                float meters = .85f*range*Sensitivity/Mathf.Max(1,panelHeight);
                Pan(-delta.x*meters,delta.y*meters/Mathf.Sin(pitch*Mathf.Deg2Rad));
            }
        }

        public void Move(float dt, bool immediate = false)
        {
            if (immediate || ReducedMotion)
            {
                center = target; yaw = targetYaw; pitch = targetPitch; range = targetRange;
            }
            else
            {
                float f = 1 - Mathf.Exp(-14*dt);
                center = Vector2.Lerp(center,target,f);
                yaw = Mathf.LerpAngle(yaw,targetYaw,f);
                pitch = Mathf.Lerp(pitch,targetPitch,f);
                range = Mathf.Lerp(range,targetRange,f);
            }
            var pivot = new Vector3(center.x,map.Surface(center.x,center.y),center.y);
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            var eye = pivot - rotation*Vector3.forward*range;
            eye.y = Mathf.Max(eye.y, map.Surface(eye.x,eye.z)+14);
            camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(pivot-eye,Vector3.up));
        }

        public Vector3 MarkerScreen(System.Numerics.Vector2 point,int level) =>
            camera.WorldToScreenPoint(new Vector3(point.X,map.Surface(point.X,point.Y)+level+
                RoadGeometry.MarkerHeight,point.Y));

        public float RoadRadius(Vector3 hit) => Mathf.Clamp(Vector3.Distance(Eye,hit)*.012f,.6f,16);

        public bool Pick(Vector2 uv, out Vector3 hit, RoadNetwork roads=null,float lift=0,
            System.Func<System.Numerics.Vector2,int,float> pixels=null)
        {
            var ray = camera.ViewportPointToRay(new Vector3(uv.x,1-uv.y,0));
            hit = default;
            int levels=roads?.RaisedLevels??0;
            // Only inspection, removal and upgrades target the deck. Construction
            // still aims at the bank, so a bridge cannot pull a free cursor uphill.
            float bridge=roads!=null && roads.HasBridges && pixels==null
                ? BridgeDistance(ray,roads) : float.PositiveInfinity;
            float previous=float.MaxValue;
            for (float t = 0; t <= camera.farClipPlane; t += 4)
            {
                var p = ray.GetPoint(t);
                float gap=p.y-map.Surface(p.x,p.z);
                // At a low camera pitch the ground below a raised deck can
                // project several metres beyond the intended road segment.
                if(levels!=0 && gap<=12+Mathf.Max(.28f,lift) && previous>gap)
                {
                    for(int level=12;level>0;level--)
                    {
                        float deck=level+Mathf.Max(.28f,lift);
                        if((levels&(1<<level))==0 || previous<=deck || gap>deck) continue;
                        var q=Refine(t,deck);
                        var point=new System.Numerics.Vector2(q.x,q.z);
                        if(!roads.PickEdge(point,out var edge) || edge.Path.Level!=level) continue;
                        // An elevated shoulder outside the screen snap radius
                        // must not displace a free cursor on the ground below.
                        if(pixels!=null)
                        {
                            var aim=new RoadPointer(point,RoadRadius(q),level,pixels);
                            if(!aim.TryRoad(roads,false,out var road,out _,out _) || road.Level!=level) continue;
                        }
                        hit=q;
                        return true;
                    }
                }
                if(bridge<=t)
                {
                    var q=ray.GetPoint(bridge);
                    if(q.y>=map.Surface(q.x,q.z)+lift) { hit=q; return true; }
                    bridge=float.PositiveInfinity;
                }
                previous=gap;
                if(gap>lift) continue;
                hit=Refine(t,lift);
                return Mathf.Max(Mathf.Abs(hit.x),Mathf.Abs(hit.z))<=RegionMap.Limit;
            }
            return false;

            Vector3 Refine(float t,float height)
            {
                float lo = Mathf.Max(0,t-4), hi = t;
                for (int i = 0; i < 12; i++)
                {
                    float mid = (lo+hi)*.5f;
                    var p = ray.GetPoint(mid);
                    if (p.y > map.Surface(p.x,p.z)+height) lo = mid;
                    else hi = mid;
                }
                return ray.GetPoint(hi);
            }
        }

        float BridgeDistance(Ray ray,RoadNetwork roads)
        {
            float nearest=float.PositiveInfinity;
            foreach(var path in roads.Paths)
            {
                if(path.Bridges.Count==0) continue;
                float half=path.Spec.Width*.5f;
                Vector3 a=default,b=default;
                bool active=false;
                for(int i=0;i<path.Points.Count;i++)
                {
                    float s=path.Metres[i];
                    var deck=path.DeckAt(s);
                    if(deck.Weight<=0) { active=false; continue; }
                    var p=path.Points[i];
                    var f=path.Tangent(s);
                    float y=deck.Weight>=1 ? deck.Height : deck.Surface(map.Surface(p.X,p.Y));
                    var centre=new Vector3(p.X,y+path.Level+.28f,p.Y);
                    var across=new Vector3(-f.Y,0,f.X)*half;
                    Vector3 c=centre-across,d=centre+across;
                    if(active) { Test(a,b,c); Test(c,b,d); }
                    a=c; b=d; active=true;
                }
            }
            return nearest;

            void Test(Vector3 a,Vector3 b,Vector3 c)
            {
                Vector3 e=b-a,f=c-a,h=Vector3.Cross(ray.direction,f);
                float det=Vector3.Dot(e,h);
                if(Mathf.Abs(det)<.00001f) return;
                Vector3 s=ray.origin-a;
                float u=Vector3.Dot(s,h)/det;
                if(u<0 || u>1) return;
                Vector3 q=Vector3.Cross(s,e);
                float v=Vector3.Dot(ray.direction,q)/det;
                if(v<0 || u+v>1) return;
                float t=Vector3.Dot(f,q)/det;
                if(t>=0 && t<nearest) nearest=t;
            }
        }

        static bool Read(Key key, bool down = false)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (down ? kb[key].wasPressedThisFrame : kb[key].isPressed);
#else
            return down ? UnityEngine.Input.GetKeyDown(key) : UnityEngine.Input.GetKey(key);
#endif
        }

        public void KeyboardInput(float dt, System.Action<string> send, bool modal)
        {
            if (Read(Key.Escape,true)) { send("escape"); return; }
            if (Read(Key.T,true)) { send("type"); return; }
            if (modal) return;
            float x = (Read(Key.D)?1:0)-(Read(Key.A)?1:0);
            float z = (Read(Key.W)?1:0)-(Read(Key.S)?1:0);
            float step = dt*range*.72f*Sensitivity;
            if (x!=0 || z!=0) Pan(step*x,step*z);
            targetYaw += ((Read(Key.E)?1:0)-(Read(Key.Q)?1:0))*82*Sensitivity*dt;
            if (Read(Key.R,true)) Reset();
            if (Read(Key.F,true)) send("focus");
            if (Read(Key.Space,true)) send("pause");
            if (Read(Key.P,true)) send("stats");
            if (Read(Key.G,true)) send("lines");
            if (Read(Key.H,true)) send("hide");
        }
    }
}
