using System.Collections.Generic;
using CouchGuys.Gameplay.Gnomes;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Player;
using FishNet;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.ProceduralGeneration
{
    public sealed partial class NeighbourhoodGenerator
    {
        [Header("Angry gnome swarms")]
        [Tooltip("Defaults to Resources/AngryGnomeSettings. Spawned only after a normal gnome breaks.")]
        [SerializeField] private AngryGnomeSettings m_angryGnomeSettings;
        private readonly List<AngryGnome> m_angryGnomes=new List<AngryGnome>();
        private readonly List<Vector3> m_gnomeForestTrees=new List<Vector3>();
        private int m_gnomeWaveIndex;
        public IReadOnlyList<AngryGnome> SpawnedAngryGnomes=>m_angryGnomes;

        public void SummonGnomeSwarm(Vector3 brokenPosition, Component instigator)
        {
            if(!Application.isPlaying || FishNet.Managing.NetworkManager.Instances.Count==0 || !InstanceFinder.IsServerStarted || !IsGenerationReady ||
                CurrentRegionId!="suburbs" || GetComponent<CouchGuys.UI.MainMenuEnvironment>()!=null)return;
            var settings=m_angryGnomeSettings!=null?m_angryGnomeSettings:Resources.Load<AngryGnomeSettings>(AngryGnomeSettings.ResourcesPath);
            if(settings==null || settings.Prefab==null || settings.MaximumActive==0 || settings.SpawnCount.y==0)return;
            instigator=GardenGnome.ResolveInstigator(instigator);
            if(instigator==null)
            {
                float nearest=float.PositiveInfinity;
                foreach(var player in PlayerHealth.Instances)
                {
                    if(!player.IsServerInitialized || !player.IsEnemyTargetable || player.gameObject.scene!=gameObject.scene)continue;
                    float d=(player.transform.position-brokenPosition).sqrMagnitude;
                    if(d<nearest){instigator=player;nearest=d;}
                }
            }
            m_angryGnomes.RemoveAll(g=>g==null || !g.IsSpawned);
            int alive=0;foreach(var g in m_angryGnomes)if(g.IsAlive)alive++;
            int room=settings.MaximumActive-alive;
            if(room<=0)return;
            CacheGnomeForestTrees();
            if(m_gnomeForestTrees.Count==0){Debug.LogWarning("No side-forest trees found for the gnome swarm.",this);return;}
            var trees=new List<Vector3>(m_gnomeForestTrees);
            trees.Sort((a,b)=>(a-brokenPosition).sqrMagnitude.CompareTo((b-brokenPosition).sqrMagnitude));
            var random=new System.Random(DeriveSeed(CurrentSeed,0x21B9AC5D+m_gnomeWaveIndex++));
            int wanted=Mathf.Min(room,random.Next(settings.SpawnCount.x,settings.SpawnCount.y+1));
            Vector3 goal=instigator!=null?instigator.transform.position:brokenPosition;
            if(!NavMesh.SamplePosition(goal,out var targetNav,8f,NavMesh.AllAreas))return;
            var path=new NavMeshPath();int spawned=0;
            Physics.SyncTransforms();
            for(int attempt=0;attempt<settings.SpawnAttempts&&spawned<wanted;attempt++)
            {
                Vector3 tree=trees[random.Next(Mathf.Min(trees.Count,24))];
                Vector3 local=WorldToMapLocal(tree);Rect playable=CalculatePlayableLocalBounds();
                Vector3 inward=MapLocalToWorld(local+Vector3.right*(local.x<playable.center.x?1f:-1f))-tree;inward.y=0;inward.Normalize();
                Vector3 tangent=Vector3.Cross(Vector3.up,inward);
                Vector3 candidate=tree+inward*(float)random.NextDouble()*settings.ForestInwardReach+tangent*((float)random.NextDouble()-.5f)*8f;
                if(!TrySampleGeneratedTerrain(candidate,out var ground))continue;
                candidate.y=ground.point.y;
                if(!NavMesh.SamplePosition(candidate,out var nav,settings.NavMeshSampleRadius,NavMesh.AllAreas) ||
                    Vector3.ProjectOnPlane(nav.position-tree,Vector3.up).sqrMagnitude>settings.MaximumTreeDistance*settings.MaximumTreeDistance ||
                    !NavMesh.CalculatePath(nav.position,targetNav.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)continue;
                float scale=Mathf.Lerp(settings.ScaleRange.x,settings.ScaleRange.y,(float)random.NextDouble());
                float radius=.34f*scale,height=1.09f*scale;
                if(Physics.CheckCapsule(nav.position+Vector3.up*(radius+.03f),nav.position+Vector3.up*(height-radius),radius,~0,QueryTriggerInteraction.Ignore))continue;
                bool occupied=false;
                foreach(var existing in m_angryGnomes)
                    if(existing!=null&&(existing.transform.position-nav.position).sqrMagnitude<settings.SpawnSpacing*settings.SpawnSpacing){occupied=true;break;}
                if(occupied)continue;
                var gnome=Instantiate(settings.Prefab,nav.position,Quaternion.LookRotation(Vector3.ProjectOnPlane(goal-nav.position,Vector3.up).normalized));
                gnome.transform.localScale*=scale;
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(gnome.gameObject,gameObject.scene);
                gnome.ConfigureServer(settings,instigator);
                InstanceFinder.ServerManager.Spawn(gnome.gameObject);
                m_angryGnomes.Add(gnome);spawned++;
            }
            if(spawned<wanted)Debug.LogWarning($"Placed {spawned}/{wanted} angry gnomes: remaining side-forest sites were blocked or unreachable.",this);
        }
        private void CacheGnomeForestTrees()
        {
            if(m_gnomeForestTrees.Count>0 || GeneratedBorder==null)return;
            Rect playable=CalculatePlayableLocalBounds();
            foreach(Transform tree in GeneratedBorder.GetComponentsInChildren<Transform>(true))
            {
                if(!tree.name.StartsWith("Forest_",System.StringComparison.Ordinal))continue;
                Vector3 local=WorldToMapLocal(tree.position);
                if(local.z<playable.yMin || local.z>playable.yMax || (local.x>=playable.xMin&&local.x<=playable.xMax))continue;
                m_gnomeForestTrees.Add(tree.position);
            }
        }
        private void ClearAngryGnomes()
        {
            foreach(var gnome in m_angryGnomes)
                if(gnome!=null && gnome.IsSpawned && gnome.IsServerInitialized)gnome.NetworkManager.ServerManager.Despawn(gnome.NetworkObject);
            m_angryGnomes.Clear();m_gnomeForestTrees.Clear();m_gnomeWaveIndex=0;
        }
    }
}
