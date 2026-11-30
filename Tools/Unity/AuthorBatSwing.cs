using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicit batch command only. Never runs on import, reload or Play.
public static class AuthorBatSwing
{
    const string Players = "Assets/_Project/Prefabs/Players/";
    const string Folder = "Assets/_Project/Animations/BaseballBat/";
    static readonly List<string> Report = new();
    static readonly Dictionary<Transform, Quaternion> ArmBasis = new();

    public static void Build()
    {
        try
        {
            Bake("Player", false);
            Bake("WheeliePlayer", true);
            Validate("HoverDeliveryPlayer", false);
            AssetDatabase.SaveAssets();
            File.WriteAllLines("validation.txt", Report);
        }
        catch (Exception e) { File.WriteAllText("validation.txt", e.ToString()); throw; }
    }

    static Transform Find(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);
    static Animator Animator(GameObject root) => root.GetComponentsInChildren<Animator>(true).First(a => a.runtimeAnimatorController != null);
    static Transform Bat(Animator animator) => animator.GetComponentsInChildren<Transform>(true).First(t => t.name == "Weapon_BaseballBat");
    static string ClipFolder(bool wheelie) => wheelie ? "Assets/_Project/Animations/Wheelie/Clips/" : Folder;

    static void Bake(string name, bool wheelie)
    {
        var root = PrefabUtility.LoadPrefabContents(Players + name + ".prefab");
        try
        {
            var animator = Animator(root);
            var bat = Bat(animator);
            var rig = Find(animator.transform, wheelie ? "Wheelie" : "CouchGuy_Rig");
            string[] names = wheelie
                ? new[] { "Torso", "Head", "UpperArm.R", "Forearm.R", "Hand.R", "UpperArm.L", "Forearm.L", "Hand.L" }
                : new[] { "Torso", "Head", "UpperArm_L", "LowerArm_L", "Hand_L", "UpperArm_R", "LowerArm_R", "Hand_R" };
            var bones = names.Select(n => Find(rig, n)).ToArray();
            // Preserve the imported idle, including mechanical wrists/fingers. Only eight upper-body rotations are baked.
            var idle = animator.runtimeAnimatorController.animationClips.First(c => c.name == "Idle" || c.name.EndsWith("|Idle"));
            idle.SampleAnimation(animator.gameObject, 0);
            var rest = bones.Select(b => b.localRotation).ToArray();
            foreach(int i in new[]{2,3,5,6})
            {
                Vector3 axis=bones[i].InverseTransformDirection(bones[i+1].position-bones[i].position);
                Vector3 up=bones[i].InverseTransformDirection(root.transform.forward);
                if(Vector3.Cross(axis,up).sqrMagnitude<.0001f) up=bones[i].InverseTransformDirection(root.transform.up);
                ArmBasis[bones[i]]=Quaternion.LookRotation(axis,up);
            }
            var hand = bones[4];
            Quaternion socket = Quaternion.Inverse(hand.rotation) * bat.rotation;
            Vector3 socketOffset = Quaternion.Inverse(hand.rotation) * (bat.position - hand.position);
            float shoulder = root.transform.InverseTransformPoint(bones[2].position).y;
            float reach = Vector3.Distance(bones[2].position, bones[3].position) + Vector3.Distance(bones[3].position, hand.position);
            float size = reach / .52f;
            float spacing = Mathf.Min(.095f, .095f * bat.lossyScale.z);
            foreach (var spec in new[] { ("Bat_Ready", 1f), ("Bat_Swing", .2f), ("Bat_Heavy", 1f/3), ("Bat_Combo", .4f), ("Bat_Equip", .2f), ("Bat_Unequip", .2f) })
            {
                var curves = new AnimationCurve[bones.Length, 4];
                for (int i=0;i<bones.Length;i++) for(int c=0;c<4;c++) curves[i,c] = new AnimationCurve();
                const float bakeRate=480;
                int frames = spec.Item1=="Bat_Ready" ? 1 : Mathf.RoundToInt(spec.Item2 * bakeRate);
                var previous = new Quaternion[bones.Length];
                for (int frame=0;frame<=frames;frame++)
                {
                    float t = spec.Item1=="Bat_Ready" ? frame*spec.Item2 : frame/bakeRate;
                    for(int i=0;i<bones.Length;i++) bones[i].localRotation = rest[i];
                    float phase = spec.Item1 == "Bat_Ready" ? 0 : t / spec.Item2;
                    if(spec.Item1 == "Bat_Combo") phase = frame == frames ? 1 : (t % .2f) / .2f;
                    Pose(phase, out Vector3 grip, out Vector3 direction, out float twist);
                    if(spec.Item1 == "Bat_Heavy")
                    {
                        // Longer anticipation, then the same decisive strike and recovery.
                        phase = phase < .5f ? phase * .6666667f : .3333333f + (phase-.5f)*1.3333334f;
                        Pose(phase, out grip, out direction, out twist);
                        twist *= 1.15f;
                    }
                    if(spec.Item1 == "Bat_Equip" || spec.Item1 == "Bat_Unequip")
                    {
                        float u = Mathf.SmoothStep(0,1,spec.Item1 == "Bat_Equip" ? phase : 1-phase);
                        grip = Vector3.Lerp(new Vector3(.18f,-.46f,.1f),new Vector3(-.02f,-.32f,.22f),u);
                        direction = Vector3.Slerp(new Vector3(.3f,-.9f,.1f),new Vector3(.85f,.5f,.1f),u);
                        twist = 0;
                    }
                    bones[0].rotation = Quaternion.AngleAxis(twist, root.transform.up) * bones[0].rotation;
                    bones[1].rotation = Quaternion.AngleAxis(-twist*.3f, root.transform.up) * bones[1].rotation;
                    grip = root.transform.TransformPoint(new Vector3(grip.x*size, shoulder+grip.y*size, grip.z*size));
                    direction = root.transform.TransformDirection(direction.normalized);
                    Quaternion orientation = Quaternion.LookRotation(direction, root.transform.up) * Quaternion.Inverse(socket);
                    Vector3 offset = orientation * socketOffset;
                    float a = Vector3.Distance(bones[2].position,bones[3].position)+Vector3.Distance(bones[3].position,bones[4].position)-.002f;
                    float b = Vector3.Distance(bones[5].position,bones[6].position)+Vector3.Distance(bones[6].position,bones[7].position)-.002f;
                    for(int k=0;k<48;k++)
                    {
                        grip = bones[2].position + Vector3.ClampMagnitude(grip-offset-bones[2].position,a) + offset;
                        Vector3 support = grip + direction*spacing;
                        grip += bones[5].position + Vector3.ClampMagnitude(support-bones[5].position,b) - support;
                    }
                    Solve(bones[2],bones[3],bones[4],grip-offset,grip+root.transform.right*.45f-root.transform.up*.35f);
                    bones[4].rotation = orientation;
                    Solve(bones[5],bones[6],bones[7],grip+direction*spacing,grip-root.transform.right*.45f-root.transform.up*.35f);
                    bones[7].rotation = orientation;
                    for(int i=0;i<bones.Length;i++)
                    {
                        Quaternion q=bones[i].localRotation;
                        if(frame>0 && Quaternion.Dot(previous[i],q)<0) q=new Quaternion(-q.x,-q.y,-q.z,-q.w);
                        previous[i]=q;
                        for(int c=0;c<4;c++) curves[i,c].AddKey(t,q[c]);
                    }
                }
                string path = ClipFolder(wheelie)+spec.Item1+".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                bool create = clip == null;
                if(create) clip = new AnimationClip(); else clip.ClearCurves();
                clip.name=spec.Item1; clip.frameRate=60;
                for(int i=0;i<bones.Length;i++) for(int c=0;c<4;c++)
                {
                    var curve=curves[i,c];
                    for(int k=0;k<curve.length;k++)
                    { AnimationUtility.SetKeyLeftTangentMode(curve,k,AnimationUtility.TangentMode.Linear); AnimationUtility.SetKeyRightTangentMode(curve,k,AnimationUtility.TangentMode.Linear); }
                    AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(AnimationUtility.CalculateTransformPath(bones[i],animator.transform),typeof(Transform),"m_LocalRotation."+"xyzw"[c]),curve);
                }
                clip.EnsureQuaternionContinuity();
                var settings=AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime=spec.Item1=="Bat_Ready"; settings.startTime=0; settings.stopTime=spec.Item2;
                AnimationUtility.SetAnimationClipSettings(clip,settings);
                if(create) AssetDatabase.CreateAsset(clip,path); else EditorUtility.SetDirty(clip);
            }
            var controller=(AnimatorController)animator.runtimeAnimatorController;
            var machine=controller.layers.First(l=>l.name=="Baseball Bat").stateMachine;
            foreach(string stateName in new[]{"Bat_Heavy","Bat_Combo","Bat_Equip","Bat_Unequip"})
            {
                var state=machine.states.Select(s=>s.state).FirstOrDefault(s=>s.name==stateName) ?? machine.AddState(stateName);
                state.motion=AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipFolder(wheelie)+stateName+".anim");
                state.writeDefaultValues=false;
            }
            EditorUtility.SetDirty(controller);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Validate(name,wheelie);
    }

    static void Pose(float p, out Vector3 grip, out Vector3 direction, out float twist)
    {
        float[] times={0,1f/6,1f/3,.5f,2f/3,5f/6,1};
        Vector3[] grips={new(-.02f,-.32f,.22f),new(.04f,-.24f,.19f),new(.20f,.08f,.18f),new(.06f,-.21f,.40f),new(-.21f,-.25f,.26f),new(-.24f,-.26f,.18f),new(-.02f,-.32f,.22f)};
        Vector3[] dirs={new(.85f,.5f,.1f),new(.6f,.7f,-.1f),new(.42f,.84f,-.35f),new(0,.06f,1),new(-.96f,.1f,.25f),new(-.75f,.3f,-.5f),new(.85f,.5f,.1f)};
        float[] twists={0,-12,-32,0,38,48,0};
        int i=0; while(i<times.Length-2 && p>times[i+1])i++;
        float u=Mathf.SmoothStep(0,1,Mathf.InverseLerp(times[i],times[i+1],p));
        grip=Vector3.Lerp(grips[i],grips[i+1],u);direction=Vector3.Slerp(dirs[i],dirs[i+1],u);twist=Mathf.Lerp(twists[i],twists[i+1],u);
    }

    static void Solve(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 pole)
    {
        Vector3 start=upper.position;
        float a=Vector3.Distance(start,lower.position),b=Vector3.Distance(lower.position,hand.position);
        Vector3 direction=(target-start).normalized;
        float d=Mathf.Clamp(Vector3.Distance(start,target),Mathf.Abs(a-b)+.0001f,a+b-.0001f);
        Vector3 bend=Vector3.ProjectOnPlane(pole-start,direction).normalized;
        float along=(a*a-b*b+d*d)/(2*d);
        Vector3 elbow=start+direction*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
        Vector3 normal=Vector3.Cross(direction,bend).normalized;
        upper.rotation=Quaternion.LookRotation(elbow-start,normal)*Quaternion.Inverse(ArmBasis[upper]);
        lower.rotation=Quaternion.LookRotation(target-lower.position,normal)*Quaternion.Inverse(ArmBasis[lower]);
    }

    static void Validate(string name, bool wheelie)
    {
        var root=PrefabUtility.LoadPrefabContents(Players+name+".prefab");
        try
        {
            var animator=Animator(root);var bat=Bat(animator);
            animator.runtimeAnimatorController.animationClips.First(c=>c.name=="Idle"||c.name.EndsWith("|Idle")).SampleAnimation(animator.gameObject,0);
            var rig=Find(animator.transform,wheelie?"Wheelie":"CouchGuy_Rig");
            var support=Find(rig,wheelie?"Hand.L":"Hand_R");
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipFolder(wheelie)+"Bat_Swing.anim");
            Require(Mathf.Abs(clip.length-.2f)<.001f,"Duration "+name);
            var lower=rig.GetComponentsInChildren<Transform>(true).Where(t=>t.name.Contains("Leg")||t.name.Contains("Foot")||t.name=="Wheel"||t.name=="Root").ToArray();
            var positions=lower.Select(t=>t.localPosition).ToArray();var rotations=lower.Select(t=>t.localRotation).ToArray();
            float maxError=0;float spacing=Mathf.Min(.095f,.095f*bat.lossyScale.z);
            for(int frame=0;frame<=120;frame++)
            {
                clip.SampleAnimation(animator.gameObject,frame/600f);
                maxError=Mathf.Max(maxError,Vector3.Distance(support.position,bat.position+bat.forward*spacing));
                for(int i=0;i<lower.Length;i++) Require(Vector3.Distance(positions[i],lower[i].localPosition)<.0001f&&Quaternion.Angle(rotations[i],lower[i].localRotation)<.05f,"Lower body moved "+name);
            }
            Require(maxError<.025f,"Support grip "+name+": "+maxError);
            foreach(var spec in new[]{("Bat_Ready",1f),("Bat_Heavy",1f/3),("Bat_Combo",.4f),("Bat_Equip",.2f),("Bat_Unequip",.2f)})
            {
                var extra=AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipFolder(wheelie)+spec.Item1+".anim");
                Require(extra!=null && Mathf.Abs(extra.length-spec.Item2)<.001f,"Missing/timing "+name+" "+spec.Item1);
                foreach(var binding in AnimationUtility.GetCurveBindings(extra))
                    Require(binding.propertyName.StartsWith("m_LocalRotation.") && !binding.path.EndsWith("/Root") && !binding.path.Contains("Hover") && !binding.path.EndsWith("/Wheel"),"Non-upper-body binding "+spec.Item1);
                for(int sample=0;sample<=120;sample++)
                {
                    extra.SampleAnimation(animator.gameObject,spec.Item2*sample/120f);
                    Require(Vector3.Distance(support.position,bat.position+bat.forward*spacing)<.025f,"Grip "+name+" "+spec.Item1+" at "+sample);
                }
            }
            var controller=(AnimatorController)animator.runtimeAnimatorController;
            var layer=controller.layers.First(l=>l.name=="Baseball Bat");
            Require(layer.stateMachine.states.First(s=>s.state.name=="Bat_Swing").state.motion==clip,"Controller binding "+name);
            int layerIndex=animator.GetLayerIndex("Baseball Bat");
            clip.SampleAnimation(animator.gameObject,.1f);var expected=Find(rig,"Torso").localRotation;
            animator.Rebind();animator.SetLayerWeight(layerIndex,1);animator.Play("Baseball Bat.Bat_Swing",layerIndex,.5f);animator.Update(0);
            Require(Quaternion.Angle(expected,Find(rig,"Torso").localRotation)<2,"Animator mask "+name);
            Report.Add($"PASS {name}: 0.2s / 12 frames, 121 grip samples, max support error {maxError:F5}m, in-place, saved controller binding and mask.");
            Report.Add("PASS ready, heavy (20 frames), combo (24 frames), equip/unequip (12 frames): saved clips, timing, upper-body bindings and 121 grip samples per clip.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void Require(bool condition,string message) { if(!condition)throw new Exception(message); }

    public static void Preview()
    {
        string[] names={"Player","WheeliePlayer","HoverDeliveryPlayer"};
        var sheet=new Texture2D(1800,1080,TextureFormat.RGB24,false);
        for(int row=0;row<names.Length;row++)
        {
            var preview=new PreviewRenderUtility();
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Players+names[row]+".prefab"));
            var materials=new List<Material>();
            try
            {
                preview.AddSingleGO(root);
                var animator=Animator(root);var bat=Bat(animator);
                foreach(var canvas in root.GetComponentsInChildren<Canvas>(true)) canvas.enabled=false;
                foreach(var ps in root.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
                foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    bool weapon=false;
                    for(var t=renderer.transform;t!=animator.transform&&t!=null;t=t.parent)
                        if(t.name.StartsWith("Weapon_") && t!=bat)weapon=true;
                    if(weapon || !renderer.transform.IsChildOf(animator.transform) || renderer is TrailRenderer || renderer is ParticleSystemRenderer) {renderer.enabled=false;continue;}
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(old=>
                    {
                        var mat=new Material(Shader.Find("Standard"));materials.Add(mat);
                        mat.color=Color.gray;
                        if(old!=null)
                        {
                            var data=new SerializedObject(old);
                            var colors=data.FindProperty("m_SavedProperties.m_Colors");
                            for(int i=0;i<colors.arraySize;i++)
                            {var e=colors.GetArrayElementAtIndex(i);if(e.FindPropertyRelative("first").stringValue=="_BaseColor")mat.color=e.FindPropertyRelative("second").colorValue;}
                            var textures=data.FindProperty("m_SavedProperties.m_TexEnvs");
                            for(int i=0;i<textures.arraySize;i++)
                            {var e=textures.GetArrayElementAtIndex(i);if(e.FindPropertyRelative("first").stringValue=="_BaseMap")mat.mainTexture=e.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;}
                        }
                        return mat;
                    }).ToArray();
                }
                bat.gameObject.SetActive(true);
                var idle=animator.runtimeAnimatorController.animationClips.First(c=>c.name=="Idle"||c.name.EndsWith("|Idle"));
                var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipFolder(row==1)+"Bat_Swing.anim");
                float height=row==1?.75f:1.2f;
                preview.camera.orthographic=true;preview.camera.orthographicSize=row==1?.85f:1.5f;
                preview.camera.transform.position=new Vector3(2.7f,height+1.1f,4.5f);
                preview.camera.transform.LookAt(new Vector3(0,height,0));
                preview.camera.nearClipPlane=.01f;preview.camera.farClipPlane=30;
                preview.camera.clearFlags=CameraClearFlags.SolidColor;preview.camera.backgroundColor=new Color(.035f,.06f,.1f);
                preview.lights[0].intensity=1.5f;preview.lights[0].transform.rotation=Quaternion.Euler(40,30,0);
                preview.lights[1].intensity=1;preview.lights[1].transform.rotation=Quaternion.Euler(340,220,0);
                float[] times={0,4f/60,6f/60,8f/60,10f/60,.2f};
                for(int i=0;i<times.Length;i++)
                {
                    idle.SampleAnimation(animator.gameObject,0);clip.SampleAnimation(animator.gameObject,times[i]);bat.gameObject.SetActive(true);
                    preview.BeginStaticPreview(new Rect(0,0,300,360));preview.Render(true);
                    var tile=preview.EndStaticPreview();sheet.SetPixels(i*300,(2-row)*360,300,360,tile.GetPixels());Object.DestroyImmediate(tile);
                }
            }
            finally {preview.Cleanup();Object.DestroyImmediate(root);foreach(var mat in materials)Object.DestroyImmediate(mat);}
        }
        sheet.Apply();File.WriteAllBytes("swing-preview.png",sheet.EncodeToPNG());Object.DestroyImmediate(sheet);
    }
}
