using System;
using System.IO;
using System.Linq;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Explicit authoring only, in the isolated batch project. No import-time builders.
public static class AuthorVehicleShop
{
    public const string Folder="Assets/_Project/Prefabs/UI/VehicleShop";
    public const string MenuPath=Folder+"/VehicleShopUI.prefab", RowPath=Folder+"/VehicleShopRow.prefab";
    public const string TerminalPath="Assets/_Project/Prefabs/UI/VehicleShopTerminal.prefab";
    public static void Review(){Run();AssetDatabase.Refresh();ReviewVehicleShop.Run();}
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/delivery-purchase-unity/Assets"))throw new Exception("Isolated batch project only");
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/_Project/Prefabs/UI","VehicleShop");
        if(!AssetDatabase.IsValidFolder(Folder+"/Previews"))AssetDatabase.CreateFolder(Folder,"Previews");
        foreach(var model in new[]{"Sled","MagneticHoverboard","Truck"})
            if(!File.Exists(Folder+"/Previews/"+model+".png"))Preview(model);
        bool create=AssetDatabase.LoadAssetAtPath<GameObject>(MenuPath)==null;
        if(create)
        {
            AssetDatabase.CopyAsset(AuthorGearShop.RowPath,RowPath);
            AssetDatabase.CopyAsset(AuthorGearShop.MenuPath,MenuPath);
        }
        var args=Environment.GetCommandLineArgs();int pass=int.Parse(args[Array.IndexOf(args,"--vehicle-pass")+1]);
        if(create || pass>=2)Author(pass,create);
        var terminal=PrefabUtility.LoadPrefabContents(TerminalPath);
        try
        {
            var so=new SerializedObject(terminal.GetComponent<DispatcherMenuController>());
            so.FindProperty("m_menuPrefab").objectReferenceValue=AssetDatabase.LoadAssetAtPath<DispatcherMenuUI>(MenuPath);
            so.FindProperty("m_defaultNotice").stringValue="";
            so.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.SaveAsPrefabAsset(terminal,TerminalPath);
        }finally{PrefabUtility.UnloadPrefabContents(terminal);}
        AssetDatabase.SaveAssets();
    }
    static void Author(int pass,bool create)
    {
        float rowHeight=pass>=3?260:276;
        var row=PrefabUtility.LoadPrefabContents(RowPath);
        try
        {
            row.name="VehicleShopRow";Place(row.transform,0,0,976,rowHeight);
            var card=new SerializedObject(row.GetComponent<DispatcherDeliveryButton>());
            card.FindProperty("m_itemTitlePosition").vector2Value=new Vector2(260,-6);
            card.FindProperty("m_itemTitleSize").vector2Value=new Vector2(500,136);
            if(pass>=2)((TMP_Text)card.FindProperty("m_title").objectReferenceValue).fontSize=56;
            var desc=(TMP_Text)card.FindProperty("m_description").objectReferenceValue;
            Place(desc.transform,260,142,500,pass>=2?64:40);desc.fontSize=pass>=2?30:32;desc.textWrappingMode=TextWrappingModes.Normal;
            var reason=(TMP_Text)card.FindProperty("m_reason").objectReferenceValue;Place(reason.transform,298,204,470,48);
            Place(row.transform.Find("GearLock"),262,214,24,28);
            Place(row.transform.Find("GearSurface"),0,0,976,rowHeight);Place(row.transform.Find("GearFocus"),0,0,976,rowHeight);
            Place(row.transform.Find("GearPointer"),-20,rowHeight/2-16,16,32);
            var image=(Image)card.FindProperty("m_artwork").objectReferenceValue;Place(image.transform,pass>=2?8:16,38,pass>=2?236:220,188);
            Place(row.transform.Find("Divider"),776,40,2,rowHeight-80);
            Place(((TMP_Text)card.FindProperty("m_cost").objectReferenceValue).transform,788,rowHeight/2-38,166,76);
            card.ApplyModifiedPropertiesWithoutUndo();var le=row.GetComponent<LayoutElement>();le.preferredHeight=le.minHeight=rowHeight;
            if(pass>=4)
            {
                rowHeight=pass>=5?196:208;
                Place(row.transform,0,0,976,rowHeight);
                card.FindProperty("m_itemTitlePosition").vector2Value=new Vector2(260,-4);
                card.FindProperty("m_itemTitleSize").vector2Value=new Vector2(500,92);
                ((TMP_Text)card.FindProperty("m_title").objectReferenceValue).fontSize=48;
                Place(desc.transform,260,92,500,44);desc.fontSize=30;
                Place(reason.transform,298,140,470,48);reason.fontSize=28;reason.fontSizeMax=28;
                Place(row.transform.Find("GearLock"),262,152,24,28);
                Place(row.transform.Find("GearSurface"),0,0,976,rowHeight);Place(row.transform.Find("GearFocus"),0,0,976,rowHeight);
                Place(row.transform.Find("GearPointer"),-20,rowHeight/2-16,16,32);
                Place(image.transform,16,20,220,156);
                Place(row.transform.Find("Divider"),776,24,2,rowHeight-48);
                Place(((TMP_Text)card.FindProperty("m_cost").objectReferenceValue).transform,788,rowHeight/2-32,166,64);
                card.ApplyModifiedPropertiesWithoutUndo();le.preferredHeight=le.minHeight=rowHeight;
            }
            PrefabUtility.SaveAsPrefabAsset(row,RowPath);
        }finally{PrefabUtility.UnloadPrefabContents(row);}
        var root=PrefabUtility.LoadPrefabContents(MenuPath);
        try
        {
            root.name="VehicleShopUI";var gear=new SerializedObject(root.GetComponent<GearShopView>());
            var shop=root.transform.Find("Canvas/Shop");
            // Use serialized owner references, preserving the existing canvas and screen anchor.
            var ui=new SerializedObject(root.GetComponent<DispatcherMenuUI>());
            shop=((GameObject)ui.FindProperty("m_shopPanel").objectReferenceValue).transform;
            shop.Find("Heading").GetComponent<TMP_Text>().text="VEHICLE SHOP";
            var truck=new SerializedObject(shop.Find("Toolbox").GetComponent<DeliveryPurchaseGraphic>());truck.FindProperty("m_shape").enumValueIndex=(int)DeliveryPurchaseGraphic.Shape.Truck;truck.ApplyModifiedPropertiesWithoutUndo();
            foreach(var name in new[]{"WeaponsTab","ItemsTab","WeaponsActive","ItemsActive"})shop.Find(name).gameObject.SetActive(false);
            var count=shop.Find("CatalogueCount")?.GetComponent<TMP_Text>();
            if(count==null)
            {
                var obj=new GameObject("CatalogueCount",typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));obj.transform.SetParent(shop,false);count=obj.GetComponent<TMP_Text>();
                var source=shop.Find("PriceHeading").GetComponent<TMP_Text>();count.font=source.font;count.fontSize=32;count.color=source.color;count.raycastTarget=false;count.alignment=TextAlignmentOptions.MidlineLeft;
            }
            float listY=pass>=2?196:244, listHeight=pass>=3?692:644;
            if(pass>=5)listHeight=724;
            Place(count.transform,48,listY-44,620,40);count.text="4 VEHICLES";
            Place(shop.Find("PriceHeading"),836,listY-44,166,40);
            var scroll=(ScrollRect)gear.FindProperty("m_scroll").objectReferenceValue;
            Place(scroll.transform,24,listY,1052,listHeight);Place(scroll.viewport,0,0,1008,listHeight);
            Place(scroll.transform.Find("ListBorder"),0,0,1052,listHeight);
            Place(scroll.transform.Find("ScrollRail"),1012,8,32,listHeight-52);Place(scroll.transform.Find("MoreArrow"),1014,listHeight-28,28,20);
            var cue=(GameObject)gear.FindProperty("m_moreBelow").objectReferenceValue;
            Place(cue.transform,300,listY+listHeight+4,500,32);
            if(pass>=3)
            {
                var empty=(GameObject)gear.FindProperty("m_empty").objectReferenceValue;
                empty.GetComponent<TMP_Text>().text="NO VEHICLES AVAILABLE";
                Place(empty.transform,40,listHeight/2-45,900,90);
            }
            if(create)
            {
                gear.FindProperty("m_singleCategory").boolValue=true;
                gear.FindProperty("m_categoryGroup").stringValue="Vehicles";
                gear.FindProperty("m_categoryAction").stringValue="BUY VEHICLE";
                gear.FindProperty("m_categoryNote").stringValue="Spawns in a clear space nearby.";
                gear.FindProperty("m_emptyMessage").stringValue="NO VEHICLES AVAILABLE";
                gear.FindProperty("m_catalogueCount").objectReferenceValue=count;
                var data=gear.FindProperty("m_presentations");data.arraySize=4;
                string[] titles={"Sled","Magnetic Hoverboard","Hover Truck","Flamecouch"};
                string[] summaries={"Downhill couch hauler","Carries 1 couch","4 seats · 4 couch docks","4 seats · Supercharged speed"};
                for(int i=0;i<4;i++)
                {
                    var entry=data.GetArrayElementAtIndex(i);entry.FindPropertyRelative("Title").stringValue=titles[i];entry.FindPropertyRelative("Summary").stringValue=summaries[i];
                    entry.FindPropertyRelative("MissingIcon").objectReferenceValue=i<3?AssetDatabase.LoadAssetAtPath<Sprite>(Folder+"/Previews/"+new[]{"Sled","MagneticHoverboard","Truck"}[i]+".png"):null;
                }
            }
            if(pass>=4)
            {
                gear.FindProperty("m_categoryNote").stringValue="";
                ((TMP_Text)gear.FindProperty("m_note").objectReferenceValue).gameObject.SetActive(false);
                gear.FindProperty("m_keyWidth").floatValue=124;
                var buy=(Button)gear.FindProperty("m_buy").objectReferenceValue;
                Place(buy.transform,240,pass>=5?972:956,620,64);
                Place(buy.transform.Find("Focus"),-3,-3,626,70);
                var label=(TMP_Text)gear.FindProperty("m_buyLabel").objectReferenceValue;
                Place(label.transform,140,8,464,48);label.fontSize=36;label.fontSizeMax=36;
                Place(buy.transform.Find("KeyboardKey"),16,12,104,40);
                Place(buy.transform.Find("GamepadKey"),48,12,40,40);
                var key=(TMP_Text)gear.FindProperty("m_keyLabel").objectReferenceValue;Place(key.transform,16,12,104,40);key.fontSize=28;
            }
            gear.FindProperty("m_rowPrefab").objectReferenceValue=AssetDatabase.LoadAssetAtPath<DispatcherDeliveryButton>(RowPath);gear.ApplyModifiedPropertiesWithoutUndo();
            ui.FindProperty("m_shopCardPrefab").objectReferenceValue=AssetDatabase.LoadAssetAtPath<DispatcherDeliveryButton>(RowPath);ui.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root,MenuPath);
        }finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static void Place(Transform transform,float x,float y,float w,float h)
    {var r=(RectTransform)transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    static void Preview(string name)
    {
        var scene=EditorSceneManager.NewPreviewScene();
        try
        {
            var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/"+name+".prefab"),scene);
            foreach(var mono in model.GetComponentsInChildren<MonoBehaviour>(true))Object.DestroyImmediate(mono);
            foreach(var ps in model.GetComponentsInChildren<ParticleSystem>(true))ps.gameObject.SetActive(false);
            var renderers=model.GetComponentsInChildren<Renderer>().Where(r=>r.enabled && !(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer)).ToArray();
            if(renderers.Length==0)throw new Exception("No preview geometry: "+name);
            var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
            var cam=new GameObject("Preview camera",typeof(Camera)).GetComponent<Camera>();UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cam.gameObject,scene);
            cam.scene=scene;cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.clear;cam.nearClipPlane=.01f;cam.farClipPlane=1000;
            cam.transform.position=bounds.center+new Vector3(1,.7f,-1.25f).normalized*(bounds.size.magnitude+10);cam.transform.LookAt(bounds.center);
            float extent=0;
            for(int i=0;i<8;i++){var point=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));var local=cam.transform.InverseTransformPoint(point);extent=Mathf.Max(extent,Mathf.Abs(local.y),Mathf.Abs(local.x)*.8f);}
            cam.orthographicSize=extent*1.08f;
            var light=new GameObject("Preview key",typeof(Light)).GetComponent<Light>();UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(light.gameObject,scene);light.type=LightType.Directional;light.intensity=2;light.transform.rotation=Quaternion.Euler(40,-30,0);
            var rt=new RenderTexture(640,512,24,RenderTextureFormat.ARGB32);cam.targetTexture=rt;cam.Render();cam.Render();
            var prior=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(640,512,TextureFormat.RGBA32,false);tex.ReadPixels(new Rect(0,0,640,512),0,0);tex.Apply();
            string path=Folder+"/Previews/"+name+".png";File.WriteAllBytes(path,tex.EncodeToPNG());RenderTexture.active=prior;cam.targetTexture=null;Object.DestroyImmediate(tex);Object.DestroyImmediate(rt);
            AssetDatabase.ImportAsset(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
        }finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
}
