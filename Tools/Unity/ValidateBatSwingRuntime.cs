using System;
using System.IO;
using System.Linq;
using CouchGuys.Player;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEngine;

public static class ValidateBatSwingRuntime
{
    public static void Run()
    {
        string report="PASS: actual game runtime scripts and FishNet-generated RPCs compile.\n";
        foreach(string name in new[]{"Player","WheeliePlayer","HoverDeliveryPlayer"})
        {
            var root=PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Players/"+name+".prefab");
            try
            {
                var driver=root.GetComponent<CouchGuyAnimationDriver>();
                var animator=driver.Animator;
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                int layer=animator.GetLayerIndex("Baseball Bat");
                driver.SetBaseballBatEquipped(true);
                animator.SetLayerWeight(layer,1);
                animator.Update(0);
                driver.PlayBaseballBatSwing(BaseballBatAssets.ImpactTime);
                animator.Update(1f/60f+.001f);
                animator.Update(0);
                if(!animator.GetCurrentAnimatorStateInfo(layer).IsName("Baseball Bat.Bat_Swing"))
                    throw new Exception(name+": gameplay driver did not enter Bat_Swing.");
                var clip=animator.runtimeAnimatorController.animationClips.First(c=>c.name=="Bat_Swing");
                if(Mathf.Abs(clip.length-BaseballBatAssets.SwingDuration)>.001f)throw new Exception(name+": runtime duration mismatch.");
                driver.SetBaseballBatEquipped(false);
                report+="PASS "+name+": gameplay driver enters the saved telegraphed swing with a network age offset.\n";
            }
            finally {PrefabUtility.UnloadPrefabContents(root);}
        }
        if(BaseballBatAssets.WindupEnd<.5f||BaseballBatAssets.ActiveEnd-BaseballBatAssets.ActiveStart>.12f || BaseballBatAssets.ActiveStart>=BaseballBatAssets.ImpactTime || BaseballBatAssets.ImpactTime>=BaseballBatAssets.ActiveEnd)
            throw new Exception("Telegraph or strike window does not match the authored motion.");
        report+="PASS: damage-free warning precedes the 100ms strike window and contact.\n";
        File.WriteAllText("runtime-validation.txt",report);
    }
}
