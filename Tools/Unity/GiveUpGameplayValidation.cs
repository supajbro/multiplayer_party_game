#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEditor;
using UnityEngine;
public static class GiveUpGameplayValidation
{
 const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 static PlayerHealth health;
 static void Set(string name,object value)=>typeof(PlayerHealth).GetField(name,Flags).SetValue(health,value);
 static T Get<T>(string name)=>(T)typeof(PlayerHealth).GetField(name,Flags).GetValue(health);
 static void Call(string name,params object[] args)=>typeof(PlayerHealth).GetMethod(name,Flags).Invoke(health,args);
 static string report="";
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);report+="PASS: "+msg+"\n";}
 static void Reset(){Get<SyncVar<float>>("m_currentHealth").Value=0;Get<SyncVar<bool>>("m_knockedDown").Value=true;Get<SyncVar<int>>("m_aiTeammateIndex").Value=-1;Get<SyncVar<NetworkObject>>("m_reviver").Value=null;Set("m_pausedRespawnRemaining",-1f);Set("m_respawnAtServerTime",130f);Set("m_lastGiveUpUpdate",100f);Set("m_giveUpLeaseUntil",0f);Set("m_giveUpCountdownMultiplier",4f);}
 static float Remaining(float now)=>Get<float>("m_respawnAtServerTime")-now;
 public static void Run(){GameObject go=null;try{
 go=new GameObject("Countdown test",typeof(NetworkObject));health=go.AddComponent<PlayerHealth>();Reset();
 Call("UpdateGiveUpCountdown",101f);Check(Mathf.Abs(Remaining(101)-29)<.001f,"Normal countdown consumes 1 second per second");
 Reset();for(int i=0;i<10;i++)Call("SetGiveUpHeldServer",true,100+i*.1f);Call("UpdateGiveUpCountdown",101f);Check(Mathf.Abs(Remaining(101)-26)<.001f,"Continuous hold consumes exactly 4 seconds in 1 second");
 Call("SetGiveUpHeldServer",false,101f);Call("UpdateGiveUpCountdown",102f);Check(Mathf.Abs(Remaining(102)-25)<.001f,"Release immediately restores normal speed without restoring lost time");
 Call("SetGiveUpHeldServer",true,102f);Call("UpdateGiveUpCountdown",102.25f);Check(Mathf.Abs(Remaining(102.25f)-24)<.001f,"Pressing again resumes 4x from the current remaining time");
 Reset();Call("SetGiveUpHeldServer",true,100f);Call("UpdateGiveUpCountdown",101f);Check(Mathf.Abs(Remaining(101)-27.95f)<.001f,"Lost release or disconnected owner expires after a bounded 0.35 second hold lease");
 Reset();Call("SetGiveUpHeldServer",true,100f);Call("PauseRespawnCountdown",100.25f);Check(Mathf.Abs(Get<float>("m_pausedRespawnRemaining")-29)<.001f,"Revive start settles accelerated time exactly before pausing");
 Call("UpdateGiveUpCountdown",110f);Check(float.IsPositiveInfinity(Get<float>("m_respawnAtServerTime")),"Holding cannot advance the paused revive countdown");
 Call("ResumeRespawnCountdown",110f);Call("UpdateGiveUpCountdown",111f);Check(Mathf.Abs(Remaining(111)-28)<.001f,"Interrupted revive resumes at normal speed with preserved remaining time");
 Reset();Get<SyncVar<float>>("m_currentHealth").Value=100;Call("SetGiveUpHeldServer",true,100f);Call("UpdateGiveUpCountdown",100.25f);Check(Mathf.Abs(Get<float>("m_respawnAtServerTime")-130)<.001f,"Living players cannot accelerate a respawn timer");
 Reset();Get<SyncVar<int>>("m_aiTeammateIndex").Value=0;Call("SetGiveUpHeldServer",true,100f);Call("UpdateGiveUpCountdown",100.25f);Check(Mathf.Abs(Get<float>("m_respawnAtServerTime")-130)<.001f,"AI teammates cannot give up");
 Reset();Set("m_respawnAtServerTime",99f);Call("SetGiveUpHeldServer",true,100f);Check(Get<float>("m_giveUpLeaseUntil")==0,"An elapsed timer cannot start another hold");
 var rpc=typeof(PlayerHealth).GetMethod("SetGiveUpHeldServerRpc",Flags);Check(rpc!=null,"Owner-only give-up RPC compiled through FishNet weaving");
 Directory.CreateDirectory("Logs");File.WriteAllText("Logs/GiveUpGameplay.txt",report);Debug.Log(report);EditorApplication.Exit(0);
 }catch(Exception e){Debug.LogException(e);Directory.CreateDirectory("Logs");File.WriteAllText("Logs/GiveUpGameplay.txt",report+"FAIL: "+e);EditorApplication.Exit(1);}finally{if(go)UnityEngine.Object.DestroyImmediate(go);}}
}
#endif
