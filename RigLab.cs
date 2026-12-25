using System;
using UnityEngine;
using EFT.Interactive;
using System.Collections.Generic;
namespace RigTest {
 class Setting<T> { public T Value; public Setting(T val){ Value=val; } }
 class Recorder {public void LogInfo(string s){Debug.Log(s);}}
 static class Plugin {
  public static Setting<bool> Active=new Setting<bool>(true),Diagnostics=new Setting<bool>(false);
  public static Setting<float> Delay=new Setting<float>(0),Duration=new Setting<float>(40.7f),
    Strength=new Setting<float>(3.2f),Twist=new Setting<float>(1.5f);
  public static Setting<float> ReachChance=new Setting<float>(55f),BothChance=new Setting<float>(100f),
    ForwardChance=new Setting<float>(100f),ShotGrace=new Setting<float>(.95f),Impact=new Setting<float>(0f);
  public static Setting<float> StumbleSpeed=new Setting<float>(1f),StumbleDuration=new Setting<float>(0f);
  public static Setting<float> FallSpeed=new Setting<float>(1f);
  public static Recorder Log=new Recorder();
  public static Setting<float> StumbleChance=new Setting<float>(100f);
 }
 public class Rig {
  GameObject go=new GameObject("Test");
  List<Spawner> all=new List<Spawner>();
  Rigidbody Bone(string name,Rigidbody parent,Vector3 start,Vector3 size,float mass,int bend=55,int swing=45,int hi=80){
   var obj=new GameObject("Base Human"+name);
   obj.transform.SetParent(go.transform);
   obj.transform.position=start;
   var box=obj.AddComponent<BoxCollider>();box.size=size;
   if(name=="Pelvis") box.center=Vector3.zero;
   else if(name.Contains("Spine")||name=="Head") box.center=Vector3.up*size.y*.5f;
   else box.center=Vector3.down*size.y*.5f;
   var b=obj.AddComponent<Rigidbody>();b.mass=mass;b.solverIterations=12;
   if(parent!=null){
    var j=obj.AddComponent<CharacterJoint>();j.connectedBody=parent;
    j.axis=Vector3.right;j.swingAxis=Vector3.up;
    // CharacterJoint limits describe the connected frame relative to the child.
    j.lowTwistLimit=new SoftJointLimit{limit=-hi};j.highTwistLimit=new SoftJointLimit{limit=bend};
    j.swing1Limit=new SoftJointLimit{limit=swing};j.swing2Limit=new SoftJointLimit{limit=swing};
    j.enableProjection=true;j.enablePreprocessing=false;j.massScale=parent.mass/b.mass;
   }
   all.Add(new Spawner{Rigidbody=b});
   return b;
  }
  // Speeds, facing components and hit values from 28 moving cases in 2.3.1.
  // Poses and contacts are synthetic. Disable bullet push across all versions.
  struct Trial {
   public float duration,fall,push,sampled,power; public bool skip; public uint id; public Vector3 travel; public float force,damage; public EBodyPart zone;
   public Trial(float x,float z,float speed,float force,float damage,EBodyPart zone,uint id=0){
    this.id=id;duration=push=sampled=power=0f;fall=2f;skip=false;
    travel=new Vector3(x,0,z).normalized*speed;this.force=force;this.damage=damage;this.zone=zone;
   }
  }
  static readonly Trial[] session={
    new Trial(0.65f,-0.76f,0.82f,150.00f,117.99f, EBodyPart.Stomach),
    new Trial(0.87f,0.49f,1.44f,128.73f,196.65f, EBodyPart.Stomach),
    new Trial(0.78f,0.62f,1.13f,150.00f,112.19f, EBodyPart.Chest),
    new Trial(0.51f,-0.86f,1.64f,128.64f,196.63f, EBodyPart.Head),
    new Trial(0.69f,0.72f,2.00f,134.97f,182.63f, EBodyPart.Chest),
    new Trial(0.95f,-0.30f,0.86f,150.00f,130.67f, EBodyPart.Chest),
    new Trial(-0.24f,-0.97f,0.94f,149.98f,29.56f, EBodyPart.Chest),
    new Trial(0.04f,1.00f,1.87f,139.52f,175.51f, EBodyPart.Chest),
    new Trial(0.44f,-0.90f,0.95f,142.96f,166.48f, EBodyPart.Chest),
    new Trial(-0.45f,0.90f,1.00f,150.00f,132.57f, EBodyPart.Chest),
    new Trial(0.45f,-0.89f,1.94f,138.66f,174.16f, EBodyPart.Chest),
    new Trial(-0.98f,0.19f,1.01f,136.57f,179.96f, EBodyPart.Chest),
    new Trial(0.30f,-0.95f,2.00f,86.81f,51.84f, EBodyPart.Chest),
    new Trial(0.41f,0.91f,1.58f,97.03f,48.17f, EBodyPart.RightLeg),
    new Trial(-0.38f,0.93f,0.98f,87.94f,51.83f, EBodyPart.Chest),
    new Trial(-0.22f,-0.98f,2.00f,105.13f,44.69f, EBodyPart.Chest),
    new Trial(0.90f,0.44f,0.77f,104.39f,45.19f, EBodyPart.Chest),
    new Trial(0.40f,-0.92f,1.51f,97.39f,47.53f, EBodyPart.Chest),
    new Trial(-0.30f,0.95f,2.00f,133.11f,43.60f, EBodyPart.Chest),
    new Trial(0.32f,-0.95f,2.00f,115.66f,51.73f, EBodyPart.Stomach),
    new Trial(-0.09f,-1.00f,1.32f,117.00f,51.69f, EBodyPart.Chest),
    new Trial(-0.36f,0.93f,1.51f,119.01f,49.70f, EBodyPart.Chest),
    new Trial(0.38f,-0.92f,1.97f,114.82f,51.82f, EBodyPart.Chest),
    new Trial(-0.02f,1.00f,1.74f,116.97f,51.92f, EBodyPart.Head),
    new Trial(0.43f,-0.90f,1.26f,115.88f,51.80f, EBodyPart.Stomach),
    new Trial(-0.51f,0.86f,1.40f,140.95f,39.56f, EBodyPart.Chest),
    new Trial(-0.52f,0.85f,0.84f,128.77f,44.31f, EBodyPart.Chest),
    new Trial(0.55f,-0.83f,2.00f,115.73f,51.86f, EBodyPart.LeftArm)
  };
  // First attempt of each moving series from 2.4.0.
  static readonly Trial[] december={
    new Trial(-1.00f,0.07f,0.40f,127.91f,196.73f,EBodyPart.LeftLeg,2453244397u), // #1
    new Trial(0.33f,0.94f,0.33f,129.50f,196.48f,EBodyPart.LeftArm,4190760611u), // #2
    new Trial(0.23f,0.97f,0.72f,128.44f,196.83f,EBodyPart.Head,1095425485u), // #3
    new Trial(0.93f,0.36f,1.18f,128.50f,196.68f,EBodyPart.LeftLeg,1266891490u), // #4
    new Trial(-1.00f,0.10f,0.95f,130.32f,43.10f,EBodyPart.Chest,1308321859u), // #5
    new Trial(0.05f,-1.00f,1.02f,137.44f,16.32f,EBodyPart.Chest,3497526184u), // #7
    new Trial(-0.71f,0.70f,2.00f,128.49f,196.59f,EBodyPart.Stomach,4266784169u), // #9
    new Trial(-0.92f,-0.39f,2.00f,121.92f,38.26f,EBodyPart.Chest,3335344769u), // #11
    new Trial(-0.46f,0.89f,1.93f,89.13f,51.89f,EBodyPart.Head,4269735325u), // #12
    new Trial(0.98f,-0.21f,0.20f,86.72f,8.71f,EBodyPart.Chest,3092444951u), // #13
    new Trial(-0.99f,0.15f,0.19f,85.82f,51.84f,EBodyPart.LeftLeg,1407429157u), // #14
    new Trial(0.95f,0.31f,0.77f,130.80f,7.61f,EBodyPart.Chest,1619139585u), // #16
    new Trial(0.53f,-0.85f,2.00f,150.00f,31.54f,EBodyPart.Chest,2795836911u), // #18
    new Trial(0.99f,0.16f,0.94f,115.19f,1.29f,EBodyPart.Chest,2876334770u), // #19
    new Trial(0.98f,-0.20f,0.78f,87.02f,51.83f,EBodyPart.Stomach,2808195965u), // #20
    new Trial(0.79f,0.62f,1.42f,87.73f,51.88f,EBodyPart.Head,1065526429u), // #21
    new Trial(-0.87f,-0.49f,0.48f,142.67f,30.39f,EBodyPart.Chest,1734077806u), // #28
    new Trial(-0.99f,-0.15f,0.84f,129.21f,4.98f,EBodyPart.Chest,3953044109u), // #31
    new Trial(-0.83f,0.56f,1.81f,70.24f,57.84f,EBodyPart.Chest,2857253022u), // #33
    new Trial(0.99f,0.16f,0.98f,83.46f,52.64f,EBodyPart.Stomach,4234937679u), // #34
    new Trial(-1.00f,0.09f,0.58f,69.24f,57.88f,EBodyPart.Head,1880789850u), // #37
    new Trial(0.21f,-0.98f,2.00f,99.75f,76.10f,EBodyPart.Chest,3180937157u), // #41
    new Trial(-0.56f,0.83f,2.00f,64.48f,98.61f,EBodyPart.Chest,2871392918u), // #42
  };
  // 2.4.1, 22 December. Rounded motion and settings, synthetic poses.
  static readonly Trial[] lastRaid={
    new Trial(-0.95f,-0.32f,0.94f,129.07f,196.73f,EBodyPart.LeftArm,1760463419u) {duration=1.20f,fall=2.00f,push=0.00f}, // #1
    new Trial(-0.83f,-0.56f,0.73f,148.13f,11.31f,EBodyPart.Chest,2163797532u) {duration=1.20f,fall=2.00f,push=0.00f}, // #2
    new Trial(0.75f,0.66f,1.03f,97.21f,48.04f,EBodyPart.Stomach,1333637062u) {duration=1.20f,fall=2.00f,push=0.00f}, // #3
    new Trial(-0.69f,-0.73f,1.37f,87.31f,51.85f,EBodyPart.RightLeg,1679087722u) {duration=1.20f,fall=2.00f,push=0.00f}, // #4
    new Trial(0.00f,0.00f,0.00f,87.50f,51.87f,EBodyPart.Head,941183695u) {duration=1.20f,fall=2.00f,push=0.00f}, // #5
    new Trial(0.11f,0.99f,2.00f,95.49f,48.28f,EBodyPart.Chest,4275412511u) {duration=1.20f,fall=2.00f,push=0.00f}, // #6
    new Trial(-0.83f,-0.56f,0.39f,130.30f,12.33f,EBodyPart.Chest,197836445u) {duration=1.20f,fall=2.00f,push=0.00f}, // #7
    new Trial(0.00f,0.00f,0.00f,129.15f,196.83f,EBodyPart.Stomach,1219801370u) {duration=1.20f,fall=2.00f,push=0.00f}, // #8
    new Trial(0.00f,0.00f,0.00f,128.92f,196.60f,EBodyPart.Stomach,873628117u) {duration=1.20f,fall=2.00f,push=0.00f}, // #9
    new Trial(0.00f,0.00f,0.00f,128.39f,196.75f,EBodyPart.RightLeg,4077870009u) {duration=1.20f,fall=2.00f,push=0.00f}, // #10
    new Trial(0.00f,0.00f,0.00f,145.19f,161.02f,EBodyPart.Stomach,1893269574u) {duration=1.20f,fall=2.00f,push=0.00f}, // #11
    new Trial(0.00f,0.00f,0.00f,147.99f,156.23f,EBodyPart.LeftLeg,4169269433u) {duration=1.20f,fall=2.00f,push=0.00f}, // #12
    new Trial(0.78f,0.63f,0.83f,87.32f,51.88f,EBodyPart.LeftLeg,3958532915u) {duration=1.20f,fall=2.00f,push=0.00f}, // #13
    new Trial(0.89f,0.45f,0.15f,127.38f,196.75f,EBodyPart.Stomach,3528790252u) {duration=1.20f,fall=1.00f,push=0.00f}, // #14
    new Trial(0.00f,0.00f,0.02f,132.21f,196.74f,EBodyPart.RightLeg,3811792851u) {duration=1.20f,fall=1.00f,push=0.00f}, // #15
    new Trial(0.00f,0.00f,0.00f,128.53f,196.65f,EBodyPart.Head,2999956685u) {duration=1.20f,fall=1.00f,push=0.00f}, // #16
    new Trial(0.00f,0.00f,0.00f,126.79f,196.81f,EBodyPart.Head,11493069u) {duration=1.20f,fall=1.00f,push=0.00f}, // #17
    new Trial(0.28f,-0.96f,2.00f,129.44f,196.56f,EBodyPart.RightLeg,2160425895u) {duration=1.20f,fall=1.00f,push=0.00f}, // #18
    new Trial(0.00f,0.00f,0.00f,87.26f,51.92f,EBodyPart.Stomach,2900459314u) {duration=1.20f,fall=1.00f,push=0.00f}, // #19
    new Trial(0.00f,0.00f,0.00f,87.41f,51.94f,EBodyPart.Stomach,671660343u) {duration=1.20f,fall=1.00f,push=0.00f}, // #20
    new Trial(0.00f,0.00f,0.00f,114.63f,51.79f,EBodyPart.Head,1545005989u) {duration=1.20f,fall=1.00f,push=0.00f}, // #21
    new Trial(-0.96f,0.26f,0.57f,116.23f,51.74f,EBodyPart.LeftLeg,2099912137u) {duration=1.20f,fall=1.00f,push=0.00f}, // #22
    new Trial(0.00f,0.00f,0.00f,115.17f,51.83f,EBodyPart.Head,3547423940u) {duration=1.20f,fall=1.00f,push=0.00f}, // #23
    new Trial(0.00f,0.00f,0.00f,145.90f,36.94f,EBodyPart.Head,841774787u) {duration=1.20f,fall=1.00f,push=0.00f}, // #24
    new Trial(0.00f,0.00f,0.00f,115.11f,51.67f,EBodyPart.RightLeg,1777332530u) {duration=1.20f,fall=1.00f,push=0.00f}, // #25
    new Trial(0.46f,-0.89f,2.00f,147.23f,36.28f,EBodyPart.Head,2583582373u) {duration=1.20f,fall=1.00f,push=0.00f}, // #26
    new Trial(0.00f,0.00f,0.00f,116.74f,51.74f,EBodyPart.Head,3542498033u) {duration=1.20f,fall=1.00f,push=0.00f}, // #27
    new Trial(0.00f,0.00f,0.00f,150.00f,26.54f,EBodyPart.Stomach,1815174049u) {duration=0.00f,fall=1.00f,push=0.00f}, // #28
    new Trial(0.00f,0.00f,0.00f,148.88f,34.62f,EBodyPart.Head,1473792451u) {duration=0.00f,fall=1.00f,push=0.00f}, // #29
    new Trial(-0.56f,-0.83f,0.97f,87.36f,51.89f,EBodyPart.Head,1833493223u) {duration=0.00f,fall=1.00f,push=0.00f}, // #30
    new Trial(0.00f,0.00f,0.00f,111.18f,42.29f,EBodyPart.Chest,2081649849u) {duration=0.00f,fall=1.00f,push=0.00f}, // #31
    new Trial(0.00f,0.00f,0.00f,86.68f,51.89f,EBodyPart.Chest,469872211u) {duration=0.00f,fall=1.00f,push=0.00f}, // #32
    new Trial(0.00f,0.00f,0.00f,88.25f,51.91f,EBodyPart.Chest,4042334575u) {duration=0.00f,fall=1.00f,push=0.00f}, // #33
    new Trial(0.00f,0.00f,0.00f,87.58f,51.87f,EBodyPart.Head,1587435973u) {duration=0.00f,fall=1.00f,push=0.00f}, // #34
    new Trial(0.00f,0.00f,0.00f,69.97f,57.91f,EBodyPart.Stomach,2079611562u) {duration=0.00f,fall=1.00f,push=0.00f}, // #35
    new Trial(0.00f,0.00f,0.00f,95.64f,47.78f,EBodyPart.Head,1452463305u) {duration=0.00f,fall=1.00f,push=0.00f}, // #36
    new Trial(0.00f,0.00f,0.00f,69.80f,57.90f,EBodyPart.Head,3732407355u) {duration=0.00f,fall=1.00f,push=0.00f}, // #37
    new Trial(0.00f,0.00f,0.00f,70.22f,57.88f,EBodyPart.Chest,3400708545u) {duration=0.00f,fall=1.00f,push=0.00f}, // #38
    new Trial(0.00f,0.00f,0.00f,150.00f,25.29f,EBodyPart.Chest,1440093668u) {duration=0.00f,fall=1.00f,push=0.00f}, // #39
    new Trial(0.00f,0.00f,0.00f,91.75f,49.39f,EBodyPart.Stomach,1895813385u) {duration=0.00f,fall=1.00f,push=1.00f}, // #40
    new Trial(0.00f,0.00f,0.00f,89.58f,50.28f,EBodyPart.Chest,2344503066u) {duration=0.00f,fall=1.00f,push=1.00f}, // #41
    new Trial(-0.65f,-0.76f,2.00f,114.75f,40.56f,EBodyPart.Head,2513690816u) {duration=0.00f,fall=1.00f,push=1.00f}, // #42
    new Trial(-0.60f,-0.80f,1.37f,101.05f,50.97f,EBodyPart.Chest,1253493458u) {duration=0.00f,fall=1.00f,push=1.00f}, // #43
    new Trial(0.00f,0.00f,0.00f,94.75f,53.84f,EBodyPart.Chest,2443215791u) {duration=0.00f,fall=1.00f,push=1.00f}, // #44
    new Trial(-0.76f,-0.65f,1.07f,69.83f,57.80f,EBodyPart.Chest,3567810915u) {duration=0.00f,fall=1.00f,push=1.00f}, // #45
    new Trial(0.93f,0.38f,0.88f,69.87f,57.89f,EBodyPart.Head,172743957u) {duration=0.00f,fall=1.00f,push=1.00f}, // #46
  };
  // 2.4.2 raid. Direction of the sampled velocity was not logged.
  static readonly Trial[] raid242={
    new Trial(0.00f,0.00f,0.000f,95.22f,48.08f,EBodyPart.Head,3922172139u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=0.000f,power=3.20f,skip=false}, // #1
    new Trial(-0.40f,-0.92f,1.919f,94.85f,48.26f,EBodyPart.Head,2675198763u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=1.919f,power=3.20f,skip=false}, // #2
    new Trial(-0.01f,-1.00f,2.000f,96.19f,47.75f,EBodyPart.Head,1069395673u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=2.122f,power=3.20f,skip=false}, // #3
    new Trial(-0.24f,-0.97f,1.225f,89.00f,42.60f,EBodyPart.LeftArm,574199171u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=1.225f,power=3.20f,skip=false}, // #4
    new Trial(-0.76f,-0.65f,1.074f,86.56f,43.12f,EBodyPart.RightLeg,2286110076u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=1.074f,power=3.20f,skip=false}, // #5
    new Trial(0.84f,0.54f,0.830f,86.06f,43.48f,EBodyPart.Head,758451025u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=0.830f,power=3.20f,skip=false}, // #6
    new Trial(0.22f,0.97f,0.662f,117.16f,51.55f,EBodyPart.LeftLeg,2654734829u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=0.662f,power=3.20f,skip=false}, // #7
    new Trial(0.00f,0.00f,0.000f,131.55f,196.47f,EBodyPart.LeftLeg,2265992540u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=0.000f,power=3.20f,skip=false}, // #8
    new Trial(-0.59f,0.81f,2.000f,128.61f,195.92f,EBodyPart.Chest,4264320279u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=3.383f,power=3.20f,skip=false}, // #9
    new Trial(-0.02f,-1.00f,0.886f,150.00f,133.10f,EBodyPart.Stomach,472314863u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=0.886f,power=3.20f,skip=false}, // #10
    new Trial(-0.21f,-0.98f,2.000f,69.53f,57.88f,EBodyPart.Chest,3257424802u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=2.328f,power=3.20f,skip=false}, // #11
    new Trial(0.89f,-0.45f,1.901f,70.02f,57.82f,EBodyPart.Stomach,288461173u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=2.258f,power=3.20f,skip=false}, // #12
    new Trial(0.12f,-0.99f,0.889f,127.75f,196.79f,EBodyPart.LeftLeg,1182206670u) {duration=0.00f,fall=1.00f,push=1.00f,sampled=0.889f,power=3.20f,skip=false}, // #13
    new Trial(0.99f,-0.11f,1.047f,105.99f,47.43f,EBodyPart.Chest,731339760u) {duration=1.20f,fall=1.00f,push=1.00f,sampled=1.047f,power=3.20f,skip=false}, // #14
    new Trial(-0.21f,-0.98f,1.288f,90.56f,53.85f,EBodyPart.Chest,2588252658u) {duration=1.20f,fall=1.00f,push=1.00f,sampled=1.288f,power=3.20f,skip=false}, // #15
    new Trial(-0.10f,-0.99f,1.125f,89.77f,53.85f,EBodyPart.LeftLeg,1644952120u) {duration=1.20f,fall=1.00f,push=1.00f,sampled=1.125f,power=3.20f,skip=false}, // #16
    new Trial(0.65f,-0.76f,1.024f,91.10f,53.83f,EBodyPart.Stomach,2634504775u) {duration=1.20f,fall=1.00f,push=1.00f,sampled=1.024f,power=3.20f,skip=false}, // #17
    new Trial(0.83f,-0.55f,2.000f,98.36f,50.41f,EBodyPart.Chest,111801836u) {duration=1.20f,fall=2.00f,push=1.00f,sampled=2.129f,power=3.20f,skip=false}, // #18
    new Trial(-0.99f,0.17f,0.186f,91.67f,53.83f,EBodyPart.Head,1790033463u) {duration=1.20f,fall=1.00f,push=0.00f,sampled=0.186f,power=3.20f,skip=false}, // #19
    new Trial(0.54f,-0.84f,1.523f,89.84f,53.82f,EBodyPart.Stomach,4254699851u) {duration=1.20f,fall=1.00f,push=0.00f,sampled=1.523f,power=3.20f,skip=false}, // #20
    new Trial(0.77f,-0.64f,1.022f,90.53f,53.89f,EBodyPart.RightLeg,4275823875u) {duration=1.20f,fall=1.00f,push=0.00f,sampled=1.022f,power=3.20f,skip=false}, // #21
    new Trial(0.25f,-0.97f,1.511f,69.69f,57.86f,EBodyPart.LeftLeg,2893013393u) {duration=1.20f,fall=1.00f,push=0.00f,sampled=1.511f,power=3.20f,skip=false}, // #22
    new Trial(-0.74f,-0.68f,1.790f,69.84f,57.86f,EBodyPart.Chest,790638122u) {duration=1.20f,fall=1.00f,push=0.00f,sampled=1.790f,power=3.20f,skip=false}, // #23
    new Trial(0.30f,-0.95f,0.501f,70.15f,57.80f,EBodyPart.Chest,1753213173u) {duration=1.20f,fall=1.00f,push=0.00f,sampled=0.501f,power=3.20f,skip=false}, // #24
    new Trial(0.13f,-0.99f,1.342f,78.01f,54.88f,EBodyPart.Chest,3885432265u) {duration=1.20f,fall=1.00f,push=0.00f,sampled=0.000f,power=3.20f,skip=true}, // #25
    new Trial(0.34f,-0.94f,0.700f,82.55f,52.98f,EBodyPart.Chest,3251783198u) {duration=1.20f,fall=1.00f,push=0.00f,sampled=0.000f,power=3.20f,skip=true}, // #26
    new Trial(0.00f,0.00f,0.000f,70.71f,57.81f,EBodyPart.Head,2365763785u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=0.000f,power=3.20f,skip=false}, // #27
    new Trial(-0.92f,-0.39f,0.646f,125.09f,40.66f,EBodyPart.Chest,2129514226u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=0.000f,power=3.20f,skip=true}, // #28
    new Trial(0.00f,-1.00f,2.000f,122.41f,41.77f,EBodyPart.Chest,1028028119u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=2.107f,power=3.20f,skip=false}, // #29
    new Trial(-0.12f,0.99f,2.000f,94.41f,53.90f,EBodyPart.Head,1855374064u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=2.093f,power=3.20f,skip=false}, // #30
    new Trial(0.00f,0.00f,0.000f,94.36f,53.88f,EBodyPart.Head,3400580105u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=0.000f,power=3.20f,skip=false}, // #31
    new Trial(-0.90f,-0.43f,1.110f,70.28f,57.86f,EBodyPart.LeftLeg,1545535695u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=1.110f,power=3.20f,skip=false}, // #32
    new Trial(1.00f,-0.02f,0.532f,69.89f,57.87f,EBodyPart.Head,2017828128u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=0.532f,power=3.20f,skip=false}, // #33
    new Trial(-0.22f,-0.97f,1.879f,71.51f,57.31f,EBodyPart.Chest,414561918u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=1.879f,power=2.00f,skip=false}, // #34
    new Trial(0.06f,1.00f,2.000f,69.55f,57.89f,EBodyPart.Head,1101633609u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=2.325f,power=2.00f,skip=false}, // #35
    new Trial(0.00f,0.00f,0.000f,69.67f,57.87f,EBodyPart.Head,167999325u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=0.000f,power=2.00f,skip=false}, // #36
    new Trial(-0.96f,0.27f,0.902f,69.74f,57.83f,EBodyPart.Head,2489365748u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=0.902f,power=2.00f,skip=false}, // #37
    new Trial(0.44f,0.90f,1.790f,100.37f,46.03f,EBodyPart.Chest,1451366095u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=1.790f,power=2.00f,skip=false}, // #38
    new Trial(0.00f,0.00f,0.000f,70.21f,57.86f,EBodyPart.Stomach,736480151u) {duration=1.20f,fall=0.40f,push=0.00f,sampled=0.000f,power=2.00f,skip=false}, // #39
  };
  static readonly Trial[] raid243={
    new Trial(.86f,.51f,.228f,114.50f,41.41f,EBodyPart.Chest,3966147632u){sampled=.228f,power=3.2f,duration=1.2f,fall=1f},
    new Trial(0,0,0,87.07f,51.89f,EBodyPart.Head,3558797735u){power=1f,fall=1f},
    new Trial(-.84f,-.55f,.918f,85.93f,51.94f,EBodyPart.Stomach,578304361u){sampled=.918f,power=1f,fall=1f},
    new Trial(-.88f,-.48f,.672f,87.82f,51.89f,EBodyPart.RightLeg,2398302346u){sampled=.672f,power=1f,fall=1f}
  };
  void Sample(uint seed,bool front,float strength,string mode,bool hz60=false){
   bool spread=mode.StartsWith("raidWide");
   bool raid=mode.StartsWith("raid");
   bool test=mode.StartsWith("test")||raid;
   bool compare=mode.StartsWith("level");
   Plugin.Twist.Value=1.5f;
   if(mode=="levelBoost"||mode=="levelMax")Plugin.Twist.Value=3f;
   bool saved=mode.StartsWith("saved")||test;
   float incline=mode=="testUp"?-14f:mode=="testDown"?14f:mode=="testCross"?12f:0f;
   bool uneven=incline!=0f||mode=="testSteps";
   float ground=uneven?1.8f:0f;
   bool airborne=mode=="testFlight";
   bool partial=mode=="testHighKnee";
   GameObject terrain=null;
   if(uneven){
    terrain=new GameObject("Terrain");
    for(int i=0;i<(mode=="testSteps"?15:1);i++){
     var surface=GameObject.CreatePrimitive(PrimitiveType.Cube);
     surface.transform.SetParent(terrain.transform);
     if(mode=="testSteps"){
      surface.transform.localScale=new Vector3(8,.20f,.30f);
      surface.transform.position=new Vector3(0,ground-.1f-.12f*(i-3),.30f*(i-3));
     }else{
      var rot=Quaternion.AngleAxis(incline,mode=="testCross"?Vector3.forward:Vector3.right);
      surface.transform.localScale=new Vector3(8,.2f,8);
      surface.transform.SetPositionAndRotation(Vector3.up*ground-rot*(Vector3.up*.1f),rot);
     }
    }
   }
   LabClock.Step=!hz60 && (mode.StartsWith("live")||saved)?1f/50f:1f/60f;
   bool release=mode=="stairs" || mode=="slope";
   bool standing=mode!="floor" && !release;
   Plugin.FallSpeed.Value=mode.StartsWith("gentle")?.4f:mode.StartsWith("rapid")?2f:.63f;
   GameObject platform=null;
   if(release){
    GameObject Box(Vector3 pos,Vector3 size,float pitch=0){
     var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
     o.transform.SetParent(go.transform);
     o.transform.position=pos;
     o.transform.localScale=size;
     o.transform.rotation=Quaternion.AngleAxis(pitch,Vector3.right);
     return o;
    }
    platform=Box(Vector3.up*2.9f,new Vector3(8,.2f,8));
    if(mode=="stairs"){
     for(int i=-5;i<10;i++){
      float h=1.65f-i*.18f;
      Box(new Vector3(0,h*.5f,i*.30f),new Vector3(8,h,.30f));
     }
    }else Box(Vector3.up*1.35f,new Vector3(8,.2f,6),40);
   }
   LabClock.Now=0;Plugin.Strength.Value=strength;Plugin.StumbleChance.Value=mode=="immediate"||mode=="gentle"||mode=="rapid"?0:100;
   Plugin.StumbleSpeed.Value=mode=="slow"?.4f:mode=="fast"||mode=="max"?2f:1f;
   Plugin.StumbleDuration.Value=mode=="short"?.25f:mode=="long"||mode=="max"?1.2f:0f;
   bool live=mode.StartsWith("live");
   bool running=mode.StartsWith("run");
   bool mid=running||mode.StartsWith("mid")||(saved&&mode!="savedstill");
   var motion=mode.Replace("raid","").Replace("Wide","").Replace("test","").Replace("run","").Replace("saved","").Replace("mid","").Replace("live","").Replace("NoSteps","");
   Vector3 velocity=motion=="retreat"?-Vector3.forward*1.35f:motion=="forward"?Vector3.forward*1.35f:
    motion=="left"?-Vector3.right*1.25f:motion=="right"?Vector3.right*1.25f:
    motion=="diagonal"?new Vector3(.9f,0,-.8f):Vector3.zero;
   if(motion=="oblique" || motion=="obliqueLong" || motion=="obliqueHit")
    velocity=new Vector3((seed%2==0?1f:-1f)*(.18f+.17f*(seed%5)),0,-1);
   if(motion=="sideLong")velocity=seed%2==0?Vector3.right:-Vector3.right;
   if(test && velocity==Vector3.zero)velocity=Vector3.forward*1.35f;
   if(test && !uneven)velocity=velocity.normalized*(seed%3==0?2f:seed%3==1?.5f:1.45f);
   if(motion=="Logged"){
    // Directions (lateral, longitudinal) and speeds from 15 retreat events.
    // These are synthetic poses, not recordings of the rig or of the terrain.
    Vector3[] samples={
     new Vector3(-.04f,1.07f,-1f),new Vector3(.49f,.64f,-.87f),new Vector3(.05f,1.16f,-1f),
     new Vector3(.51f,1.10f,-.86f),new Vector3(.08f,1.90f,-1f),new Vector3(.56f,2f,-.83f),
     new Vector3(.53f,1.33f,-.85f),new Vector3(.14f,1.89f,-.99f),new Vector3(.21f,1.38f,-.98f),
     new Vector3(.24f,2f,-.97f),new Vector3(.67f,2f,-.74f),new Vector3(-.33f,1.03f,-.95f),
     new Vector3(-.65f,1.13f,-.76f),new Vector3(.16f,.76f,-.99f),new Vector3(.33f,1.21f,-.95f)};
    var reading=samples[seed-1];
    velocity=new Vector3(reading.x,0f,reading.z).normalized*reading.y;
   }
   // Second set from 2.2.2. Start with the measured direction and speed.
   if(motion=="Recent"){
    Vector3[] samples={
     new Vector3(.28f,1.07f,-.96f),new Vector3(.64f,.97f,-.77f),new Vector3(.34f,1.56f,-.94f),
     new Vector3(-.01f,1.37f,-1f),new Vector3(.08f,2f,-1f),new Vector3(.33f,1.05f,-.94f),
     new Vector3(-.59f,2f,-.80f),new Vector3(.60f,1.12f,-.80f),new Vector3(.50f,1.10f,-.87f),
     new Vector3(-.25f,1.03f,-.97f),new Vector3(.30f,2f,-.95f)};
    var reading=samples[seed-1];
    velocity=new Vector3(reading.x,0f,reading.z).normalized*reading.y;
   }
   if(running)velocity=velocity.normalized*3.4f;
   Plugin.Impact.Value=live||motion=="hit"?1f:motion=="half"?.5f:0f;
   if(live){
    Plugin.StumbleSpeed.Value=2;Plugin.StumbleDuration.Value=1.2f;
    Plugin.FallSpeed.Value=.4f;Plugin.Duration.Value=60;
   }else Plugin.Duration.Value=40.7f;
   if(saved){
    Plugin.StumbleSpeed.Value=2f;Plugin.StumbleDuration.Value=1.2f;
    Plugin.FallSpeed.Value=1;Plugin.Duration.Value=30.9f;
   }
   if(test){
    Plugin.StumbleDuration.Value=0f;
    if(mode=="testStrong"||mode=="testLight")Plugin.Impact.Value=1f;
   }
   Plugin.BothChance.Value=saved?25f:100f;
   if(mode.EndsWith("NoSteps")||compare)Plugin.StumbleChance.Value=0f;
   Plugin.ReachChance.Value=compare||raid?100f:55f;
   Plugin.ForwardChance.Value=motion=="restOff"?0f:motion=="restMix"?50f:100f;
   if(raid){
    Plugin.Twist.Value=2f; Plugin.FallSpeed.Value=2f;
    if(motion.StartsWith("Sprint"))velocity=Vector3.forward*(2.5f+.25f*(seed%6));
    if(motion=="Recent"){
     Plugin.Twist.Value=3f;
     Plugin.StumbleDuration.Value=1.2f;
     Plugin.BothChance.Value=100f;
     Plugin.Impact.Value=seed<=5?1f:0f;
    }
    if(motion.EndsWith("Long"))Plugin.StumbleDuration.Value=1.2f;
    if(motion.StartsWith("rest")) { velocity=Vector3.zero; mid=false; }
    if(motion=="restMax" || motion=="restMassMax"){Plugin.Twist.Value=3f;Plugin.Impact.Value=1f;}
    if(motion=="restHit" || motion=="obliqueHit")Plugin.Impact.Value=1f;
   }
   bool recent=motion.StartsWith("Dec");
   bool latest=motion=="Log243";
   bool logged=motion=="Log242"||latest;
   bool last=motion=="Log241" || logged;
   bool replay=motion=="Session" || recent || last;
   Trial trial=latest?raid243[seed-1]:logged?raid242[seed-1]:last?lastRaid[seed-1]:recent?december[seed-1]:replay?session[seed-1]:default;
   if(recent || last)seed=trial.id;
   Plugin.Diagnostics.Value=recent || last || motion.StartsWith("Sprint");
   if(replay){
    velocity=trial.travel;Plugin.Twist.Value=3f;Plugin.StumbleSpeed.Value=1f;
    Plugin.Duration.Value=8f;Plugin.BothChance.Value=25f;
    if(last){
     Plugin.StumbleSpeed.Value=2f;
     Plugin.StumbleDuration.Value=trial.duration;
     Plugin.FallSpeed.Value=trial.fall;
     Plugin.Impact.Value=trial.push;
     Plugin.BothChance.Value=100f;
     if(latest && seed!=3966147632u){
      Plugin.StumbleSpeed.Value=1f;
      Plugin.ForwardChance.Value=65f;
     }
     if(logged && trial.skip)Plugin.StumbleChance.Value=0;
     if(velocity.sqrMagnitude<.0144f)mid=false;
    }
    if(recent){
     Plugin.BothChance.Value=100f;
     Plugin.StumbleSpeed.Value=motion.Contains("Fast")?2f:1f;
     Plugin.StumbleDuration.Value=motion.EndsWith("Long")?1.2f:0f;
    }
   }
   if(compare){
    Plugin.BothChance.Value=100f;Plugin.Duration.Value=8f;Plugin.FallSpeed.Value=1f;
    velocity=Vector3.forward*1.35f;
   }
   var aim=velocity.sqrMagnitude>.01f?velocity.normalized:Plugin.Impact.Value>0?-Vector3.forward:Vector3.forward;
   var hip=Bone("Pelvis",null,Vector3.zero,new Vector3(.32f,.2f,.25f),13);
   var lower=Bone("Spine1",hip,.095f*Vector3.up,new Vector3(.29f,.19f,.23f),9,22,22,26);
   var chest=Bone("Spine3",lower,.28f*Vector3.up,new Vector3(.37f,.24f,.27f),16,20,25,26);
   Bone("Head",chest,.54f*Vector3.up,new Vector3(.17f,.22f,.2f),5,40,45,42);
   var arms=new List<Rigidbody>();var knees=new List<Rigidbody>();
   foreach(int side in new[]{-1,1}){
    var s=side<0?"L":"R";
    var a=new Vector3(.098f*side,-.07f,0);
    var thigh=Bone(s+"Thigh1",hip,a,new Vector3(.15f,.4f,.16f),8,115,40,24);
    knees.Add(Bone(s+"Calf",thigh,a-.4f*Vector3.up,new Vector3(.11f,.43f,.12f),4,2,6,130));
    var pos=new Vector3(side*.255f,.469f,0);
    var arm=Bone(s+"Upperarm",chest,pos,new Vector3(.105f,.28f,.12f),2.6f,145,73,55);
    arms.Add(Bone(s+"Forearm1",arm,pos-.28f*Vector3.up,new Vector3(.092f,.31f,.10f),1.7f,138,12,0));
   }
   if(replay || motion.StartsWith("restMass")){
    // Same total as the regular rig, with the initial trunk share from 2.3.0.
    foreach(var item in all){
     var rb=item.Rigidbody;
     bool central=rb==hip || rb==lower || rb==chest;
     rb.mass*=central?.359f*75.6f/38f:.641f*75.6f/37.6f;
    }
    foreach(var j in go.GetComponentsInChildren<CharacterJoint>())
     j.massScale=j.connectedBody.mass/j.GetComponent<Rigidbody>().mass;
    Plugin.Twist.Value=3f;
   }
   Physics.SyncTransforms();
   // Rotate alternate standing trials to catch world-axis assumptions.
   var yaw=Quaternion.AngleAxis(standing && !uneven && seed%2==0?117f:0f,Vector3.up);
   velocity=yaw*velocity;aim=yaw*aim;
   var q=standing?yaw:Quaternion.AngleAxis(front?90:-90,Vector3.right);
   foreach(var link in all){
    var rb=link.Rigidbody;rb.transform.SetPositionAndRotation(q*rb.position+Vector3.up*(standing?.91f+ground+(airborne?.19f:0f):release?3.164f:.164f),q);
    rb.velocity=velocity;
   }
   if(motion=="restLean"){
    var pitch=Quaternion.AngleAxis((seed%2==0?1f:-1f)*(6f+seed%3*6f),q*Vector3.right);
    var pivot=lower.transform.position;
    foreach(var link in all){
     var rb=link.Rigidbody;
     if(rb==hip || rb.name.Contains("Thigh") || rb.name.Contains("Calf"))continue;
     rb.transform.SetPositionAndRotation(pivot+pitch*(rb.transform.position-pivot),pitch*q);
    }
   }
   // Bent swing knee, ankle already off the floor at the moment of death.
   int lifted=motion=="left"?-1:motion=="right"?1:seed%2==0?1:-1;
   if(mid){
    var shin=knees[lifted<0?0:1];
    var thigh=shin.GetComponent<Joint>().connectedBody;
    thigh.transform.rotation=q*Quaternion.AngleAxis(partial?-78f:raid?-(14f+seed%5*5f):-27f,Vector3.right);
    shin.transform.SetPositionAndRotation(thigh.transform.position+thigh.transform.rotation*(Vector3.down*.4f),
      q*Quaternion.AngleAxis(partial?42f:raid?16f+seed%4*6f:27f,Vector3.right));
   }
   if(spread){
    // Both feet nearly grounded, on opposite sides of the hip at handoff.
    bool lateral=(last || recent) && Mathf.Abs(Vector3.Dot(aim,yaw*Vector3.forward))<.72f;
    float splitAngle=last && !lateral?21f:10f+seed%5*2.5f;
    float shift=.83f*(1f-Mathf.Cos(splitAngle*Mathf.Deg2Rad));
    foreach(var b in all)b.Rigidbody.transform.position-=Vector3.up*shift;
    foreach(var shin in knees){
     var thigh=shin.GetComponent<Joint>().connectedBody;
     bool moving=shin==knees[lifted<0?0:1];
     if(lateral){
      var rotation=q*Quaternion.AngleAxis((shin==knees[0]?-1:1)*splitAngle,Vector3.forward);
      thigh.transform.rotation=rotation;
      shin.transform.SetPositionAndRotation(thigh.transform.position+rotation*(Vector3.down*.4f),rotation);
      continue;
     }
     float angle=(moving?1:-1)*splitAngle*(motion=="retreat"||motion=="Logged"||motion=="Recent"?-1:1);
     // In the wide retreat set one heel ahead and slightly elevated.
     float kneeFlex=last && moving && Vector3.Dot(aim,yaw*Vector3.forward)<-.72f ? 31f : moving?9f:0f;
     thigh.transform.rotation=q*Quaternion.AngleAxis(angle-kneeFlex,Vector3.right);
     shin.transform.SetPositionAndRotation(thigh.transform.position+thigh.transform.rotation*(Vector3.down*.4f),
       q*Quaternion.AngleAxis(angle+kneeFlex,Vector3.right));
    }
   }
   Physics.SyncTransforms();
   var c=go.AddComponent<Corpse>();c.Ragdoll._rigidbodySpawners=all.ToArray();
   var part=mode=="testLeg"?EBodyPart.LeftLeg:mode=="testArm"?EBodyPart.RightArm:
    mode=="testBelly"?EBodyPart.Stomach:EBodyPart.Chest;
   if(motion=="Recent")part=new EBodyPart[]{EBodyPart.RightLeg,EBodyPart.RightArm,EBodyPart.Stomach,
    EBodyPart.Stomach,EBodyPart.Chest,EBodyPart.RightLeg,EBodyPart.Chest,EBodyPart.LeftLeg,
    EBodyPart.Stomach,EBodyPart.Stomach,EBodyPart.Head}[seed-1];
   if(replay)part=trial.zone;
   float TotalMass(){float sum=0;foreach(var entry in all)sum+=entry.Rigidbody.mass;return sum;}
   float originalMass=TotalMass(), originalHip=hip.mass;
   float startingCore=(hip.mass+lower.mass+chest.mass)/originalMass;
   var m=go.AddComponent<Motion>();m.Begin(c,seed,part);
   if(mid){
    var l=knees[0].position+knees[0].rotation*(Vector3.down*.43f);
    var r=knees[1].position+knees[1].rotation*(Vector3.down*.43f);
    if(test && !uneven){
     // Model a visible ankle joint above the bottom of the physics collider.
     float offset=(seed%3)*.045f;
     l+=Vector3.up*offset;r+=Vector3.up*offset;
    }
    var sampled=logged?velocity.normalized*trial.sampled:velocity;
    var rising=sampled+Vector3.up*.48f;
    if(!logged || trial.sampled>0f)
     m.InheritStep(l,r,lifted<0?rising:-sampled,lifted>0?rising:-sampled,sampled,running?.21f:.28f);
   }
   int target=part==EBodyPart.LeftLeg?5:part==EBodyPart.RightArm?10:part==EBodyPart.Stomach?1:2;
   if(part==EBodyPart.Head)target=3;
   if(part==EBodyPart.RightLeg)target=9;
   if(part==EBodyPart.LeftArm)target=6;
   var struck=all[target].Rigidbody;
   var point=struck.worldCenterOfMass+q*new Vector3((seed%3-1f)*.085f,0f,.129f);
   var rag=c.Ragdoll;
   rag._hasImpulse=true;rag._impulseThrust=raid?130f:mode=="testStrong"?55f:mode=="testLight"?5f:25f;rag._impulseRigidbodySpawner=all[target];
   if(motion=="Recent" && seed<=5)rag._impulseThrust=new float[]{65.46f,44.68f,89.16f,150f,86.85f}[seed-1];
   if(replay)rag._impulseThrust=trial.force;
   if(compare)rag._impulseThrust=30f+(seed%7)*12f;
   rag._impulseDirection=q*(-Vector3.forward);
   var zone=part==EBodyPart.Head?EBodyPartColliderType.HeadCommon:part==EBodyPart.RightLeg?EBodyPartColliderType.RightCalf:part==EBodyPart.LeftLeg?EBodyPartColliderType.LeftCalf:
     part==EBodyPart.RightArm?EBodyPartColliderType.RightUpperArm:part==EBodyPart.Stomach?
     EBodyPartColliderType.RibcageLow:EBodyPartColliderType.RibcageUp;
   if(replay)m.Bullet(point,rag._impulseDirection,part==EBodyPart.LeftArm?EBodyPartColliderType.LeftUpperArm:zone,trial.damage,trial.force,150f);
   else if(compare)m.Bullet(point,rag._impulseDirection,zone,55f,rag._impulseThrust,100f);
   else
   m.Bullet(point,rag._impulseDirection,zone,raid?34f:0f,0f,raid?150f:0f);
   float massNow=TotalMass(), core=(hip.mass+lower.mass+chest.mass)/massNow;
   if(Mathf.Abs(massNow-originalMass)>.001f)throw new Exception("mass changed");
   float peakHipTravel=0;
   struck.AddForceAtPosition(rag._impulseDirection*rag._impulseThrust,point,ForceMode.Impulse);
   float early=0,land=0,retreat=0,tuck=0,advance=0,height=0,split=0,foot=0,clearance=0;
   bool grounded=false;
   float final=0,minFront=1,armDist=100,fall=0;
   float maxTilt=0,armLift=0,maxY=0,peakSpeed=0,travel=0,prevTilt=0;
   int turns=0;
   float chestLead=0, faceAtDrop=0;
   float impactTime=0,distance=0,passive=0,drop=0,atShot=0,groundPath=0;
   float anchorGap=0f,restGap=0f;
   var joints=go.GetComponentsInChildren<CharacterJoint>();
   var field=typeof(Motion).GetField("_strideTime",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
   float goal=(float)field.GetValue(m);
   float rightPeak=0,leftPeak=0,slip=0,sideTime=0,sideRun=0,firstSide=0,back=0,backRun=0,maxBack=0;
   float lastLeft=0,lastRight=0;
   int passes=0,lead=0;
   var swingField=typeof(Motion).GetField("_swingSide",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
   float landing=0,lean=0,peakGap=0,stepL=0,stepR=0;
   int liftCount=0,prevRaised=0,firstLeg=0,lastSwing=0;
   Vector3 plant=Vector3.zero;
   float drift=0,curl=0;
   float FloorAt(Vector3 xyz){
    if(mode=="testSteps")return ground-.12f*Mathf.Round(xyz.z/.30f);
    return ground+Mathf.Tan(incline*Mathf.Deg2Rad)*(mode=="testCross"?xyz.x:-xyz.z);
   }
   // Check both physical endpoints, independently of controller counters.
   int sequence=0, bestSequence=0, lastPlaced=0;
   float lastContact=-1, fastestPair=10, splitTime=0, gapSum=0;int exchanges=0;
   float[] startZ=new float[2],air=new float[2];
   bool[] upFoot=new bool[2];
   void Track(int leg,float y,float other,float z,Vector3 prev,bool active){
    int i=leg<0?0:1;
    if(active && y>.08f && other<.045f){
     if(!upFoot[i]){startZ[i]=Vector3.Dot(prev,aim);upFoot[i]=true;}
     air[i]+=LabClock.Step;
     splitTime+=LabClock.Step;
    }
    if(y>=.045f || !upFoot[i])return;
    if(air[i]>=.0399f && z-startZ[i]>.10f){
     float gap=LabClock.Now-lastContact;
     if(lastPlaced==-leg && gap>=.08f && gap<=.34f){
      sequence++;exchanges++;gapSum+=gap;fastestPair=Math.Min(fastestPair,gap);
     }else sequence=1;
     bestSequence=Math.Max(bestSequence,sequence);
     lastPlaced=leg;lastContact=LabClock.Now;
    }else {sequence=0;lastPlaced=0;}
    upFoot[i]=false;air[i]=0;
   }
   int touchdowns=0, clearSteps=0, lastClear=0, pairs=0;
   // Observe physical endpoints independently of the step controller/log.
   int landings=0, firstPair=0, sidePairs=0, opens=0, closes=0;
   bool open=false,closed=false; int closeOpen=0;
   float leftWidth=0,rightWidth=0,minWidth=1f;
   Vector3 bodyRight=q*Vector3.right;
   float across=Vector3.Dot(aim,bodyRight);
   void SideLanding(int leg,float width,float before,float distanceMoved){
    if(Mathf.Abs(across)<.69f)return;
    if(leg*across>0){
     open=distanceMoved>.10f && width-before>.06f && width>.23f;
     if(open){opens++;if(closed)closeOpen++;}
     closed=false;
    }else{
     closed=distanceMoved>.10f && before-width>.06f && width>=.09f;
     if(closed){
      closes++;
      if(open)sidePairs++;
     }
     open=false;
    }
   }
   float kneePath=0,torsoPath=0,peakSpin=0;
   float slowKnees=0,slowTurn=0,lastBank=0;
   Quaternion sampledLeft=Quaternion.identity,sampledRight=Quaternion.identity;
   Quaternion prevLeft=Quaternion.identity,prevRight=Quaternion.identity;
   var lt=knees[0].GetComponent<Joint>().connectedBody;
   var rt=knees[1].GetComponent<Joint>().connectedBody;
   var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
   var shock=(float)typeof(Motion).GetField("_shock",flags).GetValue(m);
   var tries=typeof(Motion).GetField("_rollAttempts",flags);
   var cycle=typeof(Motion).GetField("_rhythm",flags);
   var gesture=((Rhythm)cycle.GetValue(m)).Style;
   bool highL=false,highR=false;
   float fromL=0,fromR=0;
   var tuckField=typeof(Motion).GetField("_tuck",flags);
   var countField=typeof(Motion).GetField("_plants",flags);
   var reasonField=typeof(Motion).GetField("_exit",flags);
   Vector3 prevL=knees[0].position+knees[0].rotation*(Vector3.down*.43f);
   Vector3 prevR=knees[1].position+knees[1].rotation*(Vector3.down*.43f);
   bool quick=System.Environment.GetEnvironmentVariable("AGONY_RAID_ONLY")=="1";
   string trace="";
   float lastGuided=-1f;int guidedPair=0,guidedSide=0;
   float lowTime=0f,lowHold=0f,firstDrop=-1f;
   float hipStart=hip.worldCenterOfMass.y;
   float peakLean=0, leanSwing=0;
   int legSwitches=0;
   var indexField=typeof(Motion).GetField("_strideIndex",flags);
   var activeField=typeof(Motion).GetField("_striding",flags);
   for(int f=1;f<=(quick?68:release?1200:compare?480:mode=="floor"?600:live||saved?200:240);f++){
    LabClock.Now=f*LabClock.Step;
    if(release && f==120){
     m.StopForShot();atShot=hip.position.y;
     platform.SetActive(false);Physics.SyncTransforms();
     chest.AddForce(Vector3.forward*18f,ForceMode.Impulse);
    }
    if(!release||f<120||Motion.Count>0)m.Tick();
    if(release && f>=120 && Motion.Count==0){
     passive=LabClock.Now-2f;break;
    }
    if(release && f==1200) passive=-1f; // Did not settle in the observation window.
    bool during=(bool)activeField.GetValue(m);
    Physics.Simulate(LabClock.Step);
    float sink=hipStart-hip.worldCenterOfMass.y;
    if(sink>.18f && firstDrop<0)firstDrop=LabClock.Now;
    if(during && sink>.18f){
     lowTime+=LabClock.Step;
     if(hip.velocity.y>-.8f)lowHold+=LabClock.Step;
    }
    if(impactTime==0)peakHipTravel=Math.Max(peakHipTravel,Vector3.ProjectOnPlane(hip.position,Vector3.up).magnitude);
    if(compare){
     var lk=Quaternion.Inverse(lt.rotation)*knees[0].rotation;
     var rk=Quaternion.Inverse(rt.rotation)*knees[1].rotation;
     if(LabClock.Now>=1.5f){
      kneePath+=.5f*(Quaternion.Angle(prevLeft,lk)+Quaternion.Angle(prevRight,rk));
      float spin=Mathf.Abs(Vector3.Dot(chest.angularVelocity,chest.rotation*Vector3.up));
      torsoPath+=spin*LabClock.Step*Mathf.Rad2Deg;
      peakSpin=Mathf.Max(peakSpin,spin);
     }
     if(f%6==0){
      float bank=Mathf.Atan2((chest.rotation*Vector3.right).y,(chest.rotation*Vector3.forward).y)*Mathf.Rad2Deg;
      if(f>=96){
       slowKnees+=.5f*(Quaternion.Angle(sampledLeft,lk)+Quaternion.Angle(sampledRight,rk));
       slowTurn+=Mathf.Abs(Mathf.DeltaAngle(lastBank,bank));
      }
      lastBank=bank;sampledLeft=lk;sampledRight=rk;
     }
     prevLeft=lk;prevRight=rk;
    }
    if(tuckField!=null)curl=Math.Max(curl,(float)tuckField.GetValue(m));

    if(release && f>=120){
     drop=atShot-hip.position.y;
     restGap=0f;
     foreach(var joint in joints){
      float gap=Vector3.Distance(joint.transform.TransformPoint(joint.anchor),joint.connectedBody.transform.TransformPoint(joint.connectedAnchor));
      anchorGap=Math.Max(anchorGap,gap);restGap=Math.Max(restGap,gap);
     }
    }
    if(during)lastGuided=LabClock.Now;
    // Continue observing only feet already in flight for at most 80ms.
    if(during || ((highL || highR) && LabClock.Now-lastGuided<=.08001f)){
     if(during)distance=Vector3.Dot(hip.position,aim);
     var l=knees[0].position+knees[0].rotation*(Vector3.down*.43f);
     var r=knees[1].position+knees[1].rotation*(Vector3.down*.43f);
     leftPeak=Math.Max(leftPeak,l.y);rightPeak=Math.Max(rightPeak,r.y);
     float lz=Vector3.Dot(l,aim),rz=Vector3.Dot(r,aim);
     // Independent clearance at the bottom of the model's shin.
     float ly=l.y-FloorAt(l),ry=r.y-FloorAt(r);
     Track(-1,ly,ry,lz,prevL,during);Track(1,ry,ly,rz,prevR,during);
     float width=Vector3.Dot(r-l,bodyRight);
     minWidth=Math.Min(minWidth,width);
     if(during){
      // Trunk displacement along travel while exactly one heel is up.
      float tiltAlong=Vector3.Dot(chest.worldCenterOfMass-hip.worldCenterOfMass,aim);
      peakLean=Math.Max(peakLean,tiltAlong);
      if(tiltAlong>.065f && Math.Max(ly,ry)>.065f && Math.Min(ly,ry)<.045f)
       leanSwing+=LabClock.Step;
     }
     if(during && ly>.065f && !highL){leftWidth=Vector3.Dot(prevR-prevL,bodyRight);highL=true;fromL=Vector3.Dot(prevL,aim);}
     if(during && ry>.065f && !highR){rightWidth=Vector3.Dot(prevR-prevL,bodyRight);highR=true;fromR=Vector3.Dot(prevR,aim);}
     if(ly<.045f && highL){SideLanding(-1,width,leftWidth,lz-fromL);landings++;if(lz-fromL>.045f)touchdowns++;
      if(lz-fromL>.10f && lz-rz>.09f){clearSteps++;if(lastClear==1){pairs++;if(landings==2)firstPair=1;}lastClear=-1;}else lastClear=0;highL=false;}
     if(ry<.045f && highR){SideLanding(1,width,rightWidth,rz-fromR);landings++;if(rz-fromR>.045f)touchdowns++;
      if(rz-fromR>.10f && rz-lz>.09f){clearSteps++;if(lastClear==-1){pairs++;if(landings==2)firstPair=1;}lastClear=1;}else lastClear=0;highR=false;}
     if(during){guidedPair=firstPair;guidedSide=sidePairs;}
     int ahead=lz>rz+.09f?-1:rz>lz+.09f?1:0;
     int raised=l.y>r.y+.065f?-1:r.y>l.y+.065f?1:0;
     if(raised!=0 && raised!=prevRaised){liftCount++;prevRaised=raised;}
     peakGap=Math.Max(peakGap,Math.Abs(knees[0].position.y-knees[1].position.y));
     stepL=Math.Max(stepL,lz);stepR=Math.Max(stepR,rz);
     if(ahead!=0 && ahead!=lead){if(lead!=0)passes++;lead=ahead;}
     int swing=(int)swingField.GetValue(m);
     if(quick && f<=34)trace+=$" {swing}:{lz:F2}/{rz:F2}/{ly:F2}/{ry:F2}/{width:F2}/{distance:F2}";
     if(firstLeg==0)firstLeg=swing;
     if(swing!=lastSwing){if(lastSwing!=0)legSwitches++;plant=swing>0?prevL:prevR;lastSwing=swing;}
     if(during)drift=Math.Max(drift,Vector3.ProjectOnPlane((swing>0?l:r)-plant,Vector3.up).magnitude);
     prevL=l;prevR=r;
     if(f>1){
      slip+=Math.Abs(swing>0?lz-lastLeft:rz-lastRight);

     }
     lastLeft=lz;lastRight=rz;
    }
    float under=FloorAt(chest.worldCenterOfMass);
    if(impactTime==0 && chest.worldCenterOfMass.y<.33f+under){
     impactTime=LabClock.Now;
     chestLead=Vector3.Dot(chest.worldCenterOfMass-hip.worldCenterOfMass,yaw*Vector3.forward);
     faceAtDrop=(chest.rotation*Vector3.forward).y;
     landing=Vector3.Dot(chest.worldCenterOfMass,aim);
     lean=Vector3.Dot(chest.worldCenterOfMass-hip.worldCenterOfMass,aim);
    }
    final=(chest.rotation*Vector3.forward).y;
    if(Math.Abs((chest.rotation*Vector3.right).y)>.82f){
     sideTime+=LabClock.Step;sideRun+=LabClock.Step;
     if(firstSide==0 && sideRun>=.45f) firstSide=LabClock.Now;
    } else sideRun=0;
    if(final>.65f){back+=LabClock.Step;backRun+=LabClock.Step;maxBack=Math.Max(maxBack,backRun);}
    else backRun=0;
    if(f==(live||saved?10:12))early=final;
    if(f==(live||saved?25:30)){advance=Vector3.Dot(hip.position,aim);height=hip.position.y;}
    if(LabClock.Now<=.50f)split=Mathf.Max(split,Mathf.Abs(Vector3.Dot(knees[0].position-knees[1].position,aim)));
    if(LabClock.Now<=.50f)foreach(var k in knees){
     var ankle=k.position+k.rotation*(Vector3.down*.43f);
     foot=Mathf.Max(foot,Vector3.Dot(ankle,aim));clearance=Mathf.Max(clearance,ankle.y);
    }
    if(f==(live||saved?50:60))fall=final;
    if(!grounded){
     retreat=Mathf.Min(retreat,chest.worldCenterOfMass.z);
     if(chest.worldCenterOfMass.y<.33f || f==180){land=final;grounded=true;}
    }
    if(LabClock.Now>=1f && LabClock.Now<=3.5f){
     float d=Mathf.Max(Vector3.Distance(knees[0].position,chest.worldCenterOfMass),Vector3.Distance(knees[1].position,chest.worldCenterOfMass));
     tuck=tuck==0?d:Mathf.Min(tuck,d);
    }
    minFront=Mathf.Min(minFront,final*(front?-1:1));
    if(f<120)foreach(var a in arms){
     var wrist=a.worldCenterOfMass+(a.worldCenterOfMass-a.position)*.78f;
     armDist=Mathf.Min(armDist,Vector3.Distance(wrist,chest.worldCenterOfMass+chest.rotation*new Vector3(.085f,0,.129f)));
    }
    float tilt=Mathf.Asin(Mathf.Clamp((chest.rotation*Vector3.right).y,-1,1))*Mathf.Rad2Deg;
    maxTilt=Mathf.Max(maxTilt,Mathf.Abs(tilt));
    if(LabClock.Now>=2f)groundPath+=Mathf.Abs(tilt-prevTilt);travel+=Mathf.Abs(tilt-prevTilt);prevTilt=tilt;
    if(Mathf.Abs(tilt)>40) turns++;
    foreach(var a in arms) armLift=Mathf.Max(armLift,a.worldCenterOfMass.y);
    maxY=Mathf.Max(maxY,hip.worldCenterOfMass.y);
    peakSpeed=Mathf.Max(peakSpeed,chest.velocity.magnitude);
   }
   int ikTicks=(int)typeof(Motion).GetField("_ikTicks",flags).GetValue(m);
#if CANDIDATE
   if((int)indexField.GetValue(m)>3)throw new Exception("more than four attempts "+mode);
   if(last && trial.travel.sqrMagnitude<.0144f && (int)indexField.GetValue(m)>=0)throw new Exception("stationary stride");
   if(legSwitches>3 || (int)indexField.GetValue(m)+1>(int)typeof(Motion).GetField("_stepCount",flags).GetValue(m))
    throw new Exception("extra transfers");
   if(Plugin.StumbleDuration.Value>0 && goal>Plugin.StumbleDuration.Value+.0001f)throw new Exception("time budget exceeded");
   if(raid && goal>0f && ikTicks<1)throw new Exception("No knee IK ticks");
#endif
   var seconds=(float)typeof(Motion).GetField("_strideTime",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(m);
   if(mode=="floor" && !front)mode="supine";
   if(quick)Debug.Log($"TRACK {typeof(Rig).Namespace} {mode} {seed}"+trace);
   var marked=(int)typeof(Motion).GetField("_clearSteps",flags).GetValue(m);
   var markedSide=(int)typeof(Motion).GetField("_sideSteps",flags).GetValue(m);
   bool selected=(bool)typeof(Motion).GetField("_forwardFall",flags).GetValue(m);
#if CANDIDATE
   if(raid && selected!=Rhythm.Selected(Rhythm.Mix(seed ^ 2791u),Plugin.ForwardChance.Value))throw new Exception("wrong forward choice "+mode);
#endif
   Debug.Log($"RIG {typeof(Rig).Namespace} seed={seed} alternation={bestSequence} gap={(fastestPair>1?-1:fastestPair):F3} exchanges={exchanges} gapSum={gapSum:F4} splitTime={splitTime:F3} cause={typeof(Motion).GetField("_yieldReason",flags)?.GetValue(m)??"none"} groundStart={typeof(Motion).GetField("_groundStart",flags).GetValue(m):F3} groundFace={typeof(Motion).GetField("_startFace",flags).GetValue(m):F3} chestLead={chestLead:F3} faceAtDrop={faceAtDrop:F3} sampled={(logged?trial.sampled:velocity.magnitude):F3} speed={velocity.magnitude:F3} startup={Plugin.StumbleDuration.Value:F3} peakLean={peakLean:F3} leanSwing={leanSwing:F3} guidedPair={guidedPair} guidedSide={guidedSide} marked={marked+markedSide} starts={(int)indexField.GetValue(m)+1} lowHold={lowHold:F3} lowTime={lowTime:F3} firstDrop={firstDrop:F3} selected={selected} aimFront={Vector3.Dot(aim,yaw*Vector3.forward):F3} startingCore={startingCore:F3} front={front} I={strength} tilt={maxTilt:F1} over40={turns*LabClock.Step:F2}s forearmY={armLift:F2} hipY={maxY:F2} v={peakSpeed:F2} path={travel:F1} mode={(hz60?"hz60":"")}{mode} early={early:F3} land={land:F3} retreat={retreat:F3} tuck={tuck:F3} fall={fall:F2} end={final:F2} minFront={minFront:F2} dist={armDist:F2} advance={advance:F3} height={height:F3} split={split:F3} foot={foot:F3} clearance={clearance:F3} seconds={seconds:F3} target={goal:F3} distance={distance:F3} impactTime={impactTime:F3} groundPath={groundPath:F2} passive={passive:F2} drop={drop:F3} jointGap={anchorGap:F4} restGap={restGap:F4} impulse={rag._impulseThrust:F2} passes={passes} leftPeak={leftPeak:F3} rightPeak={rightPeak:F3} slip={slip:F3} side={sideTime:F2} firstSide={firstSide:F2} back={back:F2} maxBack={maxBack:F2} landing={landing:F3} lean={lean:F3} kneeGap={peakGap:F3} lifts={liftCount} stepL={stepL:F3} stepR={stepR:F3} firstLeg={firstLeg} raised={(mid?lifted:0)} touchdowns={touchdowns} clearSteps={clearSteps} pairs={pairs} firstPair={firstPair} opens={opens} closes={closes} sidePairs={sidePairs} closeOpen={closeOpen} minWidth={minWidth:F3} maxDrift={drift:F4} plants={countField.GetValue(m)} curl={curl:F3} shock={shock:F4} gesture={gesture} twist={Plugin.Twist.Value} kneePath={kneePath:F2} torsoPath={torsoPath:F2} slowKnees={slowKnees:F2} slowTurn={slowTurn:F2} peakSpin={peakSpin:F2} attempts={tries.GetValue(m)} beat={((Rhythm)cycle.GetValue(m)).Beat} reason={reasonField?.GetValue(m)??"old"} ikTicks={ikTicks} peakHipTravel={peakHipTravel:F3} core={core:F3} mass={massNow:F2} actualImpulse={Vector3.Dot(rag._impulseDirection*rag._impulseThrust,q*(-Vector3.forward)):F2}");
   m.Finish();
   if(Mathf.Abs(hip.mass-originalHip)>.001f || Mathf.Abs(TotalMass()-originalMass)>.001f)throw new Exception("restore mass");
   UnityEngine.Object.DestroyImmediate(go);
   if(terrain!=null)UnityEngine.Object.DestroyImmediate(terrain);
  }
  public static void Run(){
   for(uint i=1;i<=raid243.Length;i++){
    var t=raid243[i-1];
    new Rig().Sample(i,false,t.power,"raidLog243");
    if(t.sampled>0)new Rig().Sample(i,false,t.power,"raidWideLog243");
   }
   for(uint i=1;i<=raid242.Length;i++){
    var t=raid242[i-1];
    new Rig().Sample(i,false,t.power,"raidLog242");
    if(t.travel.sqrMagnitude>.0144f)new Rig().Sample(i,false,t.power,"raidWideLog242");
   }
   foreach(string sprint in new[]{"raidSprint","raidSprintLong"})
    for(uint i=1;i<=18;i++)new Rig().Sample(i,false,3.2f,sprint);
   for(uint i=1;i<=lastRaid.Length;i++){
    new Rig().Sample(i,false,3.2f,"raidLog241");
    if(lastRaid[i-1].travel.sqrMagnitude>.0144f)new Rig().Sample(i,false,3.2f,"raidWideLog241");
   }
   foreach(string mode in new[]{"raidSession","raidWideSession"})
    for(uint i=1;i<=session.Length;i++)new Rig().Sample(i,false,3.2f,mode);
   if(System.Environment.GetEnvironmentVariable("AGONY_RAID_ONLY")is "4" or "5") return;
   foreach(string prefix in new[]{"raid","raidWide"})
    foreach(string suffix in new[]{"Dec","DecLong","DecFast","DecFastLong"})
     for(uint i=1;i<=december.Length;i++)new Rig().Sample(i,false,3.2f,prefix+suffix);
   if(System.Environment.GetEnvironmentVariable("AGONY_RAID_ONLY")=="3"){
    foreach(string sideMode in new[]{"raidleft","raidright","raidsideLong","raiddiagonal"})
     for(uint i=1;i<=18;i++)new Rig().Sample(i,false,2f,sideMode);
    return;
   }
   foreach(string name in new[]{"raidSprint","raidSprintLong"})
    for(uint i=1;i<=18;i++)new Rig().Sample(i,false,3.2f,name,true);
   foreach(string name in new[]{"raidSession","raidWideSession"})
    for(uint i=1;i<=session.Length;i++)new Rig().Sample(i,false,3.2f,name,true);
   foreach(string mode in new[]{"raidrestOff","raidrestMax","raidrestMix"})
    for(uint i=1;i<=12;i++)new Rig().Sample(i,false,mode=="raidrestMax"?3.2f:2f,mode);
   foreach(string mode in new[]{"raidrestMass","raidrestMassMax"})
    for(uint i=1;i<=12;i++)new Rig().Sample(i,false,mode=="raidrestMassMax"?3.2f:1f,mode);
   if(System.Environment.GetEnvironmentVariable("AGONY_RAID_ONLY")=="2")return;
   foreach(string mode in new[]{"raidWideretreat","raidWideforward","raidretreat","raidforward","raidrest","raiddiagonal","raidright","raidleft","raidoblique","raidobliqueLong","raidsideLong"})
    for(uint i=1;i<=18;i++)new Rig().Sample(i,false,2f,mode);
   foreach(string mode in new[]{"raidLogged","raidWideLogged"})
    for(uint i=1;i<=15;i++)new Rig().Sample(i,false,2f,mode);
   foreach(string mode in new[]{"raidrestHit","raidobliqueHit"})
    for(uint i=1;i<=12;i++)new Rig().Sample(i,false,2f,mode);
   foreach(string mode in new[]{"raidRecent","raidWideRecent"})
    for(uint i=1;i<=11;i++)new Rig().Sample(i,false,i>9?1f:2f,mode);
   for(uint i=1;i<=12;i++)new Rig().Sample(i,false,2f,"raidrestLean");
   if(System.Environment.GetEnvironmentVariable("AGONY_RAID_ONLY")=="1")return;
   foreach(string mode in new[]{"level1","level2","level3","levelBoost","levelMax"})
    for(uint i=1;i<=12;i++)new Rig().Sample(i,false,mode=="level1"?1f:mode=="level2"?2f:mode=="levelMax"?3.2f:3f,mode);
   foreach(bool prone in new[]{false,true})
    for(uint i=1;i<=4;i++)new Rig().Sample(i,prone,1f,"floor");
   foreach(string mode in new[]{"still","forward","retreat","left","right","diagonal","hit","half","retreatNoSteps","rightNoSteps","stairs","slope",
     "livestill","liveforward","liveretreat","liveleft","liveright","livediagonal","midforward","midretreat","midleft","midright","middiagonal","savedforward","savedretreat","savedleft","savedright","saveddiagonal","savedstill","runforward","runretreat","runleft","runright","rundiagonal",
     "testforward","testretreat","testleft","testright","testdiagonal","testUp","testDown","testCross",
     "testSteps","testLeg","testArm","testBelly","testStrong","testLight","testFlight","testHighKnee"})
    for(uint i=1;i<=6;i++)new Rig().Sample(i,false,mode.StartsWith("live")?3.2f:mode.StartsWith("saved")?2f:1f,mode);
  }
 }
}
