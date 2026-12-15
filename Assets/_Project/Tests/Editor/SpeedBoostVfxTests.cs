using CouchGuys.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class SpeedBoostVfxTests
    {
        [TestCase("Player")]
        [TestCase("Players/Player")]
        [TestCase("Players/WheeliePlayer")]
        public void PlayerUsesOneSavedReusableEffect(string path)
        {
            var player=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/"+path+".prefab");
            var effects=player.GetComponentsInChildren<PlayerSpeedBoostVfx>(true);
            Assert.That(effects.Length,Is.EqualTo(1));
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(effects[0]).gameObject,
                Is.SameAs(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/VFX/PlayerSpeedBoostVFX.prefab")));
            Assert.That(effects[0].IsVisible,Is.False,"Uncollected boost must not show lightning.");
            var mesh=effects[0].GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh.vertexCount,Is.EqualTo(378));
            Assert.That(effects[0].GetComponent<MeshRenderer>().sharedMaterial.shader.name,
                Is.EqualTo("Couch Guys/VFX/Speed Boost Lightning"));
        }
        [Test]
        public void DisablingEffectClearsPreviouslyVisibleLightning()
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/VFX/PlayerSpeedBoostVFX.prefab"));
            try
            {
                var effect=root.GetComponent<PlayerSpeedBoostVfx>();
                typeof(PlayerSpeedBoostVfx).GetMethod("Apply",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                    .Invoke(effect,new object[]{.2f,Vector3.zero});
                Assert.That(effect.IsVisible,Is.True);
                // EditMode does not dispatch the normal play-mode lifecycle automatically.
                typeof(PlayerSpeedBoostVfx).GetMethod("OnDisable",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(effect,null);
                Assert.That(effect.IsVisible,Is.False);
            }
            finally{Object.DestroyImmediate(root);}
        }
    }
}
