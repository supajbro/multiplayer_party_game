using System.Linq;
using System.Reflection;
using CouchGuys.Editor;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class BaseballBatTests
    {
        [Test]
        public void AssetsSupportPhysicalNetworkPickupAndShop()
        {
            BaseballBatAuthoring.Validate();
            var config=AssetDatabase.LoadAssetAtPath<BaseballBatAssets>(BaseballBatAuthoring.Config);
            Assert.That(config.Damage,Is.EqualTo(5));
            Assert.That(config.EquippedPrefab.GetComponent<BaseballBatPresentation>(),Is.Not.Null);
            Assert.That(new SerializedObject(config.EquippedPrefab.GetComponent<BaseballBatPresentation>())
                .FindProperty("m_swingSound").objectReferenceValue,Is.Not.Null);
        }

        [Test]
        public void WheelieRaisesAndHoldsTheBatBeforeImpact()
        {
            var visual = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Players/Visuals/WheelieVisual.prefab");
            try
            {
                var animator = visual.GetComponentInChildren<Animator>(true);
                var bat = visual.GetComponent<PlayerCharacterVisual>().Weapons.m_weaponModels[(int)PlayerWeaponType.BaseballBat];
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                int layer = animator.GetLayerIndex("Baseball Bat");
                animator.SetLayerWeight(layer, 1f);
                animator.Play("Bat_Ready", layer, 0f);
                animator.Update(.1f);
                float readyHeight = bat.position.y;
                animator.CrossFadeInFixedTime("Bat_Swing", 1f / 60f, layer, 0f);
                animator.Update(0f);
                for (int frame = 1; frame <= 70; frame++)
                {
                    animator.Update(.01f);
                    if (frame == 32 || frame == 58)
                    {
                        Assert.That(bat.position.y, Is.GreaterThan(readyHeight + .20f));
                        Assert.That(bat.forward.z, Is.LessThan(-.2f));
                    }
                }
                Assert.That(bat.forward.z, Is.GreaterThan(.95f), "Bat should face forward at impact.");
            }
            finally { PrefabUtility.UnloadPrefabContents(visual); }
        }

        [TestCase("Player", false)]
        [TestCase("WheeliePlayer", true)]
        [TestCase("HoverDeliveryPlayer", false)]
        public void SwingRetainsTwoHandGripAndDoesNotAnimateTheHoverRing(string prefab, bool wheelie)
        {
            var player=PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Players/"+prefab+".prefab");
            SharedPlayerTestVisuals.Attach(player);
            try
            {
                var animator=player.GetComponent<CouchGuyAnimationDriver>().Animator;
                var rig=animator.GetComponentsInChildren<Transform>(true).First(t=>t.name==(wheelie?"Wheelie":"CouchGuy_Rig"));
                var support=rig.GetComponentsInChildren<Transform>(true).First(t=>t.name==(wheelie?"Hand.R":"Hand_R"));
                var bat=(Transform)new SerializedObject(player.GetComponent<PlayerWeaponController>())
                    .FindProperty("m_weaponModels").GetArrayElementAtIndex(5).objectReferenceValue;
                if (wheelie) Assert.That(bat.parent.parent.name, Is.EqualTo("Hand.L"));
                string folder=wheelie?"Assets/_Project/Animations/Wheelie/Clips":BaseballBatAuthoring.AnimationFolder;
                var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(folder+"/Bat_Swing.anim");
                animator.runtimeAnimatorController.animationClips.First(c=>c.name=="Idle"||c.name.EndsWith("|Idle")).SampleAnimation(animator.gameObject,0);
                Assert.That(clip.length,Is.EqualTo(BaseballBatAssets.SwingDuration).Within(.002f));
                Vector3 previous=Vector3.zero; float travel=0;
                float spacing=Mathf.Min(.095f,.095f*bat.lossyScale.z);
                for(int frame=0;frame<=120;frame++)
                {
                    float t=frame/600f;
                    clip.SampleAnimation(animator.gameObject,t);
                    Assert.That(Vector3.Distance(support.position,bat.position+bat.forward*spacing),Is.LessThan(.025f),"Support grip at "+t);
                    Vector3 tip=bat.TransformPoint(Vector3.forward*.8f);
                    if(t>0)travel+=Vector3.Distance(tip,previous);
                    previous=tip;
                }
                Assert.That(travel,Is.GreaterThan(wheelie?1f:1.5f));
                var controller=(AnimatorController)animator.runtimeAnimatorController;
                var mask=controller.layers.Single(l=>l.name=="Baseball Bat").avatarMask;
                for(int i=0;i<mask.transformCount;i++)
                {
                    string path=mask.GetTransformPath(i);
                    Assert.That(path.Length==0 || animator.transform.Find(path)!=null,Is.True,"Mask path is not relative to Animator: "+path);
                    if(mask.GetTransformPath(i).Contains("Hover") || mask.GetTransformPath(i).Contains("Leg") || mask.GetTransformPath(i).Contains("Foot"))
                        Assert.That(mask.GetTransformActive(i),Is.False,mask.GetTransformPath(i));
                }
                var torso=rig.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Torso");
                foreach(var binding in AnimationUtility.GetCurveBindings(clip))
                {
                    Assert.That(binding.propertyName,Does.StartWith("m_LocalRotation."));
                    Assert.That(binding.path,Does.Not.Contain("Hover").And.Not.Contain("Leg").And.Not.Contain("Foot").And.Not.EndsWith("/Root").And.Not.EndsWith("/Wheel"));
                }
                clip.SampleAnimation(animator.gameObject,BaseballBatAssets.ImpactTime);
                Quaternion expectedTorso=torso.localRotation;
                animator.Rebind();
                int layer=animator.GetLayerIndex("Baseball Bat");
                animator.SetLayerWeight(layer,1);
                animator.Play(Animator.StringToHash("Baseball Bat.Bat_Swing"),layer,BaseballBatAssets.ImpactTime/BaseballBatAssets.SwingDuration);
                animator.Update(0);
                Assert.That(Quaternion.Angle(expectedTorso,torso.localRotation),Is.LessThan(2f),"Masked Animator layer did not apply to the rig.");
            }
            finally{PrefabUtility.UnloadPrefabContents(player);}
        }

        [Test]
        public void ThinWallBlocksBatLineOfSightButOwnColliderDoesNot()
        {
            var player=PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Players/Player.prefab");
            var target=new GameObject("BatTestTarget");var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var health=target.AddComponent<PlayerHealth>();
                var collider=target.AddComponent<BoxCollider>();
                target.transform.position=new Vector3(50,20,52);
                wall.transform.position=new Vector3(50,20,51);wall.transform.localScale=new Vector3(2,2,.01f);
                Vector3 origin=new(50,20,50);Vector3 point=new(50,20,51.9f);
                Physics.SyncTransforms();
                var controller=player.GetComponent<PlayerWeaponController>();
                var method=typeof(PlayerWeaponController).GetMethod("BatHasLineOfSight",BindingFlags.Instance|BindingFlags.NonPublic);
                Assert.That((bool)method.Invoke(controller,new object[]{origin,point,health}),Is.False);
                wall.transform.position+=Vector3.right*5;Physics.SyncTransforms();
                Assert.That((bool)method.Invoke(controller,new object[]{origin,point,health}),Is.True);
            }
            finally{Object.DestroyImmediate(target);Object.DestroyImmediate(wall);PrefabUtility.UnloadPrefabContents(player);}
        }
    }
}
