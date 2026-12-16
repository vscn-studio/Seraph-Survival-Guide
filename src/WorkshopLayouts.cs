using System.Numerics;

namespace SeraphSurvivalGuide;

internal sealed partial class WorkshopScene
{
    // Every pose is evaluated from the playhead. Nothing in the scene depends on
    // visiting an earlier step or on the direction in which the slider was moved.
    private bool SpecificStage(float phase, float progress, float x, float z)
    {
        string b = step.Base, part = step.Part, output = step.Result, key = step.Layout;
        string P(int i) => step.Props[i];
        bool placed = progress >= .58f;
        float Put(string code, float size, float y = Floor, float dx = 0, float dz = 0,
            float spin = 0, float tilt = 0)
        {
            if (code == null) return y;
            float h = Height(code, size);
            objects.Add(new(code, new(x + dx, y + h / 2, z + dz), size, spin, tilt));
            return y + h;
        }
        float Install(string code, float size, float y = Floor, float dx = 0, float dz = 0)
        {
            if (!placed) { right = code; return y; }
            return Put(code, size, y, dx, dz);
        }
        void Water(string code, float size, float y, float dx = 0, float dz = 0)
        {
            // A section of the water block bounded by the rim of the vessel.
            objects.Add(new(code, new(x + dx, y, z + dz), size, Stretch: new(1,.08f,1)));
        }
        switch (key)
        {
            case "reference":
                Put(b, .53f, Floor, output == null && part == null ? 0 : -.4f);
                Put(part, .32f, Floor, .04f, .27f);
                Put(output, .5f, Floor, .48f);
                return true;
            case "filter-0": case "filter-1": case "filter-2": case "filter-coal": case "filter-3": case "filter-fill":
            {
                if (models.ContainsKey("#pipe") && models.ContainsKey("#basin") && models.ContainsKey("#filter3"))
                {
                    const float dx = -.32f;
                    Put(Oak,Unit,Floor,dx);
                    Put("#basin",Unit,Floor+Unit,dx);
                    Put("#pipe",Unit,Floor+Unit,dx+Unit);
                    bool pouring = key == "filter-fill";
                    if (key == "filter-0" && !placed) right = Bucket;
                    else Put(pouring && progress > .55f ? Available(progress < .9f ? "#half-water" : FullBucket,Bucket) : Bucket,
                        Unit,Floor,dx+Unit);
                    if (key == "filter-0") return true;
                    if (key == "filter-1" && !placed) { right=Filter; return true; }
                    int layers = key switch
                    {
                        "filter-1" => 0, "filter-2" => placed?1:0, "filter-coal" => phase >= 2/2.6f?2:1,
                        "filter-3" => placed?3:2, _ => 3
                    };
                    string state = "#filter"+layers;
                    if (pouring && progress >= .25f && progress < .9f)
                        state = Available(progress < .55f ? "#water10" : "#water5",state);
                    Put(state,Unit,Floor+1.5f*Unit,dx);
                    if (pouring) right=progress<.25f ? Available(FullBucket,Bucket) : Bucket;
                    else if (key=="filter-coal" ? layers<2 : !placed) right=part;
                    return true;
                }
                Put(Oak, .45f, Floor, -.18f);
                if (key != "filter-0" || placed) Put(Bucket, .37f, Floor, .43f);
                else right = Bucket;
                float rim = Put(Basin, .94f, Floor + .45f, -.18f);
                if (key == "filter-0") return true;
                if (key == "filter-1") { Install(Filter, .46f, rim, -.18f); return true; }
                float top = Put(Filter, .46f, rim, -.18f);
                int coal = key == "filter-coal" ? Math.Min(2, (int)(phase * 2.6f)) : key == "filter-2" ? 0 : 2;
                if (key != "filter-2" || placed)
                    objects.Add(new(P(3), new(x-.18f,top-.085f,z),.32f, Stretch: new(1,.15f,1)));
                for (int i = 0; i < coal; i++) Put(P(4), .14f, top-.065f, -.27f+i*.17f);
                if (key == "filter-fill" || key == "filter-3" && placed)
                    Put(P(5), .31f, top-.02f, -.18f, tilt: -1.57f);
                if (key == "filter-fill")
                {
                    right = Bucket;
                    if (progress > .26f) Water(P(6), .3f, top+.025f, -.18f);
                    if (progress > .46f) Water(P(6), .23f, Floor+.1f+.16f*progress, .43f);
                }
                else if (key == "filter-coal" ? coal < 2 : !placed) right = part;
                return true;
            }
            case "firepit-0":
                if (placed) Put(output,.76f); else right = part;
                return true;
            case "firepit-2": case "firepit-3":
                Put(key == "firepit-2" && phase >= .81f ? output : b,.76f);
                right = key == "firepit-3" && phase >= .81f ? output : part;
                return true;
            case "brazier-0":
                Put(placed ? output : b,.65f);
                if (!placed) right = part;
                return true;
            case "brazier-1":
            {
                int n = Math.Min(4,(int)(phase * 6));
                Put(n < 4 ? P(n) : phase < .88f ? output : P(5), .65f);
                right = n < 4 ? part : P(4);
                return true;
            }
            case "candles-0": case "candles-2":
                if (models.ContainsKey("#cooking")) Put("#cooking",Unit);
                else Put(P(0), Unit, Put(b, Unit));
                right = key == "candles-0" ? (phase < .32f ? part : phase < .67f ? P(1) : null)
                    : P(2 + Math.Min(6,(int)(phase * 6.5f)));
                return true;
            case "bowl-0":
                if (!placed) right = part;
                else Put(P(0),.39f);
                return true;
            case "bricks-1":
                if (phase < .3f) right = b;
                else
                {
                    right = part;
                    if (phase < .55f) Put(b,.61f);
                    else for (int i = 0; i < 6; i++)
                        Put(output,.21f,Floor,(i%3-1)*.22f,(i/3-.5f)*.26f);
                }
                return true;
            case "glass-1":
                if (phase >= .91f) { Put(output,.58f); return true; }
                float furnace = Put(b,.67f);
                if (phase < .32f) right = part;
                else if (phase < .46f) right = P(1);
                else if (phase < .55f) right = P(0);
                else Put(P(0),.67f,furnace);
                return true;
            case "glaze-1":
                Put(phase < .2f ? P(0) : Available(phase < .42f ? "#glaze" : phase < .83f ? Sealed : "#glazed",P(0)),Unit);
                right = phase < .2f ? part : phase < .42f ? b : phase >= .83f ? output : null;
                return true;
            case "spindle-0": case "spindle-1": case "map-1": case "mail-1": case "roof-0":
                right = b;
                left = part;
                if (key == "spindle-1" && phase > .85f) left = output;
                if (key == "roof-0" && placed) Put(P(0),.76f);
                return true;
            case "map-0": case "compass-0":
                right = output != null && phase * Duration >= 10.5f ? output : b;
                return true;
            case "roof-1":
                Put(progress == 1 ? output : b,.76f);
                if (progress < 1) right = part;
                return true;
            case "hide-0": case "hide-1":
            {
                float top = Put(b,1.08f);
                if (key == "hide-1" || placed)
                    Put(key == "hide-0" ? part : phase >= .85f ? output : P(0),.58f,
                        (top + Floor) / 2 - .16f,0,.09f);
                if (key == "hide-1" ? phase < .32f : !placed) right = part;
                return true;
            }
            case "soap-0": case "soap-1": case "soap-2": case "loom-0": case "loom-1":
            case "brew-0": case "brew-1": case "steep-0": case "steep-1":
                Put(b=="game:barrel" && phase>=.32f && phase<.85f ? Available(Sealed,b) : b,
                    key.StartsWith("loom") ? 1.15f : Unit);
                if (key == "steep-1") right = placed ? P(0) : part;
                else if (phase < .32f) right = (key is "steep-0" or "brew-0" or "soap-1") && phase < .14f ? P(0) : part;
                else if (phase >= .85f) right = output;
                if (right==Bucket && key!="steep-1") right=Available(FullBucket,Bucket);
                return true;
            case "oven-0": case "oven-1":
            {
                bool last = key == "oven-1";
                Put(last ? P(0) : b,.54f,Floor,.26f,-.24f);
                if (last)
                {
                    Put(b,.54f,Floor,-.28f,-.24f);
                    if (phase < .32f) right = part;
                    else
                    {
                        Put(part,.54f,Floor,-.28f,.3f);
                        right = phase < .6f ? P(1) : P(2);
                    }
                }
                else Install(part,.54f,Floor,-.28f,-.24f);
                return true;
            }
            case "still-0": case "still-1": case "distill-0": case "distill-1":
            {
                float top = Put(key == "distill-1" ? P(0) : b,.61f,Floor,-.19f);
                if (key == "still-0") Install(part,.6f,top,-.19f);
                else if (key == "distill-1")
                {
                    Put(b,.61f,Floor,.42f);
                    if (!placed) right = Available(FullBucket,part);
                    else Put(part,Unit,Floor,.42f,.42f);
                }
                else
                {
                    if (key == "still-1") Put(P(0),.6f,top,-.19f);
                    Install(part,.61f,Floor,.42f);
                }
                return true;
            }
            case "canvas-0": case "canvas-1":
            {
                bool draw = key == "canvas-1";
                Put(draw || placed ? P(0) : b,Unit);
                right = draw || !placed ? part : null;
                return true;
            }
            case "paint-0":
                Put(b,.42f);
                right = phase < .33f ? P(0) : phase < .7f ? part : null;
                return true;
            case "paint-1": case "paint-2":
                Put(key == "paint-1" ? b : P(0),.76f,Floor,0,-.2f);
                if (key == "paint-2") Put(b,.29f,Floor,-.25f,.42f);
                right = part;
                return true;
            case "reforge-0": case "reforge-1":
            {
                float top = Put(b,1.16f);
                if (key == "reforge-1" || placed)
                    Put(key == "reforge-0" ? part : placed ? output : P(0),.26f,top-.09f,.32f,.18f,tilt:-1.57f);
                if (key == "reforge-1" || !placed) right = part;
                return true;
            }
            case "table-1":
                Put(Oak,.52f,Floor+1.61f);
                Put(b,.38f);
                Install(part,.39f,Floor+1.22f);
                return true;
            case "screw-0": case "screw-1":
            {
                Water(P(0),.72f,Floor+.06f);
                float y = Put(P(1),.46f);
                if (key == "screw-1") y = Put(P(2),.46f,y);
                Install(part,.46f,y);
                return true;
            }
            case "well-0": case "well-1": case "chimney-0": case "chimney-1":
            case "fungi-1": case "scaffold-1":
            {
                int n = key switch { "fungi-1" => 5, "well-0" or "chimney-1" or "scaffold-1" => 2, _ => 1 };
                int added = Math.Min(n,(int)(phase*(n+.5f)));
                float size = key == "fungi-1" ? .286f : key.StartsWith("chimney") ? .43f : .52f;
                float y = key == "chimney-1" ? Put("game:firepit-cold",size) : Floor;
                int count = key == "well-1" ? 3 : 1;
                for (int i=0;i<count;i++)
                    y = Put(key == "scaffold-1" && added > 0 ? P(0) : b,size,y);
                for (int i=0;i<added;i++)
                    y = Put(key == "scaffold-1" && i+1<added ? P(0) : part,size,y);
                if (added < n) right = part;
                return true;
            }
            case "salt-0": case "salt-1": case "salt-2":
            {
                const float size = .22f;
                int cell = 0;
                for (int i=-2;i<=2;i++)
                for (int j=-2;j<=2;j++)
                {
                    bool edge = Math.Abs(i)==2 || Math.Abs(j)==2;
                    if (key == "salt-0" && cell++ >= (int)(progress*25)) { right ??= P(edge ? 0 : 1); continue; }
                    Put(P(key=="salt-2" && i==-2 && j==0 ? 4 : edge ? 0 : 1),size,Floor,i*size,j*size);
                    if (!edge && key == "salt-2" && phase > .48f)
                    {
                        if (phase < .86f) Water(P(2),size,Floor+.15f,i*size,j*size);
                        else Put(P(3),.1f,Floor+.11f,i*size,j*size);
                    }
                }
                if (key == "salt-1") right = part;
                if (key == "salt-2")
                {
                    Put(b,size,Floor,-.88f);
                    Install(part,size,Floor,-.66f);
                }
                return true;
            }
            case "fallow-0": case "fallow-1":
                Put(placed && output!=null ? output : b,Unit,Floor-Unit);
                right=part;
                return true;
            case "fish-0": case "fish-1": case "ship-1":
                if (key=="ship-1") Water(P(0),1.12f,Floor+.1f,0,-.25f);
                else
                {
                    for(int j=-1;j<=1;j++)
                    for(int i=0;i<2;i++) Water(P(0),Unit,Floor-.055f,i*Unit,j*Unit);
                }
                if (key == "fish-0") right = b;
                else if (key == "ship-1") Install(b,1.06f);
                else
                {
                    Put(b,Unit,Floor-Unit*.58f);
                    if (!placed) right = part;
                    else Put(part,.15f,Floor-.27f);
                }
                return true;
            case "smoke-0": case "smoke-1": case "bread-1": case "rack-1": case "weather-0": case "weather-1":
            {
                bool stored = key == "weather-1";
                float top = Put(b, key == "smoke-1" ? .42f : 1.05f,key=="smoke-1" ? Floor+.78f : Floor);
                if (stored || placed)
                {
                    bool shelf = key is "bread-1" or "weather-0" or "weather-1";
                    Put(stored ? P(0) : output != null && phase > .88f ? output : part,
                        shelf ? .29f : .35f, shelf ? Floor+.19f : top-.39f,0,shelf ? .17f : .03f);
                }
                else right = part;
                return true;
            }
            case "lift-0": case "lift-1": case "lift-2":
            {
                if (key == "lift-0") { Install(b,.94f); return true; }
                Put(P(0),.94f);
                int rails = key == "lift-1" ? (int)(progress*10) : 10;
                for(int i=0;i<rails;i++)
                    Put(P(1+i%2),.31f,Floor+i/2*.31f,(i%2==0?-.61f:.61f));
                if (key == "lift-2") Install(b,.27f,Floor+.55f,.6f,.44f);
                else if (rails < 10) right = part;
                return true;
            }
            case "roll-0": case "roll-1":
            {
                bool move = key == "roll-1";
                float roll = move ? Math.Clamp((phase-.08f)/.65f,0,1) : 0;
                float slope = move ? 1-Math.Clamp((phase-.75f)*5,0,1) : progress;
                float angle = slope * MathF.PI / 2;
                float radius = .44f*Unit, h = .47f*Unit;
                float center = radius*MathF.Sin(angle)+h*MathF.Cos(angle);
                float spin=roll*.65f/radius;
                objects.Add(new(Available(Sealed,b),new(x-.24f+.65f*roll,Floor+center,z),Unit,MathF.PI/2,spin,Bank:angle));
                return true;
            }
            case "seed-0": case "seed-1":
            {
                bool grow = key=="seed-1";
                int stage = Math.Min(8,1+(int)(phase*8));
                for (int i=0;i<(grow?2:1);i++)
                {
                    float dx = i*Unit;
                    Put(grow ? P(0) : b,Unit,Floor-Unit,dx);
                    float top = Floor;
                    if (grow && i==1 && stage==8) { Put(P(10),.15f,top,dx); continue; }
                    if (grow && phase >= .96f) Put(P(9),.16f,top,dx);
                    else if (grow || placed) Put(grow ? P(stage) : output,Unit,top,dx);
                    else right = part;
                }

                return true;
            }
            case "mill-0": case "mill-1": case "fruit-0": case "fruit-1": case "sweep-0": case "sweep-1":
            {
                bool mill = key.StartsWith("mill"), sweep = key.StartsWith("sweep");
                if (mill && models.ContainsKey("#runner"))
                {
                    Put(b,Unit);
                    if (key=="mill-0" && !placed) { right=part; return true; }
                    float angle=key=="mill-1" ? Math.Max(phase-.65f,0)*MathF.Tau : 0;
                    Put("#runner",Unit,spin:angle);
                    if (key=="mill-0") return true;
                    if (phase<.22f) { right=P(1); return true; }
                    Put("#tun",Unit);
                    if (phase<.44f) { right=P(2); return true; }
                    Put("#hopper",Unit);
                    Put("#damsel",Unit,spin:angle);
                    Put("#shoe",Unit);
                    if (phase<.65f) right=part;
                    else Put(part,.16f,Floor+1.6f*Unit);
                    return true;
                }
                if (!mill && models.ContainsKey("#wheel") && models.ContainsKey("#beam"))
                {
                    Put(key=="sweep-1"?P(0):b,Unit);
                    if (key=="fruit-0" && !placed) { right=part; return true; }
                    float angle = key=="fruit-1" ? Math.Max(0,phase-.4f)*MathF.Tau : 0;
                    float hub = Floor+1.03125f*Unit;
                    const float arm=.875f*Unit;
                    Put("#beam",Unit,hub-Unit/2,spin:angle);
                    Put("#wheel",Unit,hub-Unit/2,arm*MathF.Cos(angle),-arm*MathF.Sin(angle),angle,-angle*14/9.5f);
                    if (sweep)
                    {
                        if (key=="sweep-0" && !placed) right=part;
                        else Put(key=="sweep-1" ? b : part,Unit,hub+.2f);
                    }
                    if (key=="fruit-1")
                    {
                        if (phase<.4f) right=part;
                        else Put(part,.18f,Floor+.42f,0,.62f);
                    }
                    return true;
                }
                float top = Put(key=="sweep-1" ? P(0) : b,1.05f);
                float turn = phase < .35f ? 0 : (phase-.35f)*MathF.Tau;
                if (!sweep && key.EndsWith("-0")) Install(part,mill?.82f:.44f,top);
                else
                {
                    float spin = !sweep && placed ? turn : 0;
                    top = Put(mill ? P(0) : P(1),mill?.82f:.44f,top,
                        mill?0:.22f*MathF.Cos(spin),mill?0:.22f*MathF.Sin(spin),-spin);
                    if (key == "sweep-0") Install(part,1.53f,top);
                    else if (sweep) Put(b,1.53f,top);
                    else if (!placed) right = part;
                    else Put(part,.15f,top-.18f,-.24f,.16f);
                }
                return true;
            }
            case "press-0": case "press-1":
            {
                if (models.ContainsKey("#press-frame") && models.ContainsKey("#press-beam"))
                {
                    const float origin = -1.5f*Unit;
                    Put(b,Unit,Floor,origin);
                    if (key=="press-0" && !placed) { right=part; return true; }
                    Put("#press-frame",Unit,Floor,origin);
                    Put("#press-keys",Unit,Floor+15*Unit/16,origin);
                    // Raised beam spans seven blocks, with its two ends at 75 and 80 voxels.
                    const float slope = 5f/112;
                    var pivot=new Vector3(-2,3.5f,0);
                    var center=new Vector3(x+origin-2*Unit,Floor+75*Unit/16,z) -
                        Vector3.Transform(pivot*Unit,Matrix4x4.CreateScale(MathF.Sqrt(1+slope*slope),1,1) *
                        Matrix4x4.CreateRotationZ(MathF.Atan(slope)));
                    objects.Add(new("#press-beam",center,Unit,Stretch:new(MathF.Sqrt(1+slope*slope),1,1),Bank:MathF.Atan(slope)));
                    if (key=="press-1")
                    {
                        if (!placed) right=part;
                        else
                        {
                            Put("#press-foot",Unit,Floor,origin);
                            Put("#press-wheel",Unit,Floor,origin+5.5f*Unit,.5f*Unit);
                            if (phase>.8f) Put(P(1),.29f,Floor+1.25f*Unit,origin);
                        }
                    }
                    return true;
                }
                float top = Put(b,1.49f);
                if (key == "press-0") Install(part,1.44f,top);
                else
                {
                    Put(P(0),1.44f,top);
                    Install(part,.67f,Floor+.13f,.57f);
                    if (phase>.8f) Put(P(1),.28f,Floor+.15f,-.3f);
                }
                return true;
            }
            case "grain-0": case "grain-1": case "silo-0": case "silo-1": case "bloom-0": case "bloom-1":
            {
                if (key == "bloom-0") { Install(b,.73f); return true; }
                float top = Put(b,.69f);
                if (key.EndsWith("-0")) Install(part,.69f,top);
                else if (key == "bloom-1")
                {
                    if (phase < .35f) right = part;
                    else Install(P(0),.69f,Put(part,.69f,top));
                }
                else
                {
                    top = Put(P(0),.69f,top);
                    if (phase < .32f) right = P(1);
                    else
                    {
                        if (key=="silo-1") objects.Add(new(P(1),new(x,top+.13f,z),.8f,Stretch:new(1,.15f,1)));
                        else Put(P(1),.69f,top);
                        if (phase<.76f) right = part==Bucket ? Available(FullBucket,part) : part;
                    }
                }
                return true;
            }
            case "compost-0": case "compost-1": case "vat-0": case "vat-1": case "stow-0": case "stow-1":
            {
                bool filled = key is "compost-1" or "vat-1";
                float top = Put(b,key.StartsWith("stow")?.63f:1.06f);
                if (filled || placed)
                    Put(filled?P(0):part,.24f,top-.16f,0,.09f);
                if (key == "compost-1") Install(part,.72f,Floor+.1f,0,.49f);
                else if (!filled && !placed) right = part;
                return true;
            }
            case "fungi-0":
                Put(placed ? output : b,.63f);
                if (!placed) right = part;
                return true;
            case "quarry-0": case "quarry-1":
            {
                bool drive = key == "quarry-1";
                if (drive && phase>.92f) { Put(output,.8f); return true; }
                Put(P(0),.85f);
                int n = (int)(progress*6);
                for (int i=0;i<(drive?6:n);i++)
                {
                    int depth = drive ? i<n?2:1 : 0;
                    Put(P(1+depth+(i<3?0:3)),.19f,Floor+(i<3?.03f:.85f), (i%3-1)*.28f,i<3?.43f:-.31f);
                }
                if (drive || n<6) right=part;
                return true;
            }
            case "rubble-0": case "rubble-1":
            {
                float top = Put(b,.83f);
                if (key=="rubble-1" || placed)
                {
                    if (key=="rubble-1" && phase>.8f) Put(output,.27f,top-.16f);
                    else for(int i=-1;i<=1;i+=2) Put(key=="rubble-0"?part:P(0),.2f,top-.1f,i*.11f);
                }
                if (key=="rubble-1" || !placed) right=part;
                return true;
            }
            case "copy-1":
                Put(b,.53f,Floor,-.22f);
                Put(b,.53f,Floor,.36f);
                right=part;
                return true;
            case "zip-0": case "zip-1":
                for(int i=0;i<2;i++)
                {
                    bool anchor = key=="zip-1" || phase>(i==0?.36f:.79f);
                    if (anchor) Put(key=="zip-1"?b:output,.29f,Floor,-.58f+i*1.16f);
                    else for(int j=0;j<4;j++) Put(b,.16f,Floor+j*.06f,-.58f+i*1.16f);
                }
                right=part;
                return true;
        }
        return false;
    }
}
