// Local integration checks. Deliberately minimal rigid body and floor test doubles.
using System;
using UnityEngine;
namespace UnityEngine
{
    internal struct Vector3(float X, float Y, float Z)
    {
        public float x=X,y=Y,z=Z;
        public static Vector3 up=>new(0,1,0);
        public static Vector3 zero=>default;
        public static Vector3 operator*(Vector3 a,float b)=>new(a.x*b,a.y*b,a.z*b);
        public static Vector3 operator+(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator-(Vector3 a)=>a*(-1);
        public static Vector3 operator-(Vector3 a,Vector3 b)=>a+(-b);
        public static Vector3 Cross(Vector3 a,Vector3 b)=>new(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);
        public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
        public float sqrMagnitude=>Dot(this,this);
        public float magnitude=>MathF.Sqrt(sqrMagnitude);
        public Vector3 normalized=>magnitude>0 ? this*(1/magnitude) : default;
        public void Normalize()=>this=normalized;
    }
    internal static class Mathf
    {
        internal const float Rad2Deg=180/MathF.PI;
        internal static float Atan2(float a,float b)=>MathF.Atan2(a,b);
        internal static float Abs(float x)=>Math.Abs(x);
        internal static float Cos(float x)=>MathF.Cos(x);
        internal static float Sin(float x)=>MathF.Sin(x);
        internal static float Clamp(float x,float a,float b)=>Math.Clamp(x,a,b);
    }
    internal enum ForceMode { Impulse,VelocityChange }
    internal class Rigidbody
    {
        public Vector3 linearVelocity=default;
        public Vector3 angularVelocity, worldCenterOfMass, position, impulse;
        public float mass=3, yaw=0;
        public bool isKinematic=false;
        public void AddTorque(Vector3 v, ForceMode mode)=>angularVelocity+=v;
        public void AddForce(Vector3 v, ForceMode mode)=>impulse+=v;
    }
}
namespace AgonyMotion
{
    internal enum EBodyPart { Chest,Stomach,Head,LeftArm,RightArm,LeftLeg,RightLeg }
    internal static class Plugin
    {
        internal const float StandardTempo=1.2f, MaxTempo=1.4f;
        internal record Setting<T>(T Value);
        internal static Setting<float> TurnChance=new(100), TurnStrength=new(2), CollapseChance=new(100), Twist=new(1);
        internal static Setting<bool> Diagnostics=new(true);
    }
    internal sealed partial class Motion
    {
        private class Bank
        {
            public void Axes(Rigidbody b,out Vector3 right,out Vector3 up,out Vector3 front)
            {
                right=new(MathF.Cos(b.yaw),0,-MathF.Sin(b.yaw));up=Vector3.up;front=Vector3.Cross(right,up);
            }
        }
        private class Segment(Region part,int side,Rigidbody b)
        {
            public bool Detached=false;
            public Region Part=part;
            public int Side=side,Upstream=-1;
            public Rigidbody Body=b, Parent=null;
        }
        private float _duration=8f,_naturalPeriod=.185f,_peakSlip=.019f,_grade=0,_crossSlope=0;
        private int _transfers=1,_shortSteps=0;
        private Vector3 _swingFrom=default;
        private float _imbalance=0,_footReach=.3f,_swingFloor=0,_landingY=0,_liftStart=0;
        private float HipDrop()=>.92f-_pelvis.worldCenterOfMass.y;
        private int _leftShin=-1, _rightShin=4;
        private float _stepPeriod=.19f;
        private uint _seed=3686326015;
        private int _softSide=1,_weakLeg=0,_leadLeg=-1,_stepCount=4,_strideIndex=0,_swingSide=-1,_length=5,_chestIndex=0;
        private float _motionSpeed=.80f,_distance=1,_along=-1,_across=0,_control=1,_stepRate=1.22f,_tempo=1.4f,_stepPhase=.78f,_strideTime=.5f;
        private bool _canFall=true,_forwardFall=true,_striding=true,_directed=true,_supported=true,_shuffle=false,_backStep=true;
        private string _exit="buckle";
        private Rhythm _rhythm=new(1,EBodyPart.Head);
        private Bank _hipBank=new(),_chestBank=new();
        private Vector3 _fallAxis,_facingAtHit,_origin,_stancePoint=default,_heading=new(0,0,-1),_lateral=new(-1,0,0),_bodySide;
        private Rigidbody _torso=new(){worldCenterOfMass=new(0,1.35f,0)},_pelvis=new(){worldCenterOfMass=new(0,.92f,0)};
        private Segment[] _segments;
        bool Surface(Vector3 p,out float floor,out Vector3 normal){floor=0;normal=Vector3.up;return true;}
        bool BrokenChain()=>_segments[0].Detached;
        void ReadSlope(Vector3 n){}
        static void Check(bool success,string msg){if(!success)throw new Exception(msg);}
        void Test(bool blocked)
        {
            _segments=[new(Region.Spine,0,_torso),new(Region.Shoulder,1,new(){worldCenterOfMass=new(.3f,1.2f,0)}),
                new(Region.Elbow,-1,new(){worldCenterOfMass=new(-.4f,1.1f,.2f)}),
                new(Region.Hip,1,new(){position=new(.11f,.9f,0),worldCenterOfMass=new(.14f,.7f,0)}),
                new(Region.Knee,1,new(){position=new(.11f,.5f,0),worldCenterOfMass=new(.11f,.5f,-.2f)})];
            _segments[4].Upstream=3;_segments[4].Parent=_segments[3].Body;
            PlanStumble();BeginTurnTracking();
            Check(Math.Abs(_stumble.Goal)>1.57 && _stumble.Step>=2,"plan");
            Check(!BuckleStance(3.2f,.019f),"no instant buckle");
            SteerStumble(.03f,1f/60,3.2f);
            float dir=-Math.Sign(_stumble.Goal);
            _pelvis.yaw=.19f*dir;_torso.yaw=.32f*dir;
            MeasureTurn(.08f);
            Check(_stumble.Goal*dir>0 && Math.Abs(_chestYaw-.32f*dir)<.001f,"direction & chest");
            CurveStride(1);
            Check(dir*_pathYaw>.18f && _arc*dir>0,"pivot");
            _strideIndex=_stumble.Step;_swingSide=-_stumble.Leg;
            Check(BuckleStance(3.2f,.5f),"late buckle");
            SampleFall(.5f);
            Check(Math.Abs(_rightFlex-90)<.01f,"knee flex");
            _striding=false;
            if(blocked) _exit="lostFloor";
            ContinueTurn(.52f,1f/60,3.2f);
            Check(blocked ? _carryTurn==0 : _carryTurn>.99f,"carry");
            Vector3 sum=_torso.impulse+_pelvis.impulse;
            for(int i=1;i<_length;i++)sum+=_segments[i].Body.impulse;
            Check(sum.magnitude<.0001f,"momentum");
            _torso.worldCenterOfMass=new(0,.28f,.3f);
            ContinueTurn(.56f,1f/60,3.2f);
            Check(_carryTurn==0,"contact");
            _torso.worldCenterOfMass=new(0,1.25f,0);
            ContinueTurn(.59f,1f/60,3.2f);
            Check(_carryTurn==0,"no restart");
            _directed=false;_headResponse=true;_flinch=StumblePlan.Flinch(.11f);
            Pose p=new(.6f);
            Check(_headResponse && HeadResponse(Region.Knee,HeadSide,p).Bend>1.5f &&
                HeadResponse(Region.Knee,-HeadSide,p).Bend<.4f,"head stationary");
            _directed=true;
            Check(HeadResponse(Region.Knee,HeadSide,p).Bend==p.Bend,"preserve stride");
        }
        private void TestKneeChoice()
        {
            _strideIndex = 2;
            _stepPhase = .12f;
            _strideTime = 1.20f;
            _swingSide = _leadLeg = -1;
            _leftShin = 2; _rightShin = 4;
            _segments=[new(Region.Spine,0,_torso),
                new(Region.Hip,-1,new(){position=new(-.11f,.9f,0)}),
                new(Region.Knee,-1,new(){position=new(-.11f,.5f,0),worldCenterOfMass=new(-.11f,.3f,-.1f)}),
                new(Region.Hip,1,new(){position=new(.11f,.9f,0)}),
                new(Region.Knee,1,new(){position=new(.11f,.5f,0),worldCenterOfMass=new(.11f,.5f,-.2f)})];
            _segments[2].Upstream=1; _segments[2].Parent=_segments[1].Body;
            _segments[4].Upstream=3; _segments[4].Parent=_segments[3].Body;
            for (_seed=1; _seed<100; _seed++) {PlanStumble(); if (_stumble.Step==2) break;}
            Check(_stumble.Step==2,"fixture");
            Plugin.Diagnostics=new(false);
            _supported=false;
            Check(!BuckleStance(3.2f,.41f) && !_kneeChosen,"no knee selection in air");
            _supported=true;
            Check(!BuckleStance(3.2f,.42f) && _kneeSwitched && _stumble.Step==3 &&
                _stumble.Leg==-1 && _supportFlex>89f && _otherFlex<27f, "switch with log off");
            _stepPhase=.9f;
            Check(!BuckleStance(3.2f,.56f),"no buckle on old side");
            _strideIndex=3; _swingSide=1;
            Check(BuckleStance(3.2f,.74f),"new side carries weight");
            Plugin.Diagnostics=new(true);
        }
        private void TestRecovery(bool log)
        {
            Plugin.Diagnostics=new(log);
            Plugin.Twist=new(3);
            // 1.4.2 trial #8, second exchange. The angular rate is estimated
            // from two samples. This is a controller test, not a Unity replay.
            _seed=223694863; _motionSpeed=1.99f; _along=-.79f; _across=.61f;
            _strideTime=1.2f; _softSide=1;
            PlanStumble();
            _stumble=_stumble.Follow(-1);
            Check(_stumble.Step==2 && _stumble.Leg==1,"trial plan");
            _turnStarted=true; _lastRight=new(1,0,0);
            _hipYaw=-60.7f/Mathf.Rad2Deg;
            _pelvis.angularVelocity=new(0,-4.86f,0);
            _pelvis.worldCenterOfMass=new(.1f,.862f,0);
            _strideIndex=2; _stepPhase=.01f;
            _peakSlip=.09f; PreparePivot(2,.376f);
            Check(!_deep && _stepCount==4,"slipping pivot");
            _peakSlip=.019f; PreparePivot(2,.92f);
            Check(!_deep && _stepCount==4,"insufficient time");
            _weakLeg=1; PreparePivot(2,.376f);
            Check(!_deep && _stepCount==4,"preserve injury");
            _weakLeg=0; PreparePivot(2,.376f);
            Check(_deep && _stepCount==5 && _stumble.Step==4 && _stumble.Leg==1 &&
                TurningOnFoot && Math.Abs(_stumble.Goal)<2.97f,"extend supported rotation");
            Vector3 tangent=PivotVelocity();
            Check(tangent.z>0 && tangent.magnitude<=1 && _pivotLoad>0,"tangent");
            _supported=false;
            Check(!TurningOnFoot && PivotVelocity().sqrMagnitude==0,"no air pivot");
            _supported=true; _swingFrom=new(-.18f,0,0);
            Check(SupportBias()>0,"ankle under load");
            _swingFrom=new(.1f,0,0);
            Check(SupportBias()<0,"other ankle nearer");
            float rise=.2f,length=.4f,move=.8f;
            SwingProfile(ref rise, ref length, ref move);
            Check(rise==.2f && length==.4f && move==.8f,"original swing");
            _strideIndex=4; _landingY=.15f; TrailFoot();
            Check(_swingLag==0,"no trailing on stairs");
            _landingY=0; TrailFoot();
            Check(_swingLag>0 && _swingLag<=.5f,"trailing");
            SwingProfile(ref rise, ref length, ref move);
            Check(rise>.05f && rise<.2f && length<.4f && move>.8f && move<1f,"delayed skim");
            _stepPhase=.62f; _imbalance=.8f; _control=.6f;
            _pelvis.linearVelocity=new(0,-1.4f,0);
            Check(!LosingStep(.01f,.09f),"reserve planned knee");
            _strideIndex=3;
            Check(LosingStep(.01f,.09f) && !LosingStep(.01f,0),"interrupted swing");
            _cutStep=true; _striding=false; _strideTime=.65f;
            float power=1; TransitionPower(Region.Knee,_swingSide,.65f,ref power);
            Check(power<.35f,"release in air");
            _cutStep=false;
            _segments=[new(Region.Spine,0,_torso),new(Region.Hip,1,new(){position=new(.11f,.9f,0)}),
                new(Region.Knee,1,new(){position=new(.11f,.5f,0),worldCenterOfMass=new(.11f,.3f,-.1f)})];
            _segments=[.._segments,new(Region.Hip,-1,new(){position=new(-.11f,.9f,0)}),
                new(Region.Knee,-1,new(){position=new(-.11f,.5f,0),worldCenterOfMass=new(-.11f,.3f,0)})];
            _length=5; _leftShin=4; _segments[4].Upstream=3; _segments[4].Parent=_segments[3].Body;
            _rightShin=2; _segments[2].Upstream=1; _segments[2].Parent=_segments[1].Body;
            _buckle=1; _flexAtLoad=26; AssistFold(.66f);
            Check(_foldAssist>.9f,"knee assistance");
            _segments[2].Body.worldCenterOfMass=new(.11f,.5f,-.2f);
            AssistFold(.68f);
            Check(_foldAssist==0,"stop when flexed");
            _stepHipYaw=-2.3f; _swingSide=-1;
            _rhythm.Observe(1.1f,.3f,.6f,0,0); ContactBlend(1.1f);
            Check(!_landingRead,"no release in air");
            _pelvis.worldCenterOfMass=new(0,.19f,0);
            ContactBlend(1.14f); ContactBlend(1.22f);
            Check(_coast>0 && _asymmetry>0 && _lateLeg==1,"contact coast");
            float a=1,b=1;
            TransitionPower(Region.Knee,_lateLeg,1.22f,ref a);
            TransitionPower(Region.Knee,-_lateLeg,1.22f,ref b);
            Check(a<b && b==1,"unequal release");
            _pelvis.angularVelocity=new(0,2,0);
            ContactBlend(1.23f);
            Check(_coast==0,"no forced reversal");
            ContactBlend(1.7f);
            Check(_coast==0 && _asymmetry==0,"original ground response");
            Plugin.Diagnostics=new(true); Plugin.Twist=new(1);
        }

        private float _start=0, _created=0, _shock=.55f;
        private int _hurtArm=0;
        private void TestImpulse()
        {
            _segments=[new(Region.Spine,0,_torso)];
            _rawImpulse=0;
            Vector3 direction=new(0,0,1);
            _pushSetting=0;
            QueueImpact(direction,50,0); ApplyImpact(.01f,3.2f);
            Check(_torso.impulse.sqrMagnitude==0,"zero push");
            _pushSetting=1;
            QueueImpact(direction,0,0); ApplyImpact(.01f,3.2f);
            Check(_torso.impulse.sqrMagnitude==0,"no hit");
            QueueImpact(direction,50,0); ApplyImpact(.01f,3.2f);
            float once=_torso.impulse.z;
            ApplyImpact(.02f,3.2f);
            Check(once>.75f && once<1.24f && _torso.impulse.z==once,"single directed kick");
            _torso.linearVelocity=direction*5;
            QueueImpact(direction,50,0); ApplyImpact(.04f,3.2f);
            Check(_torso.impulse.z==once,"speed guard");
            _torso.linearVelocity=default;
            _torso.isKinematic=true;
            QueueImpact(direction,50,0); ApplyImpact(.01f,3.2f);
            _torso.isKinematic=false; ApplyImpact(.04f,3.2f);
            Check(_torso.impulse.z==once*2,"wait for active chest");
            _torso.impulse=direction*once;
            _start=.2f; QueueImpact(direction,50,0); ApplyImpact(.01f,3.2f);
            Check(_torso.impulse.z==once,"no delayed kick");
        }

        private void TestTumble(int side, bool blocked)
        {
            _segments=[new(Region.Spine,0,_torso)];
            _striding=false; _tryTumble=true;
            _lastRight=new(1,0,0); _exit=blocked ? "edge" : "buckle";
            _pelvis.linearVelocity=_torso.linearVelocity=new(0,0,side);
            Tumble(_strideTime+.01f,.016f,3.2f);
            if(blocked) { Check(!_tumbling && _pitchSide==0,"edge guard"); return; }
            Check(_tumbling && _rollEnd=="active" && _pitchSide==side && _pelvis.angularVelocity.x*side>0 &&
                _torso.impulse.z*side>0,"tumble direction");
            Check((_pelvis.impulse+_torso.impulse).sqrMagnitude<1e-8f,"no lift");
            _pelvis.worldCenterOfMass=new(0,.35f,0); _torso.worldCenterOfMass=new(0,.29f,side*.4f);
            Tumble(_strideTime+.14f,.016f,3.2f);
            Check(_foldRoll>.9f && TuckRoll(Region.Hip,1,new(0)).Bend>1.3f,"contact tuck");
            Check(_inversion>.05f && _maxPitch>1.57f,"monitor pitch");
            _torso.worldCenterOfMass=new(0,.12f,side*.08f);
            Tumble(_strideTime+.25f,.016f,3.2f);
            Check(!_tumbling && _rollEnd=="inverted" && _foldRoll==0,"release inversion");
            _torso.worldCenterOfMass=new(0,.8f,0);
            Tumble(_strideTime+.3f,.016f,3.2f);
            Check(!_tumbling,"one attempt");
        }

        private void TestPivot151()
        {
            _seed=223694863; _motionSpeed=1.99f; _strideTime=1.2f; _shortSteps=1;
            PlanStumble(); _stumble=_stumble.Follow(1);
            _turnStarted=true; _lastRight=new(1,0,0); _hipYaw=.51f;
            _pelvis.angularVelocity=new(0,3,0);
            var delay=_stumble.LateSupport(2,4,1,0,.51f,3,46,43,true);
            Check(!_lateSupport && delay.Step==3 && delay.Leg==-1 &&
                _stumble.LateSupport(2,4,1,1,.51f,3,46,43,true).Leg==1 &&
                _stumble.LateSupport(2,4,1,0,.51f,3,46,104,true).Leg==1,"4th support");
            PreparePivot(2,.36f);
            Check(_deep && _stepCount==5,"29 degrees after short first step");
            _strideIndex=1; _stepPhase=.52f; _control=.7f; _imbalance=.53f;
            _pelvis.linearVelocity=new(0,-.8f,0);
            Check(LosingStep(.07f,.06f),"early interrupted step");
            _pelvis.linearVelocity=default;
            Check(!LosingStep(.07f,.06f),"stable stride");
            _strideIndex=4; _stepPhase=.01f; _deep=false;
            TrailFoot(); Check(_swingLag>.32f && _swingLag<=.54f,"stronger trailing");
        }

        private static void TestDynamics()
        {
            new Motion().TestImpulse();
            new Motion().TestPivot151();
            foreach(int sign in new[]{-1,1}) foreach(bool blocked in new[]{true,false})
                new Motion().TestTumble(sign,blocked);
            Check(Dynamics.PitchSide(.1f,1,0,0)==0 && Dynamics.PitchSide(2,-2,.5f,0)==0 &&
                Dynamics.PitchGain(.3f,1,8)==0 && Dynamics.PitchGain(.8f,1,0)==0,"pitch protection");
            Check(Dynamics.Sink(102,110,.06f,.15f,1)>.9f && Dynamics.Sink(104,110,.32f,0,1)==0 &&
                Dynamics.Sink(104,110,0,2,1)==0 && Dynamics.Sink(104,39,0,0,1)==0,"both knees loaded");
            float previous=0;
            for(int i=0;i<=100;i++)
            {
                float j=Dynamics.LocalImpulse(70,3,.6f,.01f*i);
                Check(j>=previous && j<=2.341f && (i!=0 || j==0),"local impulse");
                previous=j;
            }
            Check(Dynamics.LocalImpulse(.2f,3,1,1)<=.2f && Dynamics.LocalImpulse(60,0,1,1)==0,"bone guards");
            for(uint s=1;s<=100;s++)
            {
                Rhythm r=new(s,EBodyPart.Chest);
                r.Advance(.4f,8,.5f,1.4f);
                Check(r.Contraction==0,"standing");
                r.Observe(.95f,.3f,.6f,0,0);
                float peak=0;
                for(int k=0;k<440;k++)
                {
                    r.Advance(.95f+k/60f,8,.5f,1.4f);
                    float w=r.Contraction*Math.Min(1,3.2f*r.Effort);
                    Check(w>=0 && w<=1,"pulse bounds");
                    peak=Math.Max(peak,w);
                    Pose p=new(.6f);
                    Check(r.Emphasize(Region.Spine,1,p,0).Bend==p.Bend &&
                        r.Emphasize(Region.Spine,1,p,w*2).Bend<=1.09f,"ground control");
                }
                Check(peak>.6f && r.Contraction==0,"active contractions with final release");
            }
            Console.WriteLine("PASS 1.5.1 pivot, transfer, release, hit limits, bidirectional pitch and 100 contraction cycles");
        }

        internal static void TestControllers(){
            TestDynamics();
            new Motion().TestRecovery(true);new Motion().TestRecovery(false);
            Console.WriteLine("PASS support, lag, interruption, fold and contact with diagnostics on/off");
            new Motion().TestKneeChoice();new Motion().Test(false);new Motion().Test(true);Console.WriteLine("PASS controller integration, sampled pose, support loss, no contact restart, stationary head response");}
    }
}

