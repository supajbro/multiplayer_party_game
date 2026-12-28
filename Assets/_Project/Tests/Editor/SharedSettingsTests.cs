using System.Linq;
using CouchGuys.UI;
using CouchGuys.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Tests.Editor
{
    public sealed class SharedSettingsTests
    {
        const string Path="Assets/_Project/Prefabs/UI/Settings/SharedSettingsMenu.prefab";
        [Test] public void SharedPrefabHasEachVisibleSettingExactlyOnce()
        {
            var view=AssetDatabase.LoadAssetAtPath<SharedSettingsMenuView>(Path);
            Assert.That(view,Is.Not.Null);
            Assert.That(view.Tabs.Select(tab => tab.Title), Is.EqualTo(new[] { "Gameplay", "Video", "Audio", "Controls" }));
            Assert.That(view.Tabs.Last().Button.navigation.selectOnDown, Is.EqualTo(view.BackButton));
            var rows=view.Tabs.SelectMany(t=>t.Rows).ToArray();
            var hidden = new[]
            {
                SettingKey.ControllerSensitivity, SettingKey.ReducedMotion, SettingKey.ReticleScale, SettingKey.SettingsTextScale,
                SettingKey.Reticle, SettingKey.HitMarkers, SettingKey.InteractionPrompts, SettingKey.ReverseScroll,
                SettingKey.AllowTeammateGrabs, SettingKey.DamageNumbers
            };
            var visible = System.Enum.GetValues(typeof(SettingKey)).Cast<SettingKey>().Except(hidden).Where(key => key != SettingKey.Count);
            Assert.That(rows.Select(row => row.Key), Is.EquivalentTo(visible));
            Assert.That(view.GetComponentsInChildren<SettingsRow>(true), Is.EquivalentTo(rows));
            foreach(var row in rows){Assert.That(row.Label,Is.Not.Null);Assert.That(row.ValueLabel,Is.Not.Null);Assert.That(row.FocusControl,Is.Not.Null);}
            Assert.That(view.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),Is.True);
            var rect=(RectTransform)view.transform;Assert.That(rect.anchorMin,Is.EqualTo(Vector2.zero));Assert.That(rect.anchorMax,Is.EqualTo(Vector2.one));
            Assert.That(view.OverrideParentSorting,Is.True);
        }
        [Test] public void MainAndPauseReferenceTheSameSavedPrefab()
        {
            var shared=AssetDatabase.LoadAssetAtPath<SharedSettingsMenuView>(Path);
            var main=AssetDatabase.LoadAssetAtPath<DepotMenuController>("Assets/_Project/Prefabs/UI/DepotMenu/DepotMenuUI.prefab");
            var pause=AssetDatabase.LoadAssetAtPath<PauseMenuPresentation>("Assets/_Project/Prefabs/UI/PauseMenu.prefab");
            Assert.That(main.SharedSettingsPrefab,Is.EqualTo(shared));Assert.That(pause.SettingsPrefab,Is.EqualTo(shared));
            Assert.That(shared.GetComponent<Canvas>().sortingOrder,Is.GreaterThan(pause.GetComponent<Canvas>().sortingOrder));
        }
        [TestCase(SettingKey.MasterVolume,-5,0)]
        [TestCase(SettingKey.MasterVolume,20,1)]
        [TestCase(SettingKey.MouseSensitivity,0,.25f)]
        [TestCase(SettingKey.ReticleScale,99,1.5f)]
        [TestCase(SettingKey.SettingsTextScale,99,1.2f)]
        public void PersistedValuesAreClamped(SettingKey key,float input,float expected)=>Assert.That(GameSettings.Clamp(key,input),Is.EqualTo(expected).Within(.001));
        [Test] public void DraftAndSavedSnapshotsDoNotAlias()
        {
            var saved=GameSettings.Saved;var copy=saved.Copy();copy[SettingKey.MasterVolume]=.123f;
            Assert.That(saved[SettingKey.MasterVolume],Is.Not.EqualTo(copy[SettingKey.MasterVolume]));
            Assert.That(GameSettings.Saved[SettingKey.MasterVolume],Is.EqualTo(saved[SettingKey.MasterVolume]));
        }
        [Test] public void PreviewAndDiscardRestoreGlobalAudioAndInput()
        {
            var original=GameSettings.Saved;
            try
            {
                var draft=original.Copy();draft[SettingKey.MasterVolume]=.37f;draft[SettingKey.MuteUnfocused]=0;draft[SettingKey.MouseSensitivity]=2;draft[SettingKey.InvertY]=1;
                GameSettings.Preview(draft);Assert.That(AudioListener.volume,Is.EqualTo(.37f).Within(.001));
                Assert.That(GameSettings.AdjustLook(Vector2.one,false),Is.EqualTo(new Vector2(2,-2)));
                Assert.That(GameSettings.Equal(GameSettings.Saved,original),Is.True);GameSettings.Restore();Assert.That(GameSettings.Equal(GameSettings.Current,original),Is.True);
            }
            finally{GameSettings.Preview(original,true);}
        }
        [Test] public void DisplayDetectionIgnoresOtherSettings()
        {
            var a=GameSettings.Saved;var b=a.Copy();b[SettingKey.MasterVolume]=.12f;Assert.That(GameSettings.VideoChanged(a,b),Is.False);
            b.Width+=100;Assert.That(GameSettings.VideoChanged(a,b),Is.True);
        }
        [Test] public void DamageNumbersMergePerTargetAndIgnoreHitMarkerPreference()
        {
            var saved = GameSettings.Saved;
            var view = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WeaponReticleView>(
                "Assets/_Project/Prefabs/UI/WeaponReticle.prefab"));
            var camera = new GameObject("Damage test camera", typeof(Camera)).GetComponent<Camera>();
            try
            {
                var data = GameSettings.Defaults();
                Assert.That(data[SettingKey.DamageNumbers], Is.EqualTo(1));
                data[SettingKey.HitMarkers] = 0;
                data[SettingKey.ReducedMotion] = 0;
                GameSettings.Preview(data);
                Canvas.ForceUpdateCanvases();
                Vector3 point = camera.ViewportToWorldPoint(new Vector3(.6f, .4f, 10));
                view.ShowDamage(1, point, 12, false, camera);
                var first = view.GetComponentInChildren<DamageNumber>();
                var label = first.GetComponentInChildren<TMPro.TMP_Text>();
                var size = ((RectTransform)view.transform).rect.size;
                var expected = new Vector2(size.x * .1f, -size.y * .1f);
                Assert.That(Vector2.Distance(((RectTransform)first.transform).anchoredPosition, expected), Is.LessThan(.1f));
                Assert.That(label.rectTransform.anchoredPosition.magnitude, Is.LessThan(.1f));
                Assert.That(first.GetComponent<DamageImpactGraphic>().enabled, Is.True);
                view.ShowDamage(1, point, 12, false, camera);
                Assert.That(label.text, Is.EqualTo("24"));
                data[SettingKey.ReducedMotion] = 1;
                GameSettings.Preview(data);
                view.ShowDamage(2, point, 9, true, camera);
                Assert.That(view.GetComponentsInChildren<DamageNumber>().Length, Is.EqualTo(2));
                var second = view.GetComponentsInChildren<DamageNumber>().Single(n => n.Target == 2);
                Assert.That(second.GetComponent<DamageImpactGraphic>().enabled, Is.False);
                data[SettingKey.DamageNumbers] = 0;
                data[SettingKey.HitMarkers] = 1;
                GameSettings.Preview(data);
                view.ShowDamage(3, point, 8, false, camera);
                Assert.That(view.GetComponentsInChildren<DamageNumber>(true).Length, Is.EqualTo(2));
            }
            finally
            {
                Object.DestroyImmediate(view.gameObject);
                Object.DestroyImmediate(camera.gameObject);
                GameSettings.Preview(saved, true);
            }
        }

        [Test] public void ReticlePreferenceScalesGeometryAndKeepsHitMarkersIndependent()
        {
            var saved=GameSettings.Saved;
            var prefab=AssetDatabase.LoadAssetAtPath<CouchGuys.Gameplay.Weapons.WeaponReticleView>("Assets/_Project/Prefabs/UI/WeaponReticle.prefab");
            var view=Object.Instantiate(prefab);
            try
            {
                var data=saved.Copy();data[SettingKey.Reticle]=1;data[SettingKey.HitMarkers]=1;data[SettingKey.ReticleScale]=1;GameSettings.Preview(data);
                var settings=AssetDatabase.LoadAssetAtPath<CouchGuys.Gameplay.Weapons.ReticleSettings>("Assets/_Project/Settings/Reticles/ShotgunReticle.asset");
                view.SetSettings(settings);view.UpdatePresentation(0,Color.white);
                var serialized=new SerializedObject(view);var dot=(Image)serialized.FindProperty("m_centreDot").objectReferenceValue;
                float size=dot.rectTransform.sizeDelta.x;
                data[SettingKey.ReticleScale]=1.5f;data[SettingKey.Reticle]=0;GameSettings.Preview(data);view.SetAimScreenPoint(null);view.UpdatePresentation(0,Color.white);view.PlayHitMarker(false);
                Assert.That(dot.enabled,Is.False);Assert.That(dot.rectTransform.sizeDelta.x,Is.EqualTo(size*1.5f).Within(.01));
                var marker=(CanvasGroup)serialized.FindProperty("m_hitMarkerGroup").objectReferenceValue;
                Assert.That(marker.alpha,Is.EqualTo(1));
            }
            finally{Object.DestroyImmediate(view.gameObject);GameSettings.Preview(saved,true);}
        }
    }
}
