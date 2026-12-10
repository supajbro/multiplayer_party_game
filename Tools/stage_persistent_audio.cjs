// node Tools/stage_persistent_audio.cjs
// Then run Unity -batchmode -nographics -projectPath Temp/PersistentAudioValidation
//   -executeMethod ValidatePersistentAudio.Run -logFile Logs/validation.log
const fs = require('fs');
const path = require('path');
const root = process.cwd(); // Invoke from the project root (also supports piping to node).
const stage = path.join(root, 'Temp/PersistentAudioValidation');
function copy(relative, destination = relative) {
    const source = path.join(root, relative);
    const target = path.join(stage, destination);
    fs.mkdirSync(path.dirname(target), { recursive: true });
    fs.copyFileSync(source, target);
    if (fs.existsSync(source + '.meta')) fs.copyFileSync(source + '.meta', target + '.meta');
}
for (const file of [
    'Scripts/Feedback/PersistentAudioListener.cs',
    'Scripts/Feedback/PersistentAudioConfiguration.cs',
    'Prefabs/Audio/PersistentAudioListener.prefab',
    'Resources/PersistentAudio.asset'
]) copy('Assets/_Project/' + file);
copy('Tools/Unity/ValidatePersistentAudio.cs', 'Assets/Editor/ValidatePersistentAudio.cs');
copy('ProjectSettings/ProjectVersion.txt');
fs.mkdirSync(path.join(stage, 'Packages'), { recursive: true });
fs.mkdirSync(path.join(stage, 'Logs'), { recursive: true });
fs.writeFileSync(path.join(stage, 'Packages/manifest.json'), JSON.stringify({
    dependencies: { 'com.unity.modules.audio': '1.0.0' }
}, null, 2));
console.log(stage);
