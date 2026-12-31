// Headless checks of production planning math only. No Unity or game assemblies required.
using System;
namespace AgonyMotion
{
    internal static class Checks
    {
        private static void Check(bool ok, string error)
        {
            if (!ok) throw new Exception(error);
        }

        private static StumblePlan Plan(uint seed, float turn = 40, float strength = 1, float collapse = 30,
            float twist = 3, float speed = 2, bool shuffle = false, bool back = false, int side = 1,
            int weak = 0, int first = 1, int count = 4) =>
            StumblePlan.Pick(seed, turn, strength, collapse, twist, speed, shuffle, back, side, weak, first, count);

        public static void Main()
        {
            Check(StumblePlan.Carry(0,1.22f,1.1f,1f)==1 &&
                StumblePlan.Carry(.41f,1.22f,1.1f,1f)==0 &&
                StumblePlan.Carry(0,1f,.30f,1f)==0 &&
                StumblePlan.Carry(0,1f,1f,.12f)==0, "carry exits");
            Check(StumblePlan.Flinch(0)==0 && StumblePlan.Flinch(.11f)==1 &&
                StumblePlan.Flinch(.5f)==0, "head response envelope");
            Motion.TestControllers();
            int turns = 0, buckles = 0, combined = 0, large = 0;
            for (uint seed = 0; seed < 100000; ++seed)
            {
                StumblePlan p = Plan(seed);
                if (p.Goal != 0f) turns++;
                if (Math.Abs(p.Goal) > Math.PI / 2) large++;
                if (p.Leg != 0) buckles++;
                if (p.Goal != 0f && p.Leg != 0) combined++;
                Check(Plan(seed, turn:0).Leg == p.Leg && Plan(seed, collapse:0).Goal == p.Goal, "independence");
                var off = Plan(seed, turn:0, collapse:0);
                Check(off.Goal == 0 && off.Leg == 0 && off.Drive(0, 3, .15f, 1, .02f) == 0 &&
                    off.Curve(0) == 0 && off.HeadingChange(1,0) == 0, "off");
                Check(Plan(seed, 100, twist:0).Goal == 0 && Plan(seed, 100, strength:0).Goal == 0, "disabled");
                var rest = Plan(seed, 100, 2, 100, speed:.12f);
                Check(rest.Goal == 0 && rest.Leg == 0, "rest");
                int first = (seed & 4) == 0 ? 1 : -1;
                int weak = (int)(seed % 3) - 1;
                int count = (int)(seed % 4) + 1;
                var all = Plan(seed, 100, 2, 100, weak:weak, first:first, count:count);
                Check(all.Goal != 0 && Math.Abs(all.Goal) <= 3.18f && all.Leg != 0, "full");
                Check(all.Step >= 0 && all.Step < count && all.Leg == (all.Step%2==0 ? -first : first), "support side");
                Check(count < 2 || weak == 0 || all.Leg == weak, "injury");
                Check(all.Step >= count-2, "reserve first exchanges");
                Check(all.Buckle(all.Step, all.Leg, .1f, .4f, 1f) == 0 &&
                    all.Buckle(all.Step, all.Leg, .8f, .4f, 1f) == 1 &&
                    all.Buckle(all.Step, -all.Leg, .85f, .4f, 1f) == 0 &&
                    all.Buckle(all.Step+1, all.Leg, .9f, .4f, 1f) == 0, "knee phase");
                Check(all.Buckle(all.Step, all.Leg, .78f, .019f, 1.22f) == 0 &&
                    all.Buckle(all.Step, all.Leg, 1f, .15f, 1.22f) == 0, "inherited swing");
                var collapseOnly = Plan(seed,0,2,100);
                Check(collapseOnly.Buckle(collapseOnly.Step, collapseOnly.Leg,.78f,.019f,1.22f)==0 &&
                    collapseOnly.Buckle(collapseOnly.Step, collapseOnly.Leg,.8f,.17f,1.22f)==1, "solo collapse");
                var back = Plan(seed,100,2,100,twist:1,speed:.8f,back:true);
                Check(Math.Abs(Plan(seed,100,2,shuffle:true).Goal) <= 2.4f &&
                    Math.Abs(back.Goal) > MathF.PI/2 && Math.Abs(back.Goal) <= MathF.PI, "retreat turns");
                Check(Math.Abs(Plan(seed,100,1,back:true).Goal) <= 1.24f &&
                    Math.Abs(Plan(seed,100,1.5f,back:true).Goal) <= Math.Abs(all.Goal), "control range");
                Check(Plan(seed,100,2,side:-1).Goal == -all.Goal, "mirror");
                var follow = all.Follow(-all.Goal);
                Check(follow.Goal == -all.Goal && follow.Leg == all.Leg && follow.Step == all.Step &&
                    follow.Follow(-all.Goal).Goal == follow.Goal, "follow initial rotation");
                float anticipate = all.HeadingChange(0,0);
                Check(anticipate*all.Goal > 0 && Math.Abs(anticipate)<=.28f &&
                    all.HeadingChange(0,anticipate) == 0 && all.HeadingChange(-all.Goal,0) == 0, "bounded lead");
                float path = 0;
                for (int n=0; n<4; n++)
                {
                    float d = all.HeadingChange(all.Goal,path);
                    Check(Math.Abs(d) <= .68f && d*all.Goal >= 0 && Math.Abs(all.Curve(path)) <= .153f,"arc");
                    path += d;
                }
                Check(Math.Abs(path) <= 2.251f && Math.Abs(path) <= Math.Abs(all.Goal)+.001f, "path cap");
                Check(all.Drive(0, 8, .25f, 1, .02f) == 0 && all.Drive(0,0,.01f,1,.02f)==0, "impact / delay");
                // Exercise both directions of a final support exchange.
                var pick = Plan(seed,100,2,100,count:4,first:first);
                int stance = -first;
                float sign = Math.Sign(pick.Goal);
                var longer = pick.ExtendTurn(4,sign,sign*4,4,1,.01f,0,true,out bool deep);
                Check(deep == (Math.Abs(pick.Goal)>=2.52f) && longer.Leg == pick.Leg &&
                    longer.Step == (deep && pick.Step==2 ? 4 : pick.Step), "phase preserved");
                float curve = 0;
                for (int j=0;j<4;j++) curve += longer.HeadingChange(longer.Goal,curve,deep);
                if (deep) Check(Math.Abs(curve-longer.Goal)<.001f && Math.Abs(curve)<2.97f, "deep heading");
                pick.ExtendTurn(4,sign,-sign*4,4,1,.01f,0,true,out bool reverse);
                Check(!reverse,"no reversed turn");
                if(pick.Step==2)
                    Check(pick.ChooseKnee(2,4,stance,0,66,55,true,-12).Step==3 &&
                        pick.ChooseKnee(2,4,stance,0,66,55,true,12).Step==2,"position changes load choice");
                var earlier = pick.ChooseKnee(2,4,stance,0,38f,93f,true);
                var later = pick.ChooseKnee(2,4,stance,0,93f,38f,true);
                Check(earlier.Leg == stance && earlier.Step == 2 &&
                    later.Leg == -stance && later.Step == 3, "choose straighter support");
                Check(pick.ChooseKnee(2,4,stance,1,93f,38f,true).Leg == pick.Leg &&
                    pick.ChooseKnee(2,4,stance,0,93f,38f,false).Leg == pick.Leg &&
                    pick.ChooseKnee(2,4,stance,0,93f,-1f,true).Leg == pick.Leg &&
                    pick.ChooseKnee(2,4,stance,0,75f,61f,true).Leg == pick.Leg, "injury, time and geometry guards");
                Check(StumblePlan.KneeGoal(40f)==1.75f && StumblePlan.KneeGoal(90f)>2 &&
                    StumblePlan.KneeGoal(130f)==2.09f, "adaptive bend cap");
                if (seed >= 1000) continue;
                foreach (float dt in new[]{.01f, 1f/60, .02f, 1f/30})
                foreach (float tempo in new[]{1f, 1.2f, 1.4f})
                {
                    float yaw = 0, rate = 0;
                    float hips=0, chest=0, vr=0, vc=0;
                    float direction=Math.Sign(all.Goal), cadence=1+.55f*(tempo-1);
                    Check(all.SupportedDrive(0,8,.25f,cadence,dt,0,.4f,1,true)==0, "collision guard");
                    Check(all.SupportedDrive(0,0,.25f,cadence,dt,0,.4f,0,false)==
                        all.Drive(0,0,.25f,cadence,dt), "previous fall drive");
                    for (float age = 0; age < 1.2f; age += dt)
                    {
                        float lead=direction * Math.Clamp(.8f * (all.Goal-hips)*direction,0f,.78f);
                        float dh=all.SupportedDrive(hips,vr,age,cadence,dt,chest-hips,lead,1,false);
                        float dc=all.SupportedDrive(chest,vc,age,cadence,dt,chest-hips,lead,1,true);
                        Check(Math.Abs(dh)<=92*dt+.0001f && Math.Abs(dc)<=104*dt+.0001f, "capped drive");
                        vr+=dh; vc+=dc; hips+=vr*dt; chest+=vc*dt;
                        Check(Math.Abs(vc)<=6.751f && Math.Abs(vr)<=6.751f &&
                            Math.Abs(chest-hips)<.86f, "bounded independent turns");
                        float dv = all.Drive(yaw,rate,age,1+.55f*(tempo-1),dt);
                        Check(Math.Abs(dv) <= 52*dt, "impulse cap");
                        rate += dv;
                        yaw += rate*dt;
                        Check(float.IsFinite(yaw) && yaw*all.Goal >= 0 && Math.Abs(rate) <= 6.29f, "finite / bounded");
                    }
                    Check(Math.Abs(hips-all.Goal)<.10f && Math.Abs(chest-all.Goal)<.10f, "converge together");
                    Check(Math.Abs(yaw-all.Goal) < .09f, "free yaw response");
                }
            }
            Check(Math.Abs(turns - 40000) < 800 && Math.Abs(buckles - 30000) < 800 &&
                Math.Abs(combined - 12000) < 600 && large > 0, "distribution");
            Console.WriteLine($"PASS 100000 plans, turns={turns}, >90deg targets={large}, buckles={buckles}, both={combined}, 12000 free yaw runs");
        }
    }
}
