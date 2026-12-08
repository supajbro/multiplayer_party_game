// Explicit headless authoring only; never runs on import, script reload or Play mode.
using System;
using System.IO;
using System.Linq;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Player;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class AuthorRailgunGameplay
{
    public const string Folder="Assets/_Project/Prefabs/Weapons/Railgun/";
    public const string Settings="Assets/_Project/Resources/Weapons/GnomeRailgun.asset";
    public const string Hud="Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab";
    public static void Ensure(string path)
    {if(AssetDatabase.IsValidFolder(path))return;Ensure(Path.GetDirectoryName(path).Replace('\\','/'));AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\','/'),Path.GetFileName(path));}
    public static void Ref(Object o,string field,Object value){var so=new SerializedObject(o);so.FindProperty(field).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
    public static void Float(Object o,string field,float value){var so=new SerializedObject(o);so.FindProperty(field).floatValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
    public static void Refs(Object o,string field,Object[] values){var so=new SerializedObject(o);var p=so.FindProperty(field);p.arraySize=values.Length;for(int i=0;i<values.Length;i++)p.GetArrayElementAtIndex(i).objectReferenceValue=values[i];so.ApplyModifiedPropertiesWithoutUndo();}
    public static Transform Child(Transform root,string name,Vector3 p){var go=new GameObject(name);go.transform.SetParent(root,false);go.transform.localPosition=p;return go.transform;}
    static Material Material(string name,Color c,Texture texture=null,bool smoke=false)
    {
        string path=Folder+"Materials/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m)return m;
        m=new Material(Shader.Find("Couch Guys/Railgun Energy"));m.name=name;m.SetColor("_BaseColor",c);if(texture)m.SetTexture("_BaseMap",texture);m.SetFloat("_DstBlend",smoke?10:1);AssetDatabase.CreateAsset(m,path);return m;
    }
    static Mesh Torus()
    {
        var old=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"Meshes/ShockwaveRing.asset");if(old)return old;
        const int N=48,K=6;var v=new Vector3[N*K];var uv=new Vector2[v.Length];var tri=new int[N*K*6];int at=0;
        for(int i=0;i<N;i++)for(int j=0;j<K;j++){float a=i*2*Mathf.PI/N,b=j*2*Mathf.PI/K;v[i*K+j]=new Vector3(Mathf.Cos(a)*(1f+.026f*Mathf.Cos(b)),Mathf.Sin(a)*(1f+.026f*Mathf.Cos(b)),.026f*Mathf.Sin(b));uv[i*K+j]=new Vector2(i/(float)N,j/(float)K);}
        for(int i=0;i<N;i++)for(int j=0;j<K;j++){int a=i*K+j,b=((i+1)%N)*K+j,c=((i+1)%N)*K+(j+1)%K,d=i*K+(j+1)%K;foreach(int x in new[]{a,b,c,a,c,d})tri[at++]=x;}
        var m=new Mesh{name="RailgunShockwaveRing",vertices=v,uv=uv,triangles=tri};m.RecalculateNormals();m.RecalculateBounds();AssetDatabase.CreateAsset(m,Folder+"Meshes/ShockwaveRing.asset");return m;
    }
    static Transform Ring(Transform parent,string name,Mesh mesh,Material material,float radius)
    {var t=Child(parent,name,Vector3.zero);t.localScale=Vector3.one*radius;t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;return t;}
    static LineRenderer Line(Transform parent,string name,Material mat,int points,float width)
    {var t=Child(parent,name,Vector3.zero);var l=t.gameObject.AddComponent<LineRenderer>();l.useWorldSpace=false;l.positionCount=points;l.widthMultiplier=width;l.numCapVertices=3;l.numCornerVertices=2;l.sharedMaterial=mat;l.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;l.receiveShadows=false;return l;}
    static ParticleSystem Particles(Transform parent,string name,Material mat,bool smoke)
    {
        var t=Child(parent,name,smoke?new Vector3(0,.30f,.36f):Vector3.zero);t.localRotation=Quaternion.Euler(-90,0,0);
        var ps=t.gameObject.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;main.playOnAwake=false;main.loop=smoke;main.duration=smoke?2f:.3f;main.startLifetime=smoke?new ParticleSystem.MinMaxCurve(.6f,1.2f):new ParticleSystem.MinMaxCurve(.08f,.22f);main.startSpeed=smoke?new ParticleSystem.MinMaxCurve(.10f,.22f):new ParticleSystem.MinMaxCurve(1.2f,4f);main.startSize=smoke?new ParticleSystem.MinMaxCurve(.025f,.065f):new ParticleSystem.MinMaxCurve(.006f,.016f);main.startColor=smoke?new Color(.5f,.54f,.6f,.5f):new Color(1f,.65f,.06f);main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=smoke?32:40;
        var emission=ps.emission;emission.rateOverTime=smoke?14f:0f;if(!smoke)emission.SetBursts(new[]{new ParticleSystem.Burst(0f,24)});
        var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=smoke?13:45;shape.radius=smoke?.025f:.04f;
        var size=ps.sizeOverLifetime;size.enabled=smoke;size.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0,.4f,1,2f));
        var color=ps.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(smoke?.45f:1f,.12f),new GradientAlphaKey(0,1)});color.color=new ParticleSystem.MinMaxGradient(gradient);
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=mat;return ps;
    }
    static RectTransform Rect(Transform parent,string name,Vector2 pos,Vector2 size)
    {var go=new GameObject(name,typeof(RectTransform));var rt=(RectTransform)go.transform;rt.SetParent(parent,false);rt.anchorMin=rt.anchorMax=new Vector2(.5f,.5f);rt.anchoredPosition=pos;rt.sizeDelta=size;return rt;}
    static Text Text(Transform parent,string name,string value,Vector2 pos,Vector2 size,int fontSize,Color color)
    {var t=Rect(parent,name,pos,size).gameObject.AddComponent<Text>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.text=value;t.fontSize=fontSize;t.fontStyle=FontStyle.Bold;t.color=color;t.alignment=TextAnchor.MiddleLeft;t.raycastTarget=false;return t;}
    static Slider Bar(Transform parent,string name,float y,Color c)
    {
        Text(parent,name+"Label",name.ToUpperInvariant(),new Vector2(-111,y),new Vector2(80,18),12,new Color(.75f,.83f,.94f));
        var rt=Rect(parent,name,new Vector2(41,y),new Vector2(205,13));var bg=rt.gameObject.AddComponent<Image>();bg.color=new Color(.025f,.045f,.08f,.95f);bg.raycastTarget=false;
        var fill=Rect(rt,"Fill",Vector2.zero,Vector2.zero);fill.anchorMin=Vector2.zero;fill.anchorMax=Vector2.one;fill.offsetMin=new Vector2(2,2);fill.offsetMax=new Vector2(-2,-2);var im=fill.gameObject.AddComponent<Image>();im.color=c;im.raycastTarget=false;
        var slider=rt.gameObject.AddComponent<Slider>();slider.fillRect=fill;slider.minValue=0;slider.maxValue=1;slider.value=.65f;slider.interactable=false;slider.transition=Selectable.Transition.None;return slider;
    }
    public static void Refine(int pass)
    {
        if(pass<3)return;
        var soft=new Texture2D(32,64,TextureFormat.RGBA32,false);
        for(int y=0;y<64;y++)for(int x=0;x<32;x++){float d=(y-31.5f)/31.5f;soft.SetPixel(x,y,new Color(1,1,1,Mathf.Exp(-d*d*7f)));}soft.Apply();
        string profile=Folder+"Materials/BeamSoftProfile.png";File.WriteAllBytes(profile,soft.EncodeToPNG());Object.DestroyImmediate(soft);AssetDatabase.ImportAsset(profile);var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(profile);
        var pulse=PrefabUtility.LoadPrefabContents(Folder+"RailgunPulse.prefab");
        string[] names={"WhiteHotCentre","GoldenPulse","OrangeEnergyTrail"};Color[] colours={new Color(2.8f,2.65f,2.25f),new Color(2.1f,.72f,.01f),new Color(1f,.17f,.003f,.4f)};float[] widths=pass>=4?new[]{.035f,.115f,.30f}:new[]{.025f,.09f,.25f};
        for(int i=0;i<3;i++){var line=pulse.GetComponentsInChildren<LineRenderer>().First(l=>l.name==names[i]);var material=Material("RailgunBeam"+i,colours[i],texture);material.SetColor("_BaseColor",colours[i]);line.sharedMaterial=material;line.widthMultiplier=widths[i];EditorUtility.SetDirty(material);}
        Float(pulse.GetComponent<RailgunPulse>(),"m_ringRadius",.46f);Float(pulse.GetComponent<RailgunPulse>(),"m_lifetime",pass>=4?.21f:.24f);
        PrefabUtility.SaveAsPrefabAsset(pulse,Folder+"RailgunPulse.prefab");PrefabUtility.UnloadPrefabContents(pulse);
        var equipped=PrefabUtility.LoadPrefabContents(Folder+"GnomeRailgunEquipped.prefab");var visual=equipped.GetComponent<RailgunVisual>();Float(visual,"m_chargedEmission",pass>=4?3f:5.5f);Float(visual,"m_travellingRingRadius",.042f);
        if(pass>=4){var vs=new SerializedObject(visual);vs.FindProperty("m_energyColour").colorValue=new Color(1f,.12f,.004f);vs.ApplyModifiedPropertiesWithoutUndo();}
        var smoke=equipped.GetComponentsInChildren<ParticleSystem>(true).First(ps=>ps.name=="OverheatSmoke");smoke.transform.localPosition=new Vector3(.065f,.30f,.36f);
        var main=smoke.main;main.startSize=new ParticleSystem.MinMaxCurve(.045f,.085f);main.startLifetime=new ParticleSystem.MinMaxCurve(.9f,1.5f);main.startSpeed=new ParticleSystem.MinMaxCurve(.18f,.32f);main.startColor=new Color(.6f,.65f,.72f,.8f);
        var emission=smoke.emission;emission.rateOverTime=10;var sm=smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial;sm.SetColor("_BaseColor",pass>=4?new Color(1f,1.05f,1.1f,.9f):new Color(.7f,.75f,.82f,.8f));EditorUtility.SetDirty(sm);
        PrefabUtility.SaveAsPrefabAsset(equipped,Folder+"GnomeRailgunEquipped.prefab");PrefabUtility.UnloadPrefabContents(equipped);
        if(pass>=4)
        {
            var hudRoot=PrefabUtility.LoadPrefabContents(Hud);var hud=hudRoot.GetComponent<PlayerWeaponHudView>();Ref(hud,"m_railgunEnergyText",hud.GetComponentsInChildren<Text>(true).First(t=>t.name=="EnergyLabel"));Ref(hud,"m_railgunHeatText",hud.GetComponentsInChildren<Text>(true).First(t=>t.name=="HeatLabel"));
            foreach(var t in hud.GetComponentsInChildren<Text>(true).Where(t=>t.name=="EnergyLabel"||t.name=="HeatLabel"))t.fontSize=11;
            PrefabUtility.SaveAsPrefabAsset(hudRoot,Hud);PrefabUtility.UnloadPrefabContents(hudRoot);
            Ensure("Assets/_Project/Settings/Weapons");string reticlePath="Assets/_Project/Settings/Weapons/GnomeRailgunReticle.asset";var reticle=AssetDatabase.LoadAssetAtPath<ReticleSettings>(reticlePath);
            if(!reticle){reticle=ScriptableObject.CreateInstance<ReticleSettings>();AssetDatabase.CreateAsset(reticle,reticlePath);Float(reticle,"m_defaultSize",20);Float(reticle,"m_centreDotSize",3);Float(reticle,"m_shootingExpansion",16);}
            var config=AssetDatabase.LoadAssetAtPath<GnomeRailgunSettings>(Settings);var so=new SerializedObject(config);so.FindProperty("m_weapon").FindPropertyRelative("m_reticleSettings").objectReferenceValue=reticle;so.ApplyModifiedPropertiesWithoutUndo();
        }
        AssetDatabase.SaveAssets();
    }
    public static void Run()
    {
        try
        {
            Ensure(Folder+"Materials");Ensure(Folder+"Meshes");Ensure("Assets/_Project/Resources/Weapons");Ensure("Assets/_Project/Prefabs/QA/Railgun");
            var settings=AssetDatabase.LoadAssetAtPath<GnomeRailgunSettings>(Settings);
            if(settings)throw new Exception("Railgun settings already authored. Preserve customizations; use explicit refinement tools.");
            settings=ScriptableObject.CreateInstance<GnomeRailgunSettings>();AssetDatabase.CreateAsset(settings,Settings);
            var soft=new Texture2D(64,64,TextureFormat.RGBA32,false);for(int y=0;y<64;y++)for(int x=0;x<64;x++){float r=new Vector2((x-31.5f)/31.5f,(y-31.5f)/31.5f).magnitude;soft.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r),1.6f)));}soft.Apply();File.WriteAllBytes(Folder+"Materials/SoftParticle.png",soft.EncodeToPNG());Object.DestroyImmediate(soft);AssetDatabase.ImportAsset(Folder+"Materials/SoftParticle.png");var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Materials/SoftParticle.png");
            var gold=Material("RailgunGold",new Color(3f,1.35f,.015f,1));var white=Material("RailgunWhiteHot",new Color(3.5f,3.3f,2.7f,1));var halo=Material("RailgunOrange",new Color(2f,.3f,.005f,1));var smoke=Material("RailgunSmoke",new Color(.32f,.36f,.43f,1),texture,true);var sparks=Material("RailgunSpark",new Color(3f,1.5f,.03f,1),texture);
            var ringMesh=Torus();
            var pulseRoot=new GameObject("RailgunPulse");var pulse=pulseRoot.AddComponent<RailgunPulse>();
            Refs(pulse,"m_beamLayers",new Object[]{Line(pulseRoot.transform,"WhiteHotCentre",white,2,.028f),Line(pulseRoot.transform,"GoldenPulse",gold,2,.085f),Line(pulseRoot.transform,"OrangeEnergyTrail",halo,2,.18f)});
            Refs(pulse,"m_shockwaves",Enumerable.Range(0,3).Select(i=>(Object)Ring(pulseRoot.transform,"ExpandingShockwave"+i,ringMesh,gold,.08f)).ToArray());
            Refs(pulse,"m_arcs",Enumerable.Range(0,5).Select(i=>(Object)Line(pulseRoot.transform,"DischargeArc"+i,gold,12,.007f)).ToArray());
            Ref(pulse,"m_sparks",Particles(pulseRoot.transform,"MuzzleSparks",sparks,false));
            var pulsePrefab=PrefabUtility.SaveAsPrefabAsset(pulseRoot,Folder+"RailgunPulse.prefab");Object.DestroyImmediate(pulseRoot);Ref(settings,"m_pulsePrefab",pulsePrefab.GetComponent<RailgunPulse>());
            var equipped=new GameObject("Weapon_GnomeRailgun");var visual=equipped.AddComponent<RailgunVisual>();
            var geo=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"GnomeRailgun.prefab"),equipped.transform);geo.name="Variant1Model";
            var renderers=geo.GetComponentsInChildren<Renderer>();Ref(visual,"m_core",renderers.First(r=>r.name=="EnergyCore"));Ref(visual,"m_rings",renderers.First(r=>r.name=="EnergyRings"));Ref(visual,"m_vibrationRoot",geo.transform);
            Refs(visual,"m_travellingRings",Enumerable.Range(0,3).Select(i=>(Object)Ring(geo.transform,"ChargeRing"+i,ringMesh,gold,.042f)).ToArray());
            Refs(visual,"m_arcs",Enumerable.Range(0,5).Select(i=>(Object)Line(geo.transform,"ChargeArc"+i,gold,9,.003f)).ToArray());Ref(visual,"m_smoke",Particles(geo.transform,"OverheatSmoke",smoke,true));
            var equippedPrefab=PrefabUtility.SaveAsPrefabAsset(equipped,Folder+"GnomeRailgunEquipped.prefab");Object.DestroyImmediate(equipped);Ref(settings,"m_equippedPrefab",equippedPrefab);
            var pickup=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Weapons/BalloonGun/BalloonGunPickup.prefab"));PrefabUtility.UnpackPrefabInstance(pickup,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);pickup.name="GnomeRailgunPickup";
            foreach(Transform child in pickup.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
            var pickupVisual=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"GnomeRailgun.prefab"),pickup.transform);
            var pickupSo=new SerializedObject(pickup.GetComponent<WeaponPickup>());pickupSo.FindProperty("m_weaponType").enumValueIndex=Array.IndexOf(Enum.GetValues(typeof(PlayerWeaponType)),PlayerWeaponType.GnomeRailgun);pickupSo.ApplyModifiedPropertiesWithoutUndo();
            foreach(var c in pickup.GetComponents<Collider>())Object.DestroyImmediate(c);var shape=pickup.AddComponent<BoxCollider>();shape.center=new Vector3(0,.138f,.171f);shape.size=new Vector3(.275f,.447f,.685f);
            var pickupPrefab=PrefabUtility.SaveAsPrefabAsset(pickup,Folder+"GnomeRailgunPickup.prefab");Object.DestroyImmediate(pickup);Ref(settings,"m_pickupPrefab",pickupPrefab);
            // Extend the existing saved HUD, preserving every existing component and serialized field.
            var hudRoot=PrefabUtility.LoadPrefabContents(Hud);var hud=hudRoot.GetComponent<PlayerWeaponHudView>();
            var panel=Rect(hud.m_ammoPanel.transform,"RailgunEnergyAndHeat",new Vector2(0,70),new Vector2(330,116));var panelBg=panel.gameObject.AddComponent<Image>();panelBg.color=new Color(.025f,.045f,.085f,.94f);panelBg.raycastTarget=false;
            var outline=panel.gameObject.AddComponent<Outline>();outline.effectColor=new Color(1f,.64f,.08f,.8f);outline.effectDistance=Vector2.one*2;
            var title=Text(panel,"RailgunStatus","GNOME RAILGUN / HOLD TO CHARGE",new Vector2(0,37),new Vector2(306,25),14,new Color(1f,.78f,.28f));
            Ref(hud,"m_railgunPanel",panel.gameObject);Ref(hud,"m_railgunStatus",title);Ref(hud,"m_railgunCharge",Bar(panel,"Charge",11,new Color(1f,.69f,.08f)));Ref(hud,"m_railgunEnergy",Bar(panel,"Energy",-15,new Color(.2f,.78f,1f)));Ref(hud,"m_railgunHeat",Bar(panel,"Heat",-41,new Color(1f,.21f,.10f)));panel.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(hudRoot,Hud);PrefabUtility.UnloadPrefabContents(hudRoot);
            foreach(string path in new[]{"Assets/_Project/Prefabs/Player.prefab","Assets/_Project/Prefabs/Players/Player.prefab","Assets/_Project/Prefabs/Players/HoverDeliveryPlayer.prefab"})
            {var prefab=PrefabUtility.LoadPrefabContents(path);foreach(var weapon in prefab.GetComponentsInChildren<PlayerWeaponController>(true))Ref(weapon,"m_railgunSettings",settings);PrefabUtility.SaveAsPrefabAsset(prefab,path);PrefabUtility.UnloadPrefabContents(prefab);}
            // Minimal network fixtures exercise actual controller code without unrelated world systems.
            var caster=new GameObject("RailgunNetworkProbe");caster.SetActive(false);caster.AddComponent<NetworkObject>();var mount=Child(caster.transform,"GripMount",new Vector3(.3f,.8f,.25f));Child(mount,"Weapon_GrappleGun",Vector3.zero);var wc=caster.AddComponent<PlayerWeaponController>();Ref(wc,"m_railgunSettings",settings);caster.SetActive(true);PrefabUtility.SaveAsPrefabAsset(caster,"Assets/_Project/Prefabs/QA/Railgun/Caster.prefab");Object.DestroyImmediate(caster);
            var healthSettings=ScriptableObject.CreateInstance<ThiefSettings>();healthSettings.Health.MaxHealth=1000;AssetDatabase.CreateAsset(healthSettings,"Assets/_Project/Prefabs/QA/Railgun/TargetSettings.asset");
            var target=new GameObject("RailgunPenetrationTarget");target.SetActive(false);target.AddComponent<NetworkObject>();var health=target.AddComponent<ThiefHealth>();Ref(health,"m_settings",healthSettings);var col=target.AddComponent<BoxCollider>();col.center=Vector3.up*.9f;col.size=new Vector3(.7f,1.8f,.7f);var extra=target.AddComponent<SphereCollider>();extra.center=Vector3.up;extra.radius=.3f;target.SetActive(true);PrefabUtility.SaveAsPrefabAsset(target,"Assets/_Project/Prefabs/QA/Railgun/Target.prefab");Object.DestroyImmediate(target);
            AssetDatabase.SaveAssets();AssetDatabase.TryGetGUIDAndLocalFileIdentifier(pickupPrefab.GetComponent<NetworkObject>(),out string guid,out long id);File.WriteAllText("Logs/RailgunNetworkReference.txt",$"  - {{fileID: {id}, guid: {guid}, type: 3}}\n");
            File.WriteAllText("Logs/RailgunAuthoring.txt","PASS saved equipped model, pickup, pulse, charge/arcs/smoke, HUD and serialized controller settings.\n");EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
