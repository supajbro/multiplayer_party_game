// Copy into an isolated project's Assets/Editor, then run Unity with
// -batchmode -nographics -executeMethod JetpackValidation.Run (without -quit).
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Healing;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Shop;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class JetpackValidation
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IEnumerator s_probe;
    private static double s_deadline;
    static JetpackValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("Jetpack.Validate", false)) return;
            SessionState.SetBool("Jetpack.Validate", false);
            s_probe = Probe();
            s_deadline = EditorApplication.timeSinceStartup + 65;
            EditorApplication.update += Tick;
        };
    }
    public static void Run()
    {
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/JetpackResults.txt", "Jetpack headless validation\n");
        SessionState.SetBool("Jetpack.Validate", true);
        EditorApplication.EnterPlaymode();
    }
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        File.AppendAllText("Logs/JetpackResults.txt", "PASS: " + message + "\n");
    }
    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > s_deadline) throw new TimeoutException();
            if (s_probe.MoveNext()) return;
            File.AppendAllText("Logs/JetpackResults.txt", "SUCCESS\n");
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            File.AppendAllText("Logs/JetpackResults.txt", "FAIL: " + ex + "\n");
            Debug.LogException(ex);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(1);
        }
    }
    private static object Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, Private).Invoke(target, args);
    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, Private).SetValue(target, value);

    private static IEnumerator Probe()
    {
        Application.runInBackground = true;
        var settings = Resources.Load<JetpackSettings>(JetpackSettings.ResourcesPath);
        Check(settings != null && settings.PickupPrefab != null, "Settings reference the saved pickup prefab");
        Check(settings.FlightSeconds == 3f && settings.CooldownSeconds == 4f && settings.TotalUsageSeconds == 30f,
            "Separate configurable flight, cooldown and lifetime fuel defaults");
        Check(HealingItemCatalogue.Load().Find((int)PlayerWeaponType.Jetpack) == null, "Jetpack ID does not overlap healing inventory IDs");
        var shop = Resources.Load<ShopCatalogue>("Shop/DeliveryManagerShop");
        Check(!shop.Items.Any(i => i != null && (i.InventoryId == (int)PlayerWeaponType.Jetpack || i.ItemId == "Jetpack")),
            "Jetpack is absent from purchasable shop items");
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab");
        var saved = new SerializedObject(source.GetComponent<PlayerWeaponController>());
        var savedModel = saved.FindProperty("m_jetpackModel").objectReferenceValue as Transform;
        Check(savedModel != null && savedModel.GetComponentsInChildren<MeshFilter>(true).Any(f =>
            f.sharedMesh != null && f.sharedMesh.name == "Thruster_L") &&
            !savedModel.gameObject.activeSelf, "Saved jetpack model mounted on player, hidden before pickup");

        foreach (string character in new[] { "WheeliePlayer", "HoverDeliveryPlayer" })
        {
            var characterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/" + character + ".prefab");
            var characterData = new SerializedObject(characterPrefab.GetComponent<PlayerWeaponController>());
            Check(characterData.FindProperty("m_jetpackModel").objectReferenceValue != null &&
                characterData.FindProperty("m_jetpackSettings").objectReferenceValue == settings,
                "Saved mount and settings present on selectable character: " + character);
        }

        foreach (var old in Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        var bootstrap = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            AssetDatabase.GUIDToAssetPath("64e03b333ee845f5bff4d89fa9a228c4")));
        var network = bootstrap.GetComponentInChildren<NetworkManager>();
        Object.DestroyImmediate(network.GetComponent<CouchGuys.Networking.NeighbourhoodPlayerSpawner>());
        yield return null;
        network.TransportManager.Transport.SetPort(17839);
        network.TransportManager.Transport.SetMaximumClients(4);
        network.ServerManager.StartConnection();
        network.ClientManager.StartConnection();
        float until = Time.realtimeSinceStartup + 15f;
        while ((!network.IsClientStarted || network.ServerManager.Clients.Count == 0) && Time.realtimeSinceStartup < until) yield return null;
        Check(network.IsClientStarted, "FishNet host authenticated");
        var owner = network.ServerManager.Clients.Values.First();
        network.SceneManager.AddConnectionToScene(owner, SceneManager.GetActiveScene());
        var player = Object.Instantiate(source, new Vector3(20000, 100, 20000), Quaternion.identity);
        network.ServerManager.Spawn(player, owner);
        var inventory = player.GetComponent<PlayerWeaponController>();
        var motor = player.GetComponent<ThirdPersonPlayerController>();
        motor.enabled = false;
        until = Time.realtimeSinceStartup + 8;
        while (!inventory.IsClientInitialized && Time.realtimeSinceStartup < until) yield return null;
        Check(inventory.IsOwner && inventory.IsServerInitialized, "Player owner and server initialized");
        motor.enabled = false;
        var tuning = Object.Instantiate(settings);
        Set(tuning, "m_flightSeconds", .8f);
        Set(tuning, "m_cooldownSeconds", .6f);
        Set(tuning, "m_totalUsageSeconds", 1.3f);
        Set(inventory, "m_jetpackSettings", tuning);
        Check(inventory.AcquireWeaponServer(PlayerWeaponType.Pistol), "Player holds another weapon");
        var pickup = WeaponPickup.SpawnServer(PlayerWeaponType.Jetpack, player.transform.position + Vector3.forward * .7f + Vector3.up * .6f,
            Quaternion.identity, Vector3.zero);
        Physics.SyncTransforms();
        Check(pickup != null && pickup.IsSpawned && pickup.TryPickupServer(inventory), "Registered network jetpack pickup enters inventory");
        Check(inventory.HasJetpack && !inventory.JetpackSelected && inventory.EquippedWeapon == PlayerWeaponType.Pistol,
            "Jetpack is passive while pistol remains selected");
        Check(!inventory.AcquireJetpackServer(), "Second jetpack cannot overwrite the existing pack's fuel");
        yield return null;
        var model = (Transform)new SerializedObject(inventory).FindProperty("m_jetpackModel").objectReferenceValue;
        Check(model.gameObject.activeSelf, "Cube stays mounted while another slot is selected");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var capsule = player.GetComponent<CharacterController>();
        floor.transform.position = player.transform.TransformPoint(capsule.center) - Vector3.up * (capsule.height * .5f + .5f);
        floor.transform.localScale = new Vector3(5, 1, 5);
        Physics.SyncTransforms();
        inventory.TryToggleJetpackInAir();
        until = Time.time + .2f;
        while (Time.time < until) yield return null;
        Check(!inventory.JetpackActive, "Server rejects activation while standing on ground");
        Object.DestroyImmediate(floor);
        Physics.SyncTransforms();
        inventory.TryToggleJetpackInAir();
        until = Time.time + .4f;
        while (!inventory.JetpackActive && Time.time < until) yield return null;
        Check(inventory.JetpackActive, "Airborne jump activation works from a non-selected inventory slot");
        until = Time.time + .2f;
        while (Time.time < until) yield return null;
        Call(motor, "UpdateVerticalMovement");
        Check((float)typeof(ThirdPersonPlayerController).GetField("m_verticalVelocity", Private).GetValue(motor) == tuning.RiseSpeed,
            "Active pack overrides gravity with configured upward speed");
        inventory.TryToggleJetpackInAir();
        until = Time.time + .4f;
        while (inventory.JetpackActive && Time.time < until) yield return null;
        Check(!inventory.JetpackActive && inventory.HasJetpack && inventory.JetpackCooldownSeconds == 0,
            "Manual stop retains the pack without starting cooldown");
        float cancelledFuel = inventory.JetpackFuelSeconds;
        float remaining = inventory.JetpackFlightFraction;
        Call(motor, "UpdateVerticalMovement");
        Check((float)typeof(ThirdPersonPlayerController).GetField("m_verticalVelocity", Private).GetValue(motor) < 0,
            "Manual cancellation restores falling immediately");
        inventory.TryToggleJetpackInAir();
        until = Time.time + .4f;
        while (!inventory.JetpackActive && Time.time < until) yield return null;
        Check(inventory.JetpackActive && inventory.JetpackFlightFraction < 1f,
            "Manual stop allows immediate restart without resetting heat");
        inventory.TryToggleJetpackInAir();
        until = Time.time + .4f;
        while (inventory.JetpackActive && Time.time < until) yield return null;
        cancelledFuel = inventory.JetpackFuelSeconds;
        remaining = inventory.JetpackFlightFraction;
        until = Time.time + .15f;
        while (Time.time < until) yield return null;
        Check(!inventory.JetpackActive && inventory.JetpackCooldownSeconds == 0 &&
            inventory.JetpackFlightFraction > remaining &&
            Mathf.Abs(inventory.JetpackFuelSeconds - cancelledFuel) < .001f,
            "Idle time cools a manually stopped pack without replenishing lifetime fuel");
        inventory.TryToggleJetpackInAir();
        until = Time.time + .4f;
        while (!inventory.JetpackActive && Time.time < until) yield return null;
        Check(inventory.JetpackActive, "Partially cooled jetpack restarts immediately");
        Call(inventory, "EquipInventorySlotServer", 1);
        Check(inventory.JetpackActive && model.gameObject.activeSelf, "Changing selected slot preserves flight and mounted cube");
        until = Time.time + 2;
        while (inventory.JetpackActive && Time.time < until) yield return null;
        Check(!inventory.JetpackActive && inventory.JetpackCooldownSeconds > 0 && inventory.JetpackFuelSeconds > 0,
            "Burst ends with cooldown and unspent lifetime fuel");
        Call(motor, "UpdateVerticalMovement");
        Check((float)typeof(ThirdPersonPlayerController).GetField("m_verticalVelocity", Private).GetValue(motor) < 0,
            "Burst expiry restores falling immediately");
        inventory.TryToggleJetpackInAir();
        Check(!inventory.JetpackActive, "Cooldown prevents activation");
        float fuel = inventory.JetpackFuelSeconds;
        Check((bool)Call(inventory, "ReleaseOwnedItemServer", null, false), "Jetpack can be dropped");
        yield return null;
        Check(!inventory.HasJetpack && !model.gameObject.activeSelf, "Dropping removes mounted cube");
        pickup = Object.FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None).First(p => p.IsSpawned && p.InventoryId == 100);
        pickup.transform.position = player.transform.position + Vector3.forward * .7f + Vector3.up * .6f;
        Physics.SyncTransforms();
        Check(pickup.TryPickupServer(inventory) && Mathf.Abs(inventory.JetpackFuelSeconds - fuel) < .001f &&
            inventory.JetpackCooldownSeconds > 0, "Drop and re-pick preserve spent fuel and cooldown");
        until = Time.time + 2;
        while (inventory.JetpackCooldownSeconds > 0 && Time.time < until) yield return null;
        Check(Mathf.Abs(inventory.JetpackFuelSeconds - fuel) < .001f, "Cooldown does not refill lifetime fuel");
        inventory.TryToggleJetpackInAir();
        until = Time.time + 2;
        while (inventory.JetpackFuelSeconds > 0 && Time.time < until) yield return null;
        Check(inventory.JetpackFuelSeconds == 0 && !inventory.JetpackActive, "Final flight permanently exhausts lifetime fuel");
        until = Time.time + 1;
        while (inventory.JetpackCooldownSeconds > 0 && Time.time < until) yield return null;
        inventory.TryToggleJetpackInAir();
        Check(!inventory.JetpackActive && inventory.HasJetpack, "Empty pack stays mounted but cannot reactivate");

        var remoteRoot = new GameObject("Jetpack independent client");
        remoteRoot.SetActive(false);
        var remote = remoteRoot.AddComponent<NetworkManager>();
        Set(remote, "_persistence", NetworkManager.PersistenceType.AllowMultiple);
        Set(remote, "_dontDestroyOnLoad", false);
        remote.SpawnablePrefabs = network.SpawnablePrefabs;
        remoteRoot.SetActive(true);
        yield return null;
        remote.TransportManager.Transport.SetClientAddress("127.0.0.1");
        remote.TransportManager.Transport.SetPort(17839);
        remote.ClientManager.StartConnection();
        until = Time.realtimeSinceStartup + 10;
        while ((!remote.IsClientStarted || network.ServerManager.Clients.Count < 2) && Time.realtimeSinceStartup < until) yield return null;
        Check(remote.IsClientOnlyStarted && network.ServerManager.Clients.Count == 2, "Independent client authenticated");
        var remoteOwner = network.ServerManager.Clients.Values.First(c => c.ClientId != owner.ClientId);
        network.SceneManager.AddConnectionToScene(remoteOwner, player.scene);
        until = Time.realtimeSinceStartup + 5;
        int objectId = player.GetComponent<NetworkObject>().ObjectId;
        while (!remote.ClientManager.Objects.Spawned.ContainsKey(objectId) && Time.realtimeSinceStartup < until) yield return null;
        Check(remote.ClientManager.Objects.Spawned.ContainsKey(objectId), "Late joiner receives saved player prefab");
        var replica = remote.ClientManager.Objects.Spawned[objectId].GetComponent<PlayerWeaponController>();
        yield return null;
        var replicaModel = (Transform)new SerializedObject(replica).FindProperty("m_jetpackModel").objectReferenceValue;
        Check(replica.HasJetpack && replica.JetpackFuelSeconds == 0 && replicaModel.gameObject.activeSelf,
            "Late joiner receives passive mount and permanently exhausted fuel");
        Check(inventory.DropInventoryForRespawnServer(player.transform.position), "Death drops jetpack through saved pickup path");
        until = Time.time + 2;
        while (replica.HasJetpack && Time.time < until) yield return null;
        Check(!replica.HasJetpack && !replicaModel.gameObject.activeSelf, "Inventory removal unmounts the cube on independent client");
        typeof(WeaponPickup).GetMethod("DropIntoFountainServer", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null,
            new object[] { PlayerWeaponType.Jetpack, null, player.transform.position + Vector3.right * 3, player.scene,
                player.transform.position, .025f, 12f });
        yield return null;
        Check(Object.FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None).Count(p => p.IsServerInitialized && p.IsSpawned && p.InventoryId == 100) >= 2,
            "Fountain can spawn a networked jetpack reward");

        Set(tuning, "m_flightSeconds", 3f);
        Set(tuning, "m_totalUsageSeconds", 10f);
        Check(inventory.AcquireWeaponServer(PlayerWeaponType.Pistol) && inventory.AcquireJetpackServer(),
            "Fresh pack acquired for couch and HUD regression checks");
        var couchSource = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Couch.prefab");
        var couchObject = Object.Instantiate(couchSource, player.transform.position + Vector3.forward * 3f, Quaternion.identity);
        network.ServerManager.Spawn(couchObject);
        var couch = couchObject.GetComponent<CouchCarryController>();
        var partner = Object.Instantiate(source, player.transform.position + Vector3.right * 4, Quaternion.identity);
        network.ServerManager.Spawn(partner, owner);
        partner.GetComponent<ThirdPersonPlayerController>().enabled = false;
        var carrier = player.GetComponent<PlayerCouchCarrier>();
        var partnerCarrier = partner.GetComponent<PlayerCouchCarrier>();
        var grab = typeof(CouchCarryController).GetMethod("TryGrabPointServer", Private, null,
            new[] { typeof(PlayerCouchCarrier), typeof(int) }, null);
        Check((bool)grab.Invoke(couch, new object[] { carrier, 0 }) &&
            (bool)grab.Invoke(couch, new object[] { partnerCarrier, 1 }), "Both players hold the same couch");
        motor.Teleport(couch.GetPoint(0).transform.position + Vector3.up * .55f, Quaternion.identity);
        partner.transform.position = couch.GetPoint(1).transform.position - Vector3.up * 1.45f;
        var partnerFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var partnerCapsule = partner.GetComponent<CharacterController>();
        partnerFloor.transform.position = partner.transform.TransformPoint(partnerCapsule.center) -
            Vector3.up * (partnerCapsule.height * .5f + .5f);
        partnerFloor.transform.localScale = new Vector3(2, 1, 2);
        Physics.SyncTransforms();
        partner.GetComponent<CharacterController>().Move(Vector3.down * .01f);
        player.GetComponent<CharacterController>().Move(Vector3.up * .02f);
        Check(partner.GetComponent<ThirdPersonPlayerController>().IsGrounded, "Second carrier stands on the ground");
        inventory.TryToggleJetpackInAir();
        until = Time.time + 1f;
        while ((!inventory.JetpackActive || !couch.JetpackLifted) && Time.time < until) yield return null;
        Check(inventory.JetpackActive && carrier.IsCarrying && couch.JetpackLifted,
            $"Jetpack activates while carrying and engages the shared vertical tether (active={inventory.JetpackActive}, carrying={carrier.IsCarrying}, tether={couch.JetpackLifted})");
        Call(motor, "UpdateVerticalMovement");
        Check(Mathf.Approximately(inventory.JetpackRiseSpeed, tuning.RiseSpeed * tuning.CarryRiseMultiplier) &&
            inventory.JetpackRiseSpeed < tuning.RiseSpeed, "Carrying uses configurable slower rise speed");
        var forces = (Vector3[])typeof(CouchCarryController).GetField("m_debugLiftForces", Private).GetValue(couch);
        Check(forces[0].y > 0f && forces[1].y < 0f, "Flying grip pulls up while grounded grip pulls down on the same couch");
        var upward = (Vector3)Call(carrier, "ConstrainJetpackCarryDisplacement", Vector3.up * 20f);
        var downward = (Vector3)Call(partnerCarrier, "ConstrainJetpackCarryDisplacement", Vector3.down * 20f);
        Check(player.transform.position.y + upward.y <= couch.GetPoint(0).transform.position.y - .45f + couch.MaxCarryDistance + .001f &&
            partner.transform.position.y + downward.y >= couch.GetPoint(1).transform.position.y - .45f - couch.MaxCarryDistance - .001f,
            "Vertical attachment constrains players in both directions");

        var hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PlayerWeaponHudView>("Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab"));
        hud.PresentWeapon(inventory);
        var hudData = new SerializedObject(hud);
        var flight = (UnityEngine.UI.Image)hudData.FindProperty("m_jetpackFlight").objectReferenceValue;
        var fuelText = (TMPro.TMP_Text)hudData.FindProperty("m_jetpackFuelPercent").objectReferenceValue;
        var countdown = (TMPro.TMP_Text)hudData.FindProperty("m_jetpackCountdown").objectReferenceValue;
        var exhaust = (GameObject)hudData.FindProperty("m_jetpackExhaust").objectReferenceValue;
        Check(!inventory.JetpackSelected && hud.m_ammoPanel.activeSelf && flight.gameObject.activeInHierarchy &&
            fuelText.gameObject.activeInHierarchy && exhaust.activeInHierarchy && !countdown.gameObject.activeSelf,
            "Jetpack thrust and fuel stay visible while carrying with another slot selected");
        Check(Mathf.Abs(flight.fillAmount - inventory.JetpackFlightFraction) < .001f &&
            fuelText.text == Mathf.Max(1, Mathf.RoundToInt(inventory.JetpackFuelFraction * 100f)) + "%",
            "HUD presents current flight and lifetime fuel separately");
        until = Time.time + 1f;
        while (replica.JetpackFlightFraction <= 0f && Time.time < until) yield return null;
        Check(replica.JetpackActive && replica.JetpackFlightFraction > 0f,
            "Current flight drain replicates to the independent client");
        Call(inventory, "StopJetpackServer");
        hud.PresentWeapon(inventory);
        Check(countdown.gameObject.activeSelf && countdown.text.EndsWith("s") && !exhaust.activeSelf &&
            flight.fillAmount < .01f && fuelText.text != "0%",
            "Cooldown starts with an empty gauge and retains lifetime fuel");
        ((SyncVar<float>)typeof(PlayerWeaponController).GetField("m_jetpackFuel", Private).GetValue(inventory)).Value = 0f;
        hud.PresentWeapon(inventory);
        Check(!countdown.gameObject.activeSelf && flight.fillAmount == 0f && fuelText.text == "0%",
            "Permanent exhaustion clears the gauge and shows zero fuel");
        Call(partnerCarrier, "ReleaseCurrentCarryableServer");
        Object.DestroyImmediate(partnerFloor);
        partner.transform.position += Vector3.right * 20f;
        // Both network clients share this test scene and physics world. In the
        // game these replicas live in separate processes, so exclude their extra
        // colliders before checking owner locomotion against server physics.
        foreach (var remoteObject in remote.ClientManager.Objects.Spawned.Values)
            foreach (var shape in remoteObject.GetComponentsInChildren<Collider>()) shape.enabled = false;
        var couchBody = couchObject.GetComponent<Rigidbody>();
        couchBody.interpolation = RigidbodyInterpolation.None;
        couchObject.transform.SetPositionAndRotation(new Vector3(20000, 110, 20000), Quaternion.identity);
        couchBody.position = new Vector3(20000, 110, 20000);
        couchBody.rotation = Quaternion.identity;
        couchBody.linearVelocity = Vector3.zero;
        couchBody.angularVelocity = Vector3.zero;
        Physics.SyncTransforms();
        motor.Teleport(couch.GetPoint(0).transform.position + Vector3.up * .55f, Quaternion.identity);
        player.GetComponent<CharacterController>().Move(Vector3.up * .02f);
        ((SyncVar<float>)typeof(PlayerWeaponController).GetField("m_jetpackFuel", Private).GetValue(inventory)).Value = 2f;
        ((SyncVar<float>)typeof(PlayerWeaponController).GetField("m_jetpackCooldown", Private).GetValue(inventory)).Value = 0f;
        player.GetComponent<CouchGuys.Input.PlayerInputReader>().enabled = false;
        motor.enabled = true;
        float playerStartY = player.transform.position.y, couchStartY = couch.transform.position.y;
        inventory.TryToggleJetpackInAir();
        until = Time.time + 1f;
        while (Time.time < until) yield return null;
        motor.enabled = false;
        Check(inventory.JetpackActive && carrier.IsCarrying && player.transform.position.y > playerStartY + .05f &&
            couch.transform.position.y > couchStartY + .02f,
            $"Owner movement and authoritative couch physics both gain height during carrying flight (active={inventory.JetpackActive}, carrying={carrier.IsCarrying}, playerRise={player.transform.position.y - playerStartY:0.000}, couchRise={couch.transform.position.y - couchStartY:0.000})");
        Call(carrier, "ReleaseCurrentCarryableServer");
        Check(inventory.AcquireWeaponServer(PlayerWeaponType.GrappleGun), "Grapple acquired for existing HUD regression check");
        int grappleSlot = Enumerable.Range(0, PlayerWeaponController.InventorySlotCount).First(slot =>
            inventory.GetInventoryWeaponIndex(slot) == (int)PlayerWeaponType.GrappleGun);
        Call(inventory, "EquipInventorySlotServer", grappleSlot);
        ((int[])typeof(PlayerWeaponController).GetField("m_magazine", Private).GetValue(inventory))[(int)PlayerWeaponType.GrappleGun] = 5000;
        hud.PresentWeapon(inventory);
        Check(hud.m_grappleChargeSlider.gameObject.activeInHierarchy && Mathf.Abs(hud.m_grappleChargeSlider.value - .5f) < .001f &&
            fuelSlider.gameObject.activeInHierarchy && !hud.m_ammoText.gameObject.activeSelf,
            "Original grapple charge display coexists with passive jetpack meters");
        Object.Destroy(hud.gameObject);
    }
}
