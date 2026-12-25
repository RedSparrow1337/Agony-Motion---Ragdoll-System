// Stand-ins for exercising the real plugin hooks and physics controller outside EFT.
// The integration checks test lifecycle and impulse balance, not a Unity simulation.
using System;
using System.Collections.Generic;
using System.Reflection;
using AgonyMotion;
using UnityEngine;
using EFT;
using EFT.Interactive;
using EFT.Ballistics;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;

namespace UnityEngine {
 public struct Vector3 {
  public V v;
  public static Vector3 up=>V.UnitY;
  public static Vector3 zero=>V.Zero;
  public Vector3(float x,float y,float z){v=new V(x,y,z);}
  public float magnitude=>v.Length();
  public float x=>v.X; public float y=>v.Y; public float z=>v.Z;
  public float sqrMagnitude=> v.LengthSquared();
  public Vector3 normalized=>new(){v=V.Normalize(v)};
  public void Normalize(){v=V.Normalize(v);}
  public static implicit operator Vector3(V v)=>new(){v=v};
  public static Vector3 operator+(Vector3 a,Vector3 b)=>a.v+b.v;
  public static Vector3 operator-(Vector3 a,Vector3 b)=>a.v-b.v;
  public static Vector3 operator-(Vector3 a)=>-a.v;
  public static Vector3 operator*(Vector3 a,float f)=>a.v*f;
  public static Vector3 Cross(Vector3 a,Vector3 b)=>V.Cross(a.v,b.v);
  public static float Dot(Vector3 a,Vector3 b)=>V.Dot(a.v,b.v);
  public static Vector3 ProjectOnPlane(Vector3 a,Vector3 n)=>a.v-n.v*Dot(a,n);
 }
 public struct Quaternion {
  public Q q;
  public float x=>q.X; public float y=>q.Y; public float z=>q.Z; public float w=>q.W;
  public static implicit operator Quaternion(Q q)=>new(){q=q};
  public static Quaternion Inverse(Quaternion a)=>Q.Inverse(a.q);
  public static Vector3 operator*(Quaternion a,Vector3 v)=>V.Transform(v.v,a.q);
  public static Quaternion operator*(Quaternion a,Quaternion b)=>a.q*b.q;
 }
 public static class Mathf {
  public static float Clamp(float x,float a,float b)=>Math.Clamp(x,a,b);
  public static float Sqrt(float x)=>MathF.Sqrt(x);
  public static float Max(float a,float b)=>Math.Max(a,b);
  public static float Atan2(float a,float b)=>MathF.Atan2(a,b);
  public static float Abs(float a)=>Math.Abs(a);
 }
 public static class Time {public static float time,fixedDeltaTime=0.02f;public static int frameCount;}
 public enum ForceMode {Impulse,VelocityChange}
 public static class Application {public static bool isPlaying=true;}
 public static class Object {public static void Destroy(GameObject o){} public static void DestroyImmediate(GameObject o){}}
 public enum QueryTriggerInteraction {Ignore}
 public enum ConfigurableJointMotion {Free, Locked}
 public class Collider {public Transform transform=new();}
 public struct RaycastHit {public Collider collider;public Rigidbody rigidbody;public Vector3 normal,point;public float distance;}
 public static class Physics {
  public const int DefaultRaycastLayers=1;
  public static bool Floor=true;
  public static int RaycastNonAlloc(Vector3 o,Vector3 d,RaycastHit[] hits,float length,int mask,QueryTriggerInteraction q){
   if(!Floor)return 0;
   hits[0]=new RaycastHit{normal=V.UnitY,point=new V(o.x,-.82f,o.z),distance=.3f,collider=new Collider()};
   return 1;
  }
 }
 public class Transform {
  public string name=""; public Vector3 position;
  public Transform[] Children=Array.Empty<Transform>();public int childCount=>Children.Length;
  public Transform GetChild(int i)=>Children[i];
  public bool IsChildOf(Transform t)=>false;public Vector3 InverseTransformPoint(Vector3 p)=>p-position;
 public Vector3 up=V.UnitY,right=V.UnitX,forward=V.UnitZ;}
 public class GameObject {
  public GameObject(string n=""){} public Transform transform=new();
  readonly Dictionary<Type,Component> objects=new();
  public T AddComponent<T>() where T:Component,new(){var c=new T{gameObject=this};objects.Add(typeof(T),c);return c;}
  public T Find<T>() where T:Component {
   foreach(var c in objects.Values)if(c is T item)return item;
   return null;
  }
 }
 public class Component {
  public GameObject gameObject;public Transform transform=new();
  public string name;public int GetInstanceID()=>GetHashCode();
  public T GetComponent<T>() where T:Component =>gameObject.Find<T>();
  public T GetComponentInParent<T>() where T:Component=>GetComponent<T>();
  public bool TryGetComponent<T>(out T t) where T:Component {t=GetComponent<T>();return t!=null;}
 }
 public class MonoBehaviour:Component {
  public bool isActiveAndEnabled=true;
  public void StartCoroutine(System.Collections.IEnumerator routine){while(routine.MoveNext()){}}
  public static void Destroy(MonoBehaviour m){m.isActiveAndEnabled=false;}
 }
 public class Rigidbody:Component {
  public Vector3 position,velocity,angularVelocity,inertiaTensor=new V(.08f,.1f,.02f);
  public Quaternion rotation=Q.Identity,inertiaTensorRotation=Q.Identity;
  public Vector3 offset;
  public Vector3 worldCenterOfMass=>position+offset;
  public bool useGravity; public bool isKinematic; public int wakes; public void WakeUp(){wakes++;}
  public V received,roll,linear,drive;
  public float mass=1.75f;
  public void AddTorque(Vector3 impulse, ForceMode mode){
   if(mode==ForceMode.VelocityChange)roll+=impulse.v;else received+=impulse.v;
  }
  public void AddForceAtPosition(Vector3 impulse,Vector3 position, ForceMode mode){linear+=impulse.v;}
  public void AddForce(Vector3 impulse,ForceMode mode){linear+=impulse.v;if(mode==ForceMode.VelocityChange)drive+=impulse.v;}
 }
 public class Joint:Component {public Rigidbody connectedBody;}
 public class CharacterJoint:Joint { public float projectionDistance=.1f; }
 public struct JointDrive {public float positionSpring,positionDamper,maximumForce;}
 public class ConfigurableJoint:Joint {public JointDrive xDrive,zDrive;public Vector3 anchor,connectedAnchor;public bool autoConfigureConnectedAnchor;public ConfigurableJointMotion xMotion,yMotion,zMotion,angularXMotion,angularYMotion,angularZMotion; public float projectionDistance=.1f; }
}
public class EFTHardSettings {public static EFTHardSettings Instance=new();public float HIT_FORCE=100f;}
public enum EBodyPartColliderType {None,HeadCommon,RibcageUp,Pelvis,LeftUpperArm,LeftForearm,RightUpperArm,RightForearm,LeftThigh,LeftCalf,RightThigh,RightCalf,ParietalHead,BackHead,Ears,Eyes,Jaw,NeckFront,NeckBack,RightSideChestUp,LeftSideChestUp,SpineTop,SpineDown,PelvisBack,RightSideChestDown,LeftSideChestDown,RibcageLow}
public enum EBodyPart { Head, Chest, Stomach, LeftArm, RightArm, LeftLeg, RightLeg, Common }
public class BodyPartCollider:Component {
 public EFT.Player Player;
 public void ApplyHit(DamageInfo info,ShotId shotID){}
}
namespace EFT.Ballistics {
 public struct DamageInfo {public float Damage;public EBodyPartColliderType BodyPartColliderType; public Vector3 HitPoint,Direction; public EFT.InventoryLogic.Item Weapon;  public EDamageType DamageType;public bool IsForwardHit;public Bridge Player; }
 public struct ShotId {public string _ammoId; public int _fragmentIndex;}
 public class Bridge {public EFT.Player iPlayer;}
}
namespace EFT {
 public enum EDamageType {Bullet,Explosion}
 public class Bone {public Transform Original=new();}
 public class Bones {public Bone Pelvis=new(),LeftThigh1=new(),RightThigh1=new();}
 public class Health {public bool IsAlive=true;}
 public class Player:Component { public Vector3 Velocity; public Bones PlayerBones=new(); public Health HealthController=new();public void LateUpdate(){} public EDamageType LastDamageType; public void ApplyCorpseImpulse(){} public bool IsAI=true, IsYourPlayer; public EBodyPart LastDamagedBodyPart=EBodyPart.Chest;}
 public class RigidbodySpawner:Component {public Rigidbody Rigidbody;}
}
namespace EFT.InventoryLogic {public class Item{} public class Weapon:Item{public string WeapClass;}public class Shotgun:Weapon{}}
namespace EFT.Interactive {
 public class Corpse:Component {public CorpseRagdoll Ragdoll=new();public void TryToCreateRagdoll(bool x){}}
 public class CorpseRagdoll {public Vector3 _impulseDirection;public bool _hasImpulse;public float _impulseThrust;public RigidbodySpawner _impulseRigidbodySpawner;public RigidbodySpawner[] _rigidbodySpawners; public bool _isPhysicsDone;public Func<bool,float,bool> _checkCorpseIsStill=(s,e)=>s||e>=15;}
}
namespace EFT.AssetsManager {public class PlayerRigidbodySleepHierarchy {
 public RigidbodySpawner RigidbodySpawner;public bool TryPutToSleep()=>true;
}}
namespace BepInEx.Bootstrap {
 public static class Chainloader {
  public static Dictionary<string,PluginInfo> PluginInfos=new();
 }
}
namespace BepInEx {
 public class PluginInfo {public BaseUnityPlugin Instance;}
 public class TestManager:BaseUnityPlugin {
  public bool DisplayingWindow {get;set;}=true;
  public int Rebuilt;
  public void BuildSettingList(){Rebuilt++;}
 }
 public class BaseUnityPlugin:MonoBehaviour {public Logging.ManualLogSource Logger=new();public Configuration.ConfigFile Config=new();}
 public class BepInPlugin:Attribute {public BepInPlugin(string a,string b,string c){}}
}
namespace BepInEx.Configuration {
 public class ConfigEntry<T> {
  public event EventHandler SettingChanged;
  private T _value;
  public T Value {get=>_value;set{_value=value;SettingChanged?.Invoke(this,EventArgs.Empty);}}
 }
 public class ConfigFile {
  public Dictionary<string,ConfigDescription> Descriptions=new();
  public ConfigEntry<T> Bind<T>(string a,string b,T v,object d){
   Descriptions.Add(a+"/"+b,d as ConfigDescription??new ConfigDescription((string)d,null));
   return new(){Value=v};
  }
 }
 public class ConfigDescription {
  public object[] Tags;
  public ConfigDescription(string a,AcceptableValueBase b,params object[] tags){Tags=tags;}
 }
 public class AcceptableValueBase{}
 public class AcceptableValueRange<T>:AcceptableValueBase{public AcceptableValueRange(T a,T b){}}
}
namespace BepInEx.Logging {public class ManualLogSource {
 public List<string> Lines=new();
 public void LogInfo(string s){Lines.Add(s);}
 public void LogWarning(string s){Lines.Add(s);}
 public void LogError(string s){throw new Exception(s);}
}}
namespace HarmonyLib {
 public class Harmony {public Harmony(string s){} public void PatchAll(Assembly a){} public void UnpatchSelf(){}}
 public class HarmonyPatch:Attribute{public HarmonyPatch(Type t,string n,Type[] args=null){}}
 public class HarmonyPostfix:Attribute{} public class HarmonyPrefix:Attribute{}
 public class HarmonyPriority:Attribute{public HarmonyPriority(int p){}}
 public static class Priority{public const int Last=0;}
}

static class Smoke {
 static void Check(bool ok,string s){if(!ok)throw new Exception(s);}
 static void Call(Type t,string n,object target,params object[] args)=>
  t.GetMethod(n,BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static).Invoke(target,args);
 static Corpse Create(bool ai=true,bool local=false,bool start=true) {
  GameObject go=new();
  var p=go.AddComponent<Player>();p.IsAI=ai;p.IsYourPlayer=local;
  var c=go.AddComponent<Corpse>();
  var root=go.AddComponent<Rigidbody>();root.name="Base HumanPelvis";
  var s=new GameObject();var arm=s.AddComponent<Rigidbody>();arm.name="Base HumanLForearm1";
  s.AddComponent<CharacterJoint>().connectedBody=root;
  c.Ragdoll._rigidbodySpawners=new[]{new RigidbodySpawner{Rigidbody=root},new RigidbodySpawner{Rigidbody=arm}};
  if(start)Call(typeof(NewBody),"After",null,c);
  return c;
 }
 static void TestRig(bool interrupt=false,bool stumble=false,bool crouch=false,int sample=0){
  Time.time=0;
  GameObject go=new();
  go.AddComponent<Player>();
  var corpse=go.AddComponent<Corpse>();var bodies=new List<RigidbodySpawner>();
  Rigidbody JointBody(string n,Rigidbody parent,V position,V offset){
   var bone=new GameObject();
   var rb=bone.AddComponent<Rigidbody>(); rb.name="Base Human"+n;
   rb.position=position;rb.offset=offset;
   if(parent!=null)bone.AddComponent<Joint>().connectedBody=parent;
   bodies.Add(new RigidbodySpawner{Rigidbody=rb});
   return rb;
  }
  var pelvis=JointBody("Pelvis",null,V.Zero,V.Zero);
  var spine=JointBody("Spine2",pelvis,.14f*V.UnitY,.16f*V.UnitY);
  JointBody("Head",spine,.55f*V.UnitY,.12f*V.UnitY);
  foreach(int i in new[]{-1,1}){
   string name=i<0?"L":"R";V hip=i*.11f*V.UnitX;
   var leg=JointBody(name+"Thigh1",pelvis,hip,-.2f*V.UnitY);
   JointBody(name+"Calf",leg,hip-.4f*V.UnitY,-.2f*V.UnitY);
   var arm=JointBody(name+"Upperarm",spine,hip+.46f*V.UnitY,-.14f*V.UnitY);
   JointBody(name+"Forearm1",arm,hip+.18f*V.UnitY,.14f*V.UnitZ);
  }
  corpse.Ragdoll._rigidbodySpawners=bodies.ToArray();
  if(sample!=0){
   var bot=go.Find<Player>();
   bot.Velocity=sample==7 || sample==20?V.UnitX:sample==8?-V.UnitX:-V.UnitZ;
   var l=new Transform{name="Base HumanLFoot",position=new V(-.11f,-.8f,0f)};
   var r=new Transform{name="Base HumanRFoot",position=new V(.11f,-.8f,0f)};
   bot.PlayerBones.LeftThigh1.Original.Children=new[]{new Transform{name="Base HumanLCalf",Children=new[]{l}}};
   bot.PlayerBones.RightThigh1.Original.Children=new[]{new Transform{name="Base HumanRCalf",Children=new[]{r}}};
   Call(typeof(LiveGait),"After",null,bot);
   Time.time=.04f;
   if(sample==20){
    bodies[4].Rigidbody.position=new V(-.24f,-.4f,0f);
    bodies[8].Rigidbody.position=new V(.24f,-.4f,0f);
    l.position=new V(-.24f,-.8f,0f);r.position=new V(.24f,-.8f,0f);
   }else if(sample==21){
    bodies[8].Rigidbody.position=new V(.11f,-.4f,-.36f);
    r.position=new V(.11f,-.8f,-.36f);
   }else if(sample!=7 && sample!=8)r.position=new V(.11f,-.73f,-.075f);
   Call(typeof(LiveGait),"After",null,bot);
   if(sample==2)Time.time=.3f;
   Check(go.Find<Motion>()==null && pelvis.linear==V.Zero && spine.linear==V.Zero,
         "sampling a living bot must never create a driver or apply impulses");
  }
  if(crouch)bodies[4].Rigidbody.position=bodies[8].Rigidbody.position=V.Zero;
  Call(typeof(NewBody),"After",null,corpse);
  var m=corpse.GetComponent<Motion>();bool twist=false,bend=false,roll=false,reach=false;
  if(sample!=0){
   var flags=BindingFlags.NonPublic|BindingFlags.Instance;
   object Read(string n)=>typeof(Motion).GetField(n,flags).GetValue(m);
   if(sample==3)Physics.Floor=false;
   if(sample>=13){Plugin.Diagnostics.Value=true;Plugin.Log.Lines.Clear();}
   if(sample>=22){
    pelvis.velocity=spine.velocity=-3f*V.UnitZ;
    typeof(Motion).GetField("_seed",flags).SetValue(m,2u);
   }
   m.Bullet(V.Zero,-V.UnitZ,EBodyPartColliderType.SpineTop);
   Time.time+=.02f;Call(typeof(Motion),"FixedUpdate",m);
   float total=0;foreach(var spawner in bodies)total+=spawner.Rigidbody.mass;
   Check(Math.Abs(total-1.75f*bodies.Count)<.0001f,"preserve total mass");
   Check(Math.Abs((pelvis.mass+spine.mass)/total-.55f)<.0001f,"trunk share");
   if(sample==7 || sample==8){
    int lead=sample==7?1:-1;
    Check((bool)Read("_shuffle")&&(int)Read("_swingSide")==lead,"side step must open toward travel");
    var outer=bodies[lead>0?8:4].Rigidbody;
    var inner=bodies[lead>0?4:8].Rigidbody;
    void Move(Rigidbody leg,float x,float y,float phase){
     leg.position=new V(x*lead,-.4f+y,0);
     Time.time=.04f+(float)Read("_phaseStart")+phase*(float)Read("_stepPeriod");
     Call(typeof(Motion),"FixedUpdate",m);
    }
    Move(outer,.24f,.13f,.46f);
    Move(outer,.35f,0f,.94f);
    Check((int)Read("_swingSide")==-lead && (int)Read("_sideSteps")==1,"transfer after lateral landing");
    pelvis.position=lead*.19f*V.UnitX;
    Move(inner,.01f,.12f,.46f);
    Move(inner,.14f,0f,.94f);
    Check((int)Read("_sideSteps")==2 && (int)Read("_sidePairs")==1 && (int)Read("_stepPairs")==0,
          "out then in without crossing is one shuffle pair");
    m.StopForShot();
    Check(!(bool)Read("_supported"),"release lateral support on shot");
    foreach(var spawner in bodies)Check(spawner.Rigidbody.mass==1.75f,"restore mass on shot before settling");
   }else if(sample>=22){
    Check((int)Read("_stepCount")==4,"running budget allows four catches");
    Check((float)Read("_naturalPeriod")<=.215f,"fast transfer budget");
    int count=sample==22?4:sample==23?2:1;
    for(int n=0;n<count;n++){
     int sign=n%2==0?1:-1;
     Check((int)Read("_swingSide")==sign && (int)Read("_strideIndex")==n,"alternating run");
     var leg=bodies[sign==1?8:4].Rigidbody;
     void RunTick(float phase,float z,float lift){
      leg.position=new V(.11f*sign,-.4f+lift-(sign==1?.07f:0),z+(sign==1?.075f:0));
      Time.time=.04f+(float)Read("_phaseStart")+(phase-(float)Read("_liftStart"))*(float)Read("_stepPeriod");
      Call(typeof(Motion),"FixedUpdate",m);
     }
     pelvis.position=-.21f*n*V.UnitZ;
     spine.position=pelvis.position+V.UnitY*.14f;
     RunTick(.55f,-.21f*n,.12f);
     if(sample==24){m.StopForShot();break;}
     pelvis.position=-.21f*(n+1)*V.UnitZ;
     spine.position=pelvis.position+V.UnitY*.14f;
     if(sample==23 && n==1)pelvis.velocity=spine.velocity=V.Zero;
     RunTick(.94f,-.21f*(n+1),0f);
    }
    Check(!(bool)Read("_striding") && !(bool)Read("_supported"),"running stops and releases foot");
    Check((string)Read("_exit")==(sample==22?"complete":sample==23?"spent":"shot"),
          "run must stop on budget, lost momentum, or shot: "+Read("_exit"));
    if(sample==22){
     Check((int)Read("_clearSteps")==4 && (int)Read("_stepPairs")==3,"four distinct placements");
     Check(Time.time-.04f<.90f,"complete the four catches without a slow walk");
     Check(Plugin.Log.Lines.FindAll(x=>x.Contains("Gait:") && x.Contains("singleSupport=") &&
           x.Contains("swing=") && x.Contains("at=")).Count==4,"report transfer times");
    }
    Plugin.Diagnostics.Value=false;
   }else if(sample==21){
    Check((int)Read("_swingSide")==-1 && !(bool)Read("_carry"),"leave loaded leading heel in place");
    Plugin.Diagnostics.Value=false;
   }else if(sample==20){
    Check((int)Read("_swingSide")==-1,"close first from wide stance");
    void Side(int index,float x,float y,float phase){
     bodies[index].Rigidbody.position=new V(x,y-.4f,0f);
     Time.time=.04f+(float)Read("_phaseStart")+phase*(float)Read("_stepPeriod");
     Call(typeof(Motion),"FixedUpdate",m);
    }
    Side(4,-.14f,.12f,.46f);
    Side(4,.05f,0f,.94f);
    pelvis.position=V.UnitX*.16f;
    Side(8,.32f,.11f,.46f);
    Side(8,.49f,0f,.94f);
    Check((int)Read("_sideSteps")==2 && (int)Read("_closeOpenPairs")==1 && (int)Read("_sidePairs")==0,
          "close then open is counted separately");
    Plugin.Diagnostics.Value=false;
   }else if(sample>=13){
    var shin=bodies[8].Rigidbody;
    void Tick(float z,float y,float phase){
     shin.position=new V(.11f,-.4f+y,z);
     Time.time=.04f+(phase-(float)Read("_liftStart"))*(float)Read("_stepPeriod");
     Call(typeof(Motion),"FixedUpdate",m);
    }
    Tick(-.08f,.06f,.52f);
    pelvis.velocity=-2.7f*V.UnitY;
    Tick(-.20f,sample==13?-.07f:.04f,.93f);
    Check(!(bool)Read("_striding") && !(bool)Read("_supported") &&
          (string)Read("_yieldReason")=="descent" && (int)Read("_transfers")==0,"yield without new step");
    Check((bool)Read("_observing")==(sample!=13),"watch airborne feet only");
    if(sample==15)m.StopForShot();
    if(sample==16)bodies[3].Rigidbody.GetComponent<Joint>().connectedBody=null;
    if(sample==17)Physics.Floor=false;
    if(sample==18)Plugin.Active.Value=false;
    for(int tick=0;tick<7;tick++){
     Time.time+=.02f;
     if(sample!=19)shin.position=new V(.11f,-.47f,-.21f);
     Call(typeof(Motion),"FixedUpdate",m);
     Check(!(bool)Read("_observing") || sample==19,"stop observing on landing or cancellation");
    }
    Plugin.Active.Value=true;
    Check(!(bool)Read("_observing") && !(bool)Read("_supported") && (int)Read("_strideIndex")==0,
          "no support or step restart after observation");
    Check((int)Read("_clearSteps")==(sample==13?1:0),"only count landing on actual release tick");
    var attempts=Plugin.Log.Lines.FindAll(x=>x.StartsWith("Gait:"));
    var observed=Plugin.Log.Lines.FindAll(x=>x.StartsWith("Gait observed:"));
    Check(attempts.Count==1 && attempts[0].Contains(sample==13?"result=land":"result=yield"),"one primary gait record");
    string result=sample==14?"land":sample==15?"shot":sample==16?"detached":sample==17?"lostFloor":sample==18?"cancelled":"timeout";
    Check(sample==13 ? observed.Count==0 : observed.Count==1 && observed[0].Contains("result="+result) &&
       observed[0].Contains("n=1, cause=descent"),"observation result "+sample);
    Plugin.Diagnostics.Value=false;
   }else if(sample==11 || sample==12){
    Check((bool)Read("_striding"),"test starts with a recovery step");
    float last=0;
    for(int tick=0;tick<10;tick++){
     Time.time+=.02f;
     pelvis.position=-.21f*V.UnitY;
     if(sample==12)pelvis.velocity=-2.7f*V.UnitY;
     Call(typeof(Motion),"FixedUpdate",m);
     float relax=(float)typeof(Motion).GetMethod("Relaxation",flags).Invoke(m,new object[]{Time.time-.04f});
     Check(relax>=last && relax<=1f,"support cannot rebound at release");
     last=relax;
    }
    Check(!(bool)Read("_striding") && !(bool)Read("_supported") &&
          (string)Read("_exit")=="yield","stop guiding a sinking pelvis");
    Check((int)Read("_transfers")==0 && (float)Read("_lowHold")<=.126f,"no shuffling in squat");
   }else if(sample==10){
    void Backward(int index,float z,float y,float phase){
     bodies[index].Rigidbody.position=new V(index==8?.11f:-.11f,-.4f+y,z);
     Time.time=.04f+(float)Read("_phaseStart")+(phase-(float)Read("_liftStart"))*(float)Read("_stepPeriod");
     Call(typeof(Motion),"FixedUpdate",m);
    }
    Backward(8,-.08f,.06f,.52f);
    Backward(8,-.18f,-.07f,.96f);
    Check((int)Read("_swingSide")==-1 && (int)Read("_clearSteps")==1 &&
          !(bool)Read("_firstPair"),"one backstep cannot count as a pair");
    pelvis.position=-.23f*V.UnitZ;
    Backward(4,-.23f,.13f,.52f);
    Backward(4,-.46f,0f,.96f);
    Check((bool)Read("_firstPair") && (int)Read("_stepPairs")==1 &&
          (int)Read("_sidePairs")==0,"two consecutive heel transfers in reverse");
    Check((int)Read("_ikTicks")>=2,"compute knee targets on both supporting legs");
    pelvis.position=-.60f*V.UnitY;
    spine.position=-.74f*V.UnitY-.30f*V.UnitZ;
    Time.time+=.02f;Call(typeof(Motion),"FixedUpdate",m);
    foreach(var spawner in bodies)Check(spawner.Rigidbody.mass==1.75f,"restore mass before ground gestures");
   }else if(sample==9){
    bodies[8].Rigidbody.position=bodies[8].Rigidbody.position+.16f*V.UnitY;
    Time.time+=.45f;
    pelvis.position=-.20f*V.UnitZ;
    Call(typeof(Motion),"FixedUpdate",m);
    Check((int)Read("_transfers")==0 && !(bool)Read("_supported") &&
          (string)Read("_exit")=="obstacle","do not transfer onto airborne heel on timeout");
   }else if(sample==2)Check(!(bool)Read("_tracked"),"stale pose ignored");
   else if(sample==3)Check(!(bool)Read("_striding")&&!(bool)Read("_supported"),"no support over void");
   else{
    Check((bool)Read("_carry")&&(int)Read("_swingSide")==1,"continue raised right leg");
    Check(((Vector3)Read("_heading")).z<-.99f,"cached retreat velocity");
    Check((bool)Read("_supported"),"floor under stance foot");
    if(sample==1)m.StopForShot();
    if(sample==4)bodies[3].Rigidbody.GetComponent<Joint>().connectedBody=null;
    if(sample==5)Physics.Floor=false;
    if(sample==6)bodies[4].Rigidbody.position=bodies[4].Rigidbody.position+.2f*V.UnitZ;
    Time.time+=.02f;Call(typeof(Motion),"FixedUpdate",m);
    if(sample==5){
     Check(!(bool)Read("_supported")&&(bool)Read("_striding"),"one missed sample must not cancel step");
     for(int i=0;i<8;i++){Time.time+=.02f;Call(typeof(Motion),"FixedUpdate",m);}
     Check(!(bool)Read("_striding"),"stop over a real drop");
    }else if(sample==6){
     Check((bool)Read("_striding")&&(float)Read("_peakSlip")>.15f,"give way without locking or cancelling");
    }else Check(!(bool)Read("_supported"),"release on shot or disconnection");
   }
   m.Finish();
   foreach(var spawner in bodies)Check(spawner.Rigidbody.mass==1.75f,"restore original mass");
   Physics.Floor=true;return;
  }
  if(stumble){
   Plugin.StumbleChance.Value=100;
   pelvis.velocity=.17f*V.UnitZ;
   float pace=Plugin.StumbleSpeed.Value, duration=Plugin.StumbleDuration.Value;
   m.Bullet(V.Zero,-V.UnitZ,EBodyPartColliderType.SpineTop);
   Plugin.StumbleSpeed.Value=1f;Plugin.StumbleDuration.Value=0f;
   Time.time=.08f;
   Call(typeof(Motion),"FixedUpdate",m);
   Check((pelvis.drive.Z>0)==!crouch,"steps on extended legs only");
   if(!crouch){
    Check((float)typeof(Motion).GetField("_pace",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(m)==pace,"speed snapshot");
    Check(pelvis.velocity.z==.17f,"no forced initial velocity");
   }
   Check(pelvis.linear.Y<=0 && spine.roll.X>0,"step pitch without lift");
   Check(pelvis.linear.Y+bodies[4].Rigidbody.linear.Y+bodies[8].Rigidbody.linear.Y<=.00001f,"no lift of whole body");
   if(!crouch)Check(bodies[4].Rigidbody.velocity.z==0 && bodies[8].Rigidbody.velocity.z==0,"no initial shin slide");
   if(!crouch)Check(bodies[4].Rigidbody.linear.Z>0 ^ bodies[8].Rigidbody.linear.Z>0,"one swing leg");
   pelvis.linear=V.Zero;
   if(duration>0f){
    if(duration>1f){
     var flags=BindingFlags.NonPublic|BindingFlags.Instance;
     var sideField=typeof(Motion).GetField("_swingSide",flags);
     int side=(int)sideField.GetValue(m),changes=0;
     for(int i=5;i<60;i++){
      Time.time=i*.02f;
      foreach(var spawner in bodies){
       if(spawner!=bodies[side<0?8:4])
        spawner.Rigidbody.position=spawner.Rigidbody.position+.016f*V.UnitZ;
       spawner.Rigidbody.linear=V.Zero;
      }
      Call(typeof(Motion),"FixedUpdate",m);
      int next=(int)sideField.GetValue(m);
      if(next!=side){Check(next==-side,"legs alternate");changes++;side=next;}
     }
     Check(changes==0 && (string)typeof(Motion).GetField("_exit",flags).GetValue(m)=="miss",
           "release sliding feet without repeated attempts");
       Check((int)typeof(Motion).GetField("_clearSteps",flags).GetValue(m)==0 &&
             (int)typeof(Motion).GetField("_stepPairs",flags).GetValue(m)==0,
             "sliding ankles with no lift must not count as alternating steps");
    }
    pelvis.linear=V.Zero;Time.time=duration;
    Call(typeof(Motion),"FixedUpdate",m);
    Check(pelvis.linear==V.Zero,"manual duration");
    m.Finish();return;
   }
   if(interrupt)bodies[3].Rigidbody.GetComponent<Joint>().connectedBody=null;
   Time.time=interrupt?.14f:.91f;
   Call(typeof(Motion),"FixedUpdate",m);
   Check(pelvis.linear==V.Zero,"stop on lost leg or timeout");
   m.Finish();return;
  }
  for(int f=1;f<=460;f++){
   Time.time=.02f*f;
   if(f==125)bodies[3].Rigidbody.GetComponent<Joint>().connectedBody=null;
   if(f==22)pelvis.rotation=Q.CreateFromAxisAngle(V.UnitZ,.25f);
   if(f==40){
    var q=Q.CreateFromAxisAngle(V.UnitX,-1.5707963f);
    foreach(var item in bodies){
     var rb=item.Rigidbody;
     rb.rotation=q;rb.offset=V.Transform(rb.offset.v,q);rb.position=V.Transform(rb.position.v,q);
    }
   }
   if(f==105)bodies[5].Rigidbody.GetComponent<Joint>().connectedBody=null;
   if(interrupt&&f==129)m.StopForShot();
   if(m.isActiveAndEnabled)Call(typeof(Motion),"FixedUpdate",m);
   if(f<35&&bodies[4].Rigidbody.received.X>.02f&&bodies[8].Rigidbody.received.X>.02f)bend=true;
   if(f>80&&Math.Abs(spine.received.Y)>.1f)twist=true;
   if(f>=125) Check(bodies[4].Rigidbody.received==V.Zero,"orphaned lower leg");
   if(f>=105) Check(bodies[6].Rigidbody.linear==V.Zero,"orphaned forearm");
   V total=V.Zero,net=V.Zero;
   foreach(var b in bodies){
    var body=b.Rigidbody;
    if(interrupt&&f>=129)Check(body.roll==V.Zero&&body.linear==V.Zero&&body.received==V.Zero,"post-shot drive");
    if(body.roll.Length()>.2f)roll=true;
    if(body.linear.Length()>.02f)reach=true;
    Check(body.roll.Length()<=7.201f&&body.linear.Length()<=4.061f,"ground bounds");
    total+=body.received;net+=body.linear;
    body.received=body.roll=body.linear=V.Zero;
   }
   Check(net.Length()<.00001f,"ground impulse balance");
   Check(total.Length()<.00001f,"multi-axis torque balance");
  }
  Check((twist||roll)&&bend&&roll&&reach&&Motion.Count==0,"rig phases");
 }
 static void TestSupine(){
  Time.time=0;Plugin.Twist.Value=1.5f;
  var c=Create(start:false);var root=c.GetComponent<Rigidbody>();
  var go=new GameObject();var spine=go.AddComponent<Rigidbody>();
  spine.name="Base HumanSpine2";spine.position=.4f*V.UnitY;
  go.AddComponent<Joint>().connectedBody=root;
  c.Ragdoll._rigidbodySpawners=new[]{c.Ragdoll._rigidbodySpawners[0],new RigidbodySpawner{Rigidbody=spine}};
  Call(typeof(NewBody),"After",null,c);var m=c.GetComponent<Motion>();
  var q=Q.CreateFromAxisAngle(V.UnitX,-1.5707963f);
  spine.rotation=root.rotation=q;spine.position=V.Transform(spine.position.v,q);
  float first=0,retry=0;
  for(int i=1;i<=180;i++){
   Time.time=.02f*i;spine.roll=V.Zero;
   if(i==145)Plugin.Twist.Value=0;
   Call(typeof(Motion),"FixedUpdate",m);
   if(i==30)first=spine.roll.Z;
   if(i==135)retry=spine.roll.Z;
   if(i>=145)Check(spine.roll==V.Zero,"twist zero releases assisted roll");
  }
  Check(first*retry<0,"try opposite side if blocked");
  m.Finish();Plugin.Twist.Value=1;
 }
 static void CheckFollowUp(){
  Time.time=0;Time.frameCount=1;
  Check(Plugin.StopOnShot.Value && Plugin.PlayerOnly.Value,"shot defaults");
  var local=new DamageInfo{DamageType=EDamageType.Bullet,IsForwardHit=true,
   Player=new Bridge{iPlayer=new Player{IsYourPlayer=true}}};
  var ai=new DamageInfo{DamageType=EDamageType.Bullet,IsForwardHit=true,
   Player=new Bridge{iPlayer=new Player{IsYourPlayer=false}}};
  var first=Create(start:false);var part=first.gameObject.AddComponent<BodyPartCollider>();
  var other=Create();var second=other.GetComponent<Motion>();
  void Hit(DamageInfo info,string id,bool kills=false,int fragment=0){
   object[] args={part,info,null};
   Call(typeof(FollowUp),"Before",null,args);
   if(kills)Call(typeof(NewBody),"After",null,first);
   Call(typeof(FollowUp),"After",null,part,info,new ShotId{_ammoId=id,_fragmentIndex=fragment},args[2]);
  }
  Hit(local,"first",kills:true);
  var m=first.GetComponent<Motion>();
  Check(m.Holding,"fatal hit did not start motion");
  Hit(local,"pellet");
  Check(m.Holding,"birth frame");
  Time.frameCount++;Time.time=.4f;
  Hit(local,"first",fragment:3);
  Check(m.Holding,"repeated collider or fragment");
  var miss=local;miss.IsForwardHit=false;Hit(miss,"exit");
  miss=local;miss.DamageType=EDamageType.Explosion;Hit(miss,"explosion");
  Hit(ai,"bot");
  Check(m.Holding,"filtered hits");
  Plugin.StopOnShot.Value=false;Hit(local,"disabled");
  Check(m.Holding,"switch");
  Plugin.StopOnShot.Value=true;
  for(int n=0;n<16;n++){Time.time=.5f+n*.1f;Time.frameCount++;Hit(local,"burst"+n);}
  Check(m.Holding,"continuous burst stopped motion");
  Time.time=2.41f;Time.frameCount++;Hit(local,"second");
  Check(!m.Holding && !first.Ragdoll._checkCorpseIsStill(true,.4f) && second.Holding,"release only target");
  var root=first.GetComponent<Rigidbody>();
  var joint=first.Ragdoll._rigidbodySpawners[1].Rigidbody.GetComponent<CharacterJoint>();
  Check(joint.projectionDistance==.018f,"limit transient stretch");
  Check(root.wakes==1 && m.ProtectPhysics,"wake on stop");
  var tree=new EFT.AssetsManager.PlayerRigidbodySleepHierarchy{RigidbodySpawner=first.Ragdoll._rigidbodySpawners[0]};
  object[] args={tree,true};
  Call(typeof(Sleep),"Before",null,args);
  Check(!(bool)args[1],"no partial sleep during descent");
  Hit(local,"third");Check(!m.Holding&&Motion.Count==2 && root.wakes==1,"repeat after release");
  part.Player=other.GetComponent<Player>();
  Plugin.PlayerOnly.Value=false;Hit(ai,"ai allowed");
  Check(!second.Holding && Motion.Count==2,"optional bot shots");
  root.velocity=new V(0,-.8f,.3f);
  for(int i=1;i<=650;i++){
   Time.time+=.02f;
   Call(typeof(Motion),"FixedUpdate",m);
   if(second.isActiveAndEnabled)Call(typeof(Motion),"FixedUpdate",second);
   Check(!first.Ragdoll._checkCorpseIsStill(true,20f) && root.received==V.Zero && root.linear==V.Zero,"passive sliding");
  }
  Check(Motion.Count==1,"resting body released");
  root.velocity=V.Zero;
  for(int i=1;i<=30 && m.isActiveAndEnabled;i++){
   Time.time+=.02f;Call(typeof(Motion),"FixedUpdate",m);
  }
  Check(!Motion.KeepAwake(root),"release registered bones");
  Check(joint.projectionDistance==.1f,"restore original projection");
  Check(Motion.Count==0 && first.Ragdoll._checkCorpseIsStill(true,20f),"sleep restored");
  Plugin.PlayerOnly.Value=true;
 }
 static void CheckLongMotion(bool interrupt){
  Plugin.Duration.Value=60;Plugin.Strength.Value=3.2f;
  Time.time=0;Time.frameCount=12;
  var c=Create();var m=c.GetComponent<Motion>();
  var root=c.GetComponent<Rigidbody>();var arm=c.Ragdoll._rigidbodySpawners[1].Rigidbody;
  var part=c.gameObject.AddComponent<BodyPartCollider>();
  var shot=new DamageInfo{DamageType=EDamageType.Bullet,IsForwardHit=true,Player=new Bridge{iPlayer=new Player{IsYourPlayer=true}}};
  float stop=interrupt?35f:60f;bool late=false;
  for(int f=1;f<=3100;f++){
   Time.frameCount++;Time.time=f*.02f;
   if(interrupt && f==1750){
    object[] args={part,shot,null};Call(typeof(FollowUp),"Before",null,args);
    Call(typeof(FollowUp),"After",null,part,shot,new ShotId{_ammoId="late"},args[2]);
   }
   if(m.isActiveAndEnabled)Call(typeof(Motion),"FixedUpdate",m);
   if(Time.time<stop){
    Check(m.Holding&&!c.Ragdoll._checkCorpseIsStill(false,Time.time),"early timeout");
    late|=Time.time>stop-2 && root.received.Length()>0;
   } else {
    Check(!m.Holding && root.received==V.Zero && arm.received==V.Zero,"late torque");
    if(Time.time<stop+.80f)
     Check(!c.Ragdoll._checkCorpseIsStill(false,Time.time)&&!c.Ragdoll._checkCorpseIsStill(true,Time.time),"settle");
   }
   Check(root.received.Length()<.833f,"maximum torque");
   root.received=arm.received=V.Zero;
  }
  Check(late && Motion.Count==0 && c.Ragdoll._checkCorpseIsStill(false,62),"long release");
  Plugin.Duration.Value=8;Plugin.Strength.Value=1;
  Time.time=0;
 }
 static void CheckBullet(EBodyPart part,EBodyPartColliderType zone,string kind,int expectedHands,bool shotgun=false,bool back=false,bool blast=false){
  Time.time=0;
  var c=Create(start:false);
  var p=c.GetComponent<Player>();
  p.LastDamagedBodyPart=part;
  p.LastDamageType=blast?EDamageType.Explosion:EDamageType.Bullet;
  var spine=new GameObject();
  var body=spine.AddComponent<Rigidbody>();body.name="Base HumanSpine3";
  body.position=.32f*V.UnitY;
  spine.AddComponent<Joint>().connectedBody=c.GetComponent<Rigidbody>();
  var r=c.Ragdoll;
  var anchor=new RigidbodySpawner{Rigidbody=body};
  r._rigidbodySpawners=new[]{r._rigidbodySpawners[0],r._rigidbodySpawners[1],anchor};
  r._hasImpulse=true;r._impulseRigidbodySpawner=anchor;r._impulseThrust=25;
  if(part==EBodyPart.LeftArm)r._impulseRigidbodySpawner=r._rigidbodySpawners[1];
  if(part==EBodyPart.RightLeg){
   var leg=new GameObject();var thigh=leg.AddComponent<Rigidbody>();thigh.name="Base HumanRThigh1";
   leg.AddComponent<Joint>().connectedBody=c.GetComponent<Rigidbody>();
   r._impulseRigidbodySpawner=new RigidbodySpawner{Rigidbody=thigh};
   r._rigidbodySpawners=new[]{r._rigidbodySpawners[0],r._rigidbodySpawners[1],anchor,r._impulseRigidbodySpawner};
  }
  var info=new DamageInfo{DamageType=p.LastDamageType,BodyPartColliderType=zone,
   HitPoint=new V(.08f,part==EBodyPart.RightLeg?-.12f:.32f,back?-.1f:.1f), Direction=back?V.UnitZ:-V.UnitZ,
   Weapon=shotgun?new EFT.InventoryLogic.Shotgun():new EFT.InventoryLogic.Weapon{WeapClass=kind}};
  Call(typeof(NewBody),"After",null,c);
  var m=c.GetComponent<Motion>();
  body.velocity=new V(.7f,-.2f,-1.7f);
  r._impulseDirection=info.Direction;
  Call(typeof(FatalHit),"After",null,p,info,25f);
  Call(typeof(FatalHit),"After",null,p,info,25f);
  const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
  int hands=(int)typeof(Motion).GetField("_hands",flags).GetValue(m);
  bool forward=(bool)typeof(Motion).GetField("_directed",flags).GetValue(m);
  bool original=blast;
  float cap=Math.Min(3f,.42f*r._impulseRigidbodySpawner.Rigidbody.mass);
  float limit=cap*Motion.ReactionWeight(25,100,0)*Plugin.Impact.Value;
  Check(Math.Abs(r._impulseThrust-(original?25:limit))<.001f,"bounded local impulse "+kind);
  Check(!forward,"stationary hit should never generate travel "+kind);
  Check(body.velocity.v==new V(.7f,-.2f,-1.7f),"preserve side and gravity "+kind);
  Check(r._impulseDirection.v==info.Direction.v,"direction "+kind);
  Time.time=.02f;
  Call(typeof(Motion),"FixedUpdate",m);
  V net=V.Zero;
  foreach(var rb in r._rigidbodySpawners)net+=rb.Rigidbody.linear;
  Check(body.roll.X==0 && Math.Abs(net.Z)<.00001f && Math.Abs(net.X)<.00001f,"no scripted pitch or horizontal launch "+kind);
  Check(hands==expectedHands,"wound choice "+zone+" "+hands);
  m.Finish();
 }
 static void DirectionCases(){
  const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
  
  Plugin.Impact.Value=1;
  Check(Plugin.ForwardChance.Value==100f,"restore Forward fall default");
  foreach(float odds in new float[]{0f,100f})
  foreach(var v in new[]{V.UnitZ,-V.UnitZ,V.UnitX,-V.UnitX,V.Normalize(V.UnitX-V.UnitZ),V.Zero}){
   Plugin.ForwardChance.Value=odds;
   var c=Create(start:false);
   var root=c.GetComponent<Rigidbody>();
   root.velocity=v-.24f*V.UnitY;
   var bone=new GameObject();var chest=bone.AddComponent<Rigidbody>();
   chest.name="Base HumanSpine3";chest.position=V.UnitY*.4f;
   bone.AddComponent<Joint>().connectedBody=root;
   var rag=c.Ragdoll;
   rag._rigidbodySpawners=new[]{rag._rigidbodySpawners[0],new RigidbodySpawner{Rigidbody=chest}};
   rag._hasImpulse=true;rag._impulseThrust=25;rag._impulseDirection=-V.UnitZ;
   Time.time=0;Call(typeof(NewBody),"After",null,c);
   var m=c.GetComponent<Motion>();
   m.Bullet(V.Zero,-V.UnitZ,EBodyPartColliderType.SpineTop);
   var heading=(Vector3)typeof(Motion).GetField("_heading",flags).GetValue(m);
   bool selected=(bool)typeof(Motion).GetField("_forwardFall",flags).GetValue(m);
   Check(selected==(odds==100f),"forward tilt independent of travel");
   V expected=v;
   Check((v==V.Zero?heading.v==V.Zero:V.Dot(expected,heading.v)>.999f) && Math.Abs(heading.y)<1e-5,"use pre-hit horizontal travel");
   Check(root.velocity.v==v-.24f*V.UnitY && rag._impulseDirection.v==-V.UnitZ && rag._impulseThrust==0,"preserve velocity and suppress impulse on missing bone");
   Time.time=.04f;Call(typeof(Motion),"FixedUpdate",m);
   if(selected){
    Check(chest.roll.X>0 && chest.linear.Z>0 && Math.Abs(chest.linear.Z+root.linear.Z)<.00001f,"pitch with balanced impulses");
   }else Check(V.Dot(chest.linear,expected)==0 && (v==V.Zero?chest.roll==V.Zero:V.Dot(chest.roll,V.Cross(V.UnitY,expected))>0),"directional lean without extra push");
   m.Finish();
  }
  Plugin.Impact.Value=0;
  foreach(var sample in new[]{3.38f*V.UnitZ, -3.38f*V.UnitZ, 3.38f*V.UnitX, 9f*V.UnitZ}){
   var c=Create(start:false);
   var root=c.GetComponent<Rigidbody>();
   root.velocity=2f*V.UnitZ;
   var bone=new GameObject();var chest=bone.AddComponent<Rigidbody>();
   chest.name="Base HumanSpine3";chest.position=V.UnitY*.4f;
   bone.AddComponent<Joint>().connectedBody=root;
   var rag=c.Ragdoll;
   rag._rigidbodySpawners=new[]{rag._rigidbodySpawners[0],new RigidbodySpawner{Rigidbody=chest}};
   Time.time=0;Call(typeof(NewBody),"After",null,c);
   var m=c.GetComponent<Motion>();
   m.InheritStep(-.1f*V.UnitX,.1f*V.UnitX,V.Zero,V.Zero,sample,.22f);
   m.Bullet(V.Zero,-V.UnitZ,EBodyPartColliderType.SpineTop);
   float speed=(float)typeof(Motion).GetField("_motionSpeed",flags).GetValue(m);
   Check(Math.Abs(speed-(sample.Z==3.38f?3.38f:2f))<.001f && root.velocity.v==2f*V.UnitZ,
      "inherit aligned sprint only and leave physics velocity intact");
   m.Finish();
  }
  Console.WriteLine("PASS: forward, reverse, lateral, diagonal and stationary impact directions, aligned sprint.");
 }
 static void TestBullets(){
  Check(Plugin.Impact.Value==0,"collapse defaults");
  Plugin.ForwardChance.Value=0f;
  Plugin.ReachChance.Value=Plugin.BothChance.Value=100;
  CheckBullet(EBodyPart.Chest,EBodyPartColliderType.RibcageUp,"pistol",2);
  CheckBullet(EBodyPart.LeftArm,EBodyPartColliderType.LeftForearm,"smg",1);
  CheckBullet(EBodyPart.RightLeg,EBodyPartColliderType.RightThigh,"assaultRifle",1);
  CheckBullet(EBodyPart.Chest,EBodyPartColliderType.SpineTop,"assaultRifle",0);
  CheckBullet(EBodyPart.Stomach,EBodyPartColliderType.PelvisBack,"smg",0);
  CheckBullet(EBodyPart.Chest,EBodyPartColliderType.RibcageUp,"rifle",0,back:true);
  CheckBullet(EBodyPart.Chest,EBodyPartColliderType.NeckFront,"revolver",0);
  CheckBullet(EBodyPart.Head,EBodyPartColliderType.HeadCommon,"shotgun",0);
  CheckBullet(EBodyPart.Chest,EBodyPartColliderType.RibcageUp,"other",2,shotgun:true);
  CheckBullet(EBodyPart.Chest,EBodyPartColliderType.RibcageUp,"other",0,blast:true);
  Plugin.Impact.Value=.5f;
  CheckBullet(EBodyPart.Chest,EBodyPartColliderType.RibcageUp,"pistol",2);
  CheckBullet(EBodyPart.Chest,EBodyPartColliderType.RibcageUp,"shotgun",0,shotgun:true,back:true);
  Plugin.Impact.Value=1;
  CheckBullet(EBodyPart.Chest,EBodyPartColliderType.RibcageUp,"shotgun",0,back:true);
  Plugin.Impact.Value=0;
  Plugin.BothChance.Value=0;
  CheckBullet(EBodyPart.Chest,EBodyPartColliderType.RibcageLow,"rifle",1);
  Plugin.ReachChance.Value=0;
  CheckBullet(EBodyPart.Chest,EBodyPartColliderType.RibcageLow,"rifle",0);
  Plugin.ReachChance.Value=55;Plugin.BothChance.Value=25;
  Plugin.ForwardChance.Value=100f;
  Console.WriteLine("PASS: lethal impulse, shotgun inclusion, blast, wound filters, one and two hands");
 }
 static void TestReaction(){
  const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
  float prior=0;
  foreach(float force in new[]{5f,30f,50f,75f,100f,250f,500f}){
   float weight=Motion.ReactionWeight(force,100f,55f);
   Check(weight>prior && weight<1f,"continuous force response");
   prior=weight;
  }
  Check(Motion.ReactionWeight(0,100,60)==.5f,"damage only fallback");
  Check(Motion.ReactionWeight(50,100,25)<Motion.ReactionWeight(50,100,125),"damage response");
  Check(Motion.ReactionWeight(float.NaN,0,float.PositiveInfinity)==0f,"invalid signals");
  foreach(bool queued in new[]{true,false})foreach(float push in new[]{0f,.5f,1f}){
   Plugin.Impact.Value=push;
   var c=Create(start:false);
   var p=c.GetComponent<Player>();p.LastDamageType=EDamageType.Bullet;
   Call(typeof(NewBody),"After",null,c);
   var rag=c.Ragdoll;
   rag._hasImpulse=queued;rag._impulseThrust=queued?75f:0f;
   var info=new DamageInfo{Damage=55f,DamageType=EDamageType.Bullet};
   Call(typeof(FatalHit),"After",null,p,info,75f);
   var m=c.GetComponent<Motion>();
   float weight=(float)typeof(Motion).GetField("_shock",flags).GetValue(m);
   Check(weight==Motion.ReactionWeight(75,100,55),"sensation independent of push or missing bone");
   Check(rag._impulseThrust==0f,"do not fabricate force");
   m.Finish();
  }
  Plugin.Impact.Value=0f;
  int previous=-1;
  foreach(float level in new[]{1f,2f,3f}){
   Rhythm r=new(176,EBodyPart.Chest);
   r.Observe(.1f,.1f,.2f,0f,0f);
   for(int f=5;f<400;f++)r.Advance(.02f*f,8f,level);
   Check(r.Beat>previous,"distinct tempos");previous=r.Beat;
  }
  var seen=new HashSet<Gesture>();
  foreach(EBodyPart hit in new[]{EBodyPart.Chest,EBodyPart.Stomach,EBodyPart.LeftArm,EBodyPart.RightLeg})
   for(uint seed=1;seed<=120;seed++){
    Rhythm r=new(seed,hit);
    r.React((seed%10)*.1f,seed%2==0?-.75f:.75f);
    seen.Add(r.Style);
   }
  Check(seen.Count==6,"six reaction patterns after hit selection");
  Console.WriteLine("PASS: hit scale, damage fallback, push isolation, six reaction patterns and distinct tempos");
 }
 static void Main(){
  var plugin=new Plugin();
  Call(typeof(Plugin),"Awake",plugin);
  var manager=new BepInEx.TestManager();
  BepInEx.Bootstrap.Chainloader.PluginInfos["com.bepis.bepinex.configurationmanager"]=new(){Instance=manager};
  var language=(BepInEx.Configuration.ConfigEntry<Plugin.Language>)typeof(Plugin)
    .GetField("_language",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(plugin);
  Check(language.Value==Plugin.Language.Русский,"Russian descriptions by default");
  foreach(var lang in new[]{Plugin.Language.English,Plugin.Language.Русский}){
   language.Value=lang;
   int tested=0;
   foreach(var pair in plugin.Config.Descriptions){
    if(pair.Key=="Interface/Language / Язык")continue;
    var description=((System.ComponentModel.DescriptionAttribute)pair.Value.Tags[0]).Description;
    bool russian=Array.Exists(description.ToCharArray(),c=>c>='А' && c<='я');
    Check(description.Length>15 && russian==(lang==Plugin.Language.Русский),"description language "+pair.Key);
    tested++;
   }
   Check(tested==18 && Plugin.StumbleSpeed.Value==1 && !Plugin.Diagnostics.Value,"all descriptions and unchanged defaults");
  }
  Check(manager.Rebuilt==2,"F12 refresh");
  manager.DisplayingWindow=false;
  language.Value=Plugin.Language.English;
  BepInEx.Bootstrap.Chainloader.PluginInfos.Clear();
  language.Value=Plugin.Language.Русский;
  Check(manager.Rebuilt==2,"closed and absent optional manager");
  Console.WriteLine("PASS: RU/EN descriptions for 18 settings, live F12 refresh and optional manager.");
  Check(Plugin.StumbleChance.Value==100,"stumble default");
  Check(Plugin.StumbleSpeed.Value==1 && Plugin.StumbleDuration.Value==0,"auto pace");
  // These assertions isolate stride forces after the time limit. Forward
  // pitch can apply a balanced couple on that same frame; tested separately.
  Plugin.ForwardChance.Value=0f;
  Plugin.StumbleSpeed.Value=.4f;Plugin.StumbleDuration.Value=.25f;TestRig(false,true);
  Plugin.StumbleSpeed.Value=1f;Plugin.StumbleDuration.Value=1.2f;TestRig(false,true);
  Plugin.StumbleSpeed.Value=2f;TestRig(false,true);
  TestRig(false,true);TestRig(true,true);TestRig(false,true,true);
  Plugin.ForwardChance.Value=100f;
  for(int scenario=1;scenario<=24;scenario++)TestRig(sample:scenario);
  Plugin.StumbleSpeed.Value=1f;Plugin.StumbleDuration.Value=0f;
  TestRig(sample:22);
  Plugin.StumbleSpeed.Value=2f;Plugin.StumbleDuration.Value=1.2f;
  Console.WriteLine("PASS: read-only live tracking, four alternating catches, loss of speed and shot during run.");
  Console.WriteLine("PASS: same-tick landing, independent observation, timeout, shot, joint, floor and disable.");
  Console.WriteLine("PASS: release during knee collapse or vertical drop, no rebound on transfer.");
  Console.WriteLine("PASS: reverse first pair, lateral open and close on both sides, release and airborne transfer guard.");
  Console.WriteLine("PASS: live leg selection, stale pose, void, support release on shot and broken joint, brief floor loss, edge and flexible stance.");
  TestReaction();TestSupine();DirectionCases();TestBullets();CheckFollowUp();CheckLongMotion(true);CheckLongMotion(false);
  Console.WriteLine("PASS: follow-up shot filtering, 35s interruption, 60s expiry, 3.2 intensity and passive settling.");
  Check(Create(false).GetComponent<Motion>()==null && Create(true,true).GetComponent<Motion>()==null,"AI only");
  Plugin.Chance.Value=0; Check(Create().GetComponent<Motion>()==null,"zero chance"); Plugin.Chance.Value=100;
  var list=new List<Motion>();
  for(int i=0;i<64;i++){var m=Create().GetComponent<Motion>();Check(m.Holding,"64 active");list.Add(m);}
  Check(Motion.Count==64,"unexpected cap");foreach(var m in list){m.Finish();m.Finish();}
  Check(Motion.Count==0,"cleanup");
  var test=Create(); var rig=test.Ragdoll; var motion=test.GetComponent<Motion>();
  Check(!rig._checkCorpseIsStill(true,1f),"premature freeze");
  var a=rig._rigidbodySpawners[0].Rigidbody;var b=rig._rigidbodySpawners[1].Rigidbody;
  var sleep=new EFT.AssetsManager.PlayerRigidbodySleepHierarchy {RigidbodySpawner=rig._rigidbodySpawners[0]};
  object[] args={sleep,true};
  Call(typeof(Sleep),"Before",null,args);Check(!(bool)args[1],"sleep control");
  Check(Plugin.Delay.Value==0 && Plugin.Duration.Value==8f,"defaults");
  float peak=0;bool earlyBend=false,lateBend=false;
  a.velocity=new V(0,-5,0);
  for(int f=0;f<=460;f++){
   Time.time=f*.02f;
   if(f==45)a.velocity=V.Zero;
   if(motion.isActiveAndEnabled)Call(typeof(Motion),"FixedUpdate",motion);
   Check((a.received+b.received).Length()<1e-6f,"unbalanced impulses");
   float power=a.received.Length();
   Check(power<=.26001f,"torque bound");
   if(Time.time>=8)Check(power==0,"timing");
   if(power>0&&Time.time<.32f)earlyBend=true;
   if(power>0&&Time.time>6.5f)lateBend=true;
   peak=Math.Max(peak,power); a.received=b.received=V.Zero;
  }
  Check(peak>0 && earlyBend && lateBend && Motion.Count==0 && rig._checkCorpseIsStill(true,1f),"end");
  Plugin.Delay.Value=.5f;
  var delay=Create();var delayed=delay.GetComponent<Motion>();
  Time.time+=.35f;
  Call(typeof(Motion),"FixedUpdate",delayed);
  Check(delay.GetComponent<Rigidbody>().received==V.Zero,"explicit delay");
  Time.time+=.35f;
  Call(typeof(Motion),"FixedUpdate",delayed);
  Check(delay.GetComponent<Rigidbody>().received!=V.Zero,"after delay");
  delayed.Finish(); Plugin.Delay.Value=0f;
  var cancel=Create();Plugin.Active.Value=false;
  Call(typeof(Motion),"FixedUpdate",cancel.GetComponent<Motion>());
  Check(Motion.Count==0 && cancel.Ragdoll._checkCorpseIsStill(true,0),"cancel");
  Plugin.Active.Value=true;
  var early=Create();early.Ragdoll._isPhysicsDone=true;
  Call(typeof(Motion),"FixedUpdate",early.GetComponent<Motion>());
  Check(Motion.Count==0,"early stop");
  TestRig();
  Plugin.Strength.Value=1.3f; Plugin.Twist.Value=1.5f;
  TestRig();
  Plugin.Strength.Value=3.2f;
  TestRig(true);
  Plugin.Twist.Value=3f;TestRig();
  Plugin.Strength.Value=1f; Plugin.Twist.Value=1f;
  // No early transition in free fall, no upright balance for a prone bot.
  var fall=new Rhythm(11,EBodyPart.Chest);
  fall.Observe(1.7f,.1f,2,-5f,0);fall.Advance(1.7f,8f);
  Check(!fall.Settled && fall.Effort==0,"midair");
  fall.Observe(1.8f,.1f,2,-.25f,0);fall.Advance(2.4f,8f);
  Check(fall.Settled && fall.Effort>.25f,"touchdown");
  var prone=new Rhythm(4,EBodyPart.Chest);
  prone.Observe(0,.1f,0,0,0);prone.Advance(.1f,8f);
  Check(prone.Settled && prone.Balance==0,"prone");
  var detached=Create();var m2=detached.GetComponent<Motion>();
  var child=detached.Ragdoll._rigidbodySpawners[1].Rigidbody;
  child.GetComponent<Joint>().connectedBody=null;
  Time.time+=.45f;
  Call(typeof(Motion),"FixedUpdate",m2);
  Check(child.received==V.Zero && detached.GetComponent<Rigidbody>().received==V.Zero,"removed joint");
  m2.Finish();
  int[] counts=new int[6];
  for(uint i=0;i<1000;i++){
   EBodyPart hit=(EBodyPart)(i%8);
   Rhythm r=new(i,hit); counts[(int)r.Style]++;
   float first=0,last=0,asym=0,turn=0;
   int pauses=0;bool active=true;
   for(int f=0;f<=400;f++){
    float t=.02f*f;
    r.Observe(t,t<.88f?1f:.3f,0,0,0);
    r.Advance(t,8f);
    var spine=r.Target(Region.Spine,0,1);
    float l=r.Target(Region.Knee,-1,1).Bend, rr=r.Target(Region.Knee,1,1).Bend;
    Check(l>=0&&rr>=0&&l<2.6f&&rr<2.6f&&r.Effort>=0&&r.Effort<=1,"range");
    Check(r.Target(Region.Spine,0,0).Turn==0,"twist setting");
    if(t<.8f)first=Math.Max(first,r.Effort);
    if(f==22 && hit==EBodyPart.LeftLeg)Check(l>rr+.7f,"left hit");
    if(f==22 && hit==EBodyPart.RightLeg)Check(rr>l+.7f,"right hit");
    if(t>7.7f)last=Math.Max(last,r.Effort);
    if(t>1.5f&&t<7.4f){
      if(r.Effort<.001f&&active)pauses++;
      active=r.Effort>=.001f;
      if(r.Effort>.35f){
       asym=Math.Max(asym,Math.Abs(l-rr));turn=Math.Max(turn,r.Beat);
      }
    }
   }
   Check(asym>.65f&&turn>.90f&&pauses>=2,"asymmetric gestures with rests");
   Check(first>.95f && last<.2f && r.Effort==0,"fade");
  }
  foreach(int n in counts)Check(n>100,"gesture variety");
  Console.WriteLine($"Fold {counts[0]}, Reach {counts[1]}, Roll {counts[2]}, Brace {counts[3]}, Pedal {counts[4]}, Recoil {counts[5]}");
  foreach(float duration in new[]{2f,8f,15f,30f,60f}) foreach(float dt in new[]{.01f,.02f,.033f}){
   var r=new Rhythm(812,EBodyPart.Stomach);
   for(float t=0;t<duration;t+=dt){
    r.Observe(t,t>.55f?.28f:.97f,0f,0f,-.5f);
    r.Advance(t,duration);
    for(int region=0;region<=6;region++)foreach(int side in new[]{-1,1}){
     var v=r.Target((Region)region,side,1.5f);
     Check(Math.Abs(v.Bend)<2.5f && Math.Abs(v.Turn)<=1.30f && Math.Abs(v.Lean)<1f,"joint target bounds");
    }
   }
   r.Advance(duration,duration);Check(r.Effort==0,"release at configured duration");
  }
  // Integrate an illustrative loaded hinge. The inertia of the complete
  // leg around the hip exceeds that of the unconstrained pair of bodies.
  float minPeak=999f,maxPeak=0;
  foreach(float dt in new[]{.01f,.01666667f,.02f}){
   float x=0f,w=0f,peakTravel=0,load=0;
   for(float t=0;t<1.6f;t+=dt){
    float u=Math.Clamp(Math.Min((t-.05f)/.45f,(1.24f-t)/.74f),0f,1f);
    float target=1.38f*u*u*(3-2*u);
    const float mobility=1/.15f+1/.09f;
    float impulse=Rhythm.Impulse(target-x,w,mobility,dt,64f)+Rhythm.Assist(ref load,target-x,w,dt,64f);
    w+=(Math.Clamp(impulse,-64f*dt,64f*dt)*.8f-28f*MathF.Cos(x)*dt)/1.35f;
    x+=w*dt; if(x<0)x=w=0;
    peakTravel=Math.Max(peakTravel,x);
   }
   minPeak=Math.Min(peakTravel,minPeak);maxPeak=Math.Max(peakTravel,maxPeak);
  }
  Check(minPeak>.7f && maxPeak<1.5f && maxPeak-minPeak<.10f,"step sensitivity");
  Console.WriteLine($"Loaded hinge: peak {minPeak:F3} to {maxPeak:F3} radians");
  Console.WriteLine("PASS: AI filter, chance, 64 simulated controllers, onset, torque balance, stop, 1000 seeded movements.");
 }
}
