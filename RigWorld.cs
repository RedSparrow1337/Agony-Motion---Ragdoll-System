using System;
using UnityEngine;
public enum EBodyPartColliderType {None,HeadCommon,RibcageUp,Pelvis,LeftUpperArm,LeftForearm,RightUpperArm,RightForearm,LeftThigh,LeftCalf,RightThigh,RightCalf,ParietalHead,BackHead,Ears,Eyes,Jaw,NeckFront,NeckBack,RightSideChestUp,LeftSideChestUp,SpineTop,SpineDown,PelvisBack,RightSideChestDown,LeftSideChestDown,RibcageLow}
public enum EBodyPart { Head, Chest, Stomach, LeftArm, RightArm, LeftLeg, RightLeg, Common }
public static class LabClock { public static float Now; public static float Step=1f/60f; }
namespace EFT.Interactive {
 public class Corpse:MonoBehaviour { public CorpseRagdoll Ragdoll=new CorpseRagdoll(); }
 public class CorpseRagdoll {
  public Spawner[] _rigidbodySpawners;
  public bool _isPhysicsDone,_hasImpulse;
  public float _impulseThrust; public Vector3 _impulseDirection;
  public Spawner _impulseRigidbodySpawner;
  public Func<bool,float,bool> _checkCorpseIsStill=(s,e)=>s||e>=15;
 }
 public class Spawner {public Rigidbody Rigidbody;}
}
public static class Lab {
 public static void Run(){
  Physics.simulationMode=SimulationMode.Script;
  var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
  floor.transform.localScale=new Vector3(12,.2f,12);
  floor.transform.position=-.1f*Vector3.up;
  foreach(string label in new[]{"Baseline","Candidate"}){
   if(System.Environment.GetEnvironmentVariable("AGONY_RAID_ONLY")is "3" or "5" or "6" && label!="Candidate")continue;
   Type type=typeof(Lab).Assembly.GetType(label+".Rig");
   if(type!=null) type.GetMethod("Run").Invoke(null,null);
  }
  UnityEngine.Object.DestroyImmediate(floor);
  Debug.Log("RIG_COMPLETE");
 }
}
