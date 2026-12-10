// Invoke from the project root after stage_persistent_audio.cjs.
// Uses the same small isolated Unity project; never imports the live project's scenes.
const fs = require('fs');
const path = require('path');
const stage = 'Temp/PersistentAudioValidation';
function copy(source, destination = source) {
    const target = path.join(stage, destination);
    fs.mkdirSync(path.dirname(target), { recursive: true });
    fs.copyFileSync(source, target);
    if (fs.existsSync(source + '.meta')) fs.copyFileSync(source + '.meta', target + '.meta');
}
for (const file of [
    'Assets/depot_02.fbx',
    'Assets/_Project/Models/Environment/Tunnel/Tunnel_Bay_3m.fbx',
    'Assets/_Project/Models/Environment/Tunnel/Tunnel_Portal.fbx',
    'Assets/_Project/Models/Environment/Tunnel/Tunnel_Embankment.fbx',
    'Assets/_Project/Models/Environment/ParkFountainV2/park_fountain_v2.fbx'
]) copy(file);
copy('Tools/Unity/ValidateLoadingRegressions.cs', 'Assets/Editor/ValidateLoadingRegressions.cs');

// Compile the exact production camera-rig method against Unity's real Transform API.
// Only FishNet's IsDestroying state is substituted, avoiding a full game/package copy.
const ownership = fs.readFileSync('Assets/_Project/Scripts/Networking/NetworkPlayerOwnership.cs', 'utf8');
const start = ownership.indexOf('        private void SetCameraRigDetached(bool shouldDetach)');
const end = ownership.indexOf('        private void SetLocalControl(', start);
if (start < 0 || end < 0) throw new Error('Camera-rig method could not be extracted');
fs.writeFileSync(path.join(stage, 'Assets/CameraRigRegressionProbe.cs'), `
using UnityEngine;
public sealed class CameraRigRegressionProbe : MonoBehaviour
{
    public sealed class NetworkState { public bool IsDestroying; }
    public NetworkState NetworkObject = new NetworkState();
    private Transform m_cameraRig, m_cameraRigOriginalParent;
    private Vector3 m_cameraRigOriginalLocalPosition, m_cameraRigOriginalLocalScale;
    private Quaternion m_cameraRigOriginalLocalRotation;
    private bool m_cameraRigDetached;
    public void SetUp(Transform rig)
    {
        m_cameraRig = rig;
        m_cameraRigOriginalParent = rig.parent;
        m_cameraRigOriginalLocalPosition = rig.localPosition;
        m_cameraRigOriginalLocalRotation = rig.localRotation;
        m_cameraRigOriginalLocalScale = rig.localScale;
    }
    public void Detach() => SetCameraRigDetached(true);
    public void Restore() => SetCameraRigDetached(false);
    private void OnDestroy()
    {
        NetworkObject.IsDestroying = true; // FishNet sets this before invoking OnStopClient.
        Restore();
        if (m_cameraRigDetached && m_cameraRig != null) Destroy(m_cameraRig.gameObject);
    }
${ownership.slice(start, end)}
}
`);
fs.writeFileSync(path.join(stage, 'Packages/manifest.json'), JSON.stringify({ dependencies: {
    'com.unity.modules.audio': '1.0.0',
    'com.unity.modules.ai': '1.0.0',
    'com.unity.modules.physics': '1.0.0',
    'com.unity.modules.animation': '1.0.0'
} }, null, 2));
console.log(path.resolve(stage));
