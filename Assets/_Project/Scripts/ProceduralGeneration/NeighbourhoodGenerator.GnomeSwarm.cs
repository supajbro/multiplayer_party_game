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
            var random=new System.Random(DeriveSeed(CurrentSeed,0x21B9AC5D+m_gnomeWaveIndex++));
            int wanted=Mathf.Min(room,random.Next(settings.SpawnCount.x,settings.SpawnCount.y+1));
            if(wanted==0)return;
            Vector3 goal=instigator!=null?instigator.transform.position:brokenPosition;
            if(!NavMesh.SamplePosition(goal,out var targetNav,8f,NavMesh.AllAreas))return;
            Physics.SyncTransforms();
            Rect playable=CalculatePlayableLocalBounds();
            var scales=new float[wanted];
            for(int i=0;i<wanted;i++)scales[i]=Mathf.Lerp(settings.ScaleRange.x,settings.ScaleRange.y,(float)random.NextDouble());
            Vector3[] bestCorners=null,bestPositions=null;
            float bestFrontDistance=0f;
            // Prefer concealed entrances; retain a clear visible route on open ground.
            for(int attempt=0;attempt<settings.SpawnAttempts;attempt++)
            {
                float frontDistance=Mathf.Lerp(settings.ArrivalDistance.x,settings.ArrivalDistance.y,(float)random.NextDouble());
                float required=frontDistance+(wanted-1)*settings.LineSpacing;
                float angle=(float)random.NextDouble()*Mathf.PI*2f;
                Vector3 candidate=targetNav.position+new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle))*(required+4f);
                if(!TrySampleGeneratedTerrain(candidate,out var ground))continue;
                candidate.y=ground.point.y;
                if(!NavMesh.SamplePosition(candidate,out var nav,settings.NavMeshSampleRadius,NavMesh.AllAreas))continue;
                var path=new NavMeshPath();
                if(!NavMesh.CalculatePath(targetNav.position,nav.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)continue;
                var corners=path.corners;
                float length=0f;
                for(int i=1;i<corners.Length;i++)length+=Vector3.Distance(corners[i-1],corners[i]);
                if(length<required)continue;
                var positions=new Vector3[wanted];
                bool valid=true;
                for(int i=0;i<wanted&&valid;i++)
                {
                    Vector3 point=GnomeRoutePoint(corners,frontDistance+i*settings.LineSpacing);
                    float radius=.34f*scales[i],height=1.09f*scales[i];
                    Vector3 local=WorldToMapLocal(point);
                    float inset=Mathf.Max(settings.SuburbsEdgeInset,radius+.1f);
                    if(local.x<playable.xMin+inset||local.x>playable.xMax-inset||
                        local.z<playable.yMin+inset||local.z>playable.yMax-inset ||
                        Physics.CheckCapsule(point+Vector3.up*(radius+.03f),point+Vector3.up*(height-radius),radius,~0,QueryTriggerInteraction.Ignore))
                    {valid=false;break;}
                    foreach(var existing in m_angryGnomes)
                        if(existing!=null&&(existing.transform.position-point).sqrMagnitude<settings.SpawnSpacing*settings.SpawnSpacing){valid=false;break;}
                    for(int j=0;j<i&&valid;j++)
                        if((positions[j]-point).sqrMagnitude<settings.SpawnSpacing*settings.SpawnSpacing)valid=false;
                    positions[i]=point;
                }
                if(!valid)continue;
                bestCorners=corners;bestPositions=positions;bestFrontDistance=frontDistance;
                if(Physics.Linecast(goal+Vector3.up*1.5f,positions[0]+Vector3.up*.5f,~0,QueryTriggerInteraction.Ignore))break;
            }
            if(bestPositions==null)
            {
                Debug.LogWarning("No clear, reachable nearby route for the angry gnome line.",this);
                return;
            }
            var wave=new List<AngryGnome>();
            for(int i=0;i<wanted;i++)
            {
                Vector3 forward=(i==0?targetNav.position:bestPositions[i-1])-bestPositions[i];
                var gnome=Instantiate(settings.Prefab,bestPositions[i],Quaternion.LookRotation(Vector3.ProjectOnPlane(forward,Vector3.up).normalized));
                gnome.transform.localScale*=scales[i];
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(gnome.gameObject,gameObject.scene);
                gnome.ConfigureServer(settings,instigator);
                InstanceFinder.ServerManager.Spawn(gnome.gameObject);
                m_angryGnomes.Add(gnome);wave.Add(gnome);
            }
            for(int i=0;i<wave.Count;i++)
            {
                // Seed breadcrumbs behind each gnome along the same route, including bends.
                var trail=new List<Vector3>();
                float end=bestFrontDistance+i*settings.LineSpacing;
                for(float d=end+settings.LineSpacing*2f;d>end;d-=.2f)trail.Add(GnomeRoutePoint(bestCorners,d));
                trail.Add(bestPositions[i]);
                wave[i].ConfigureLineServer(wave,i,trail);
            }
        }
        private static Vector3 GnomeRoutePoint(Vector3[] corners,float distance)
        {
            for(int i=1;i<corners.Length;i++)
            {
                float segment=Vector3.Distance(corners[i-1],corners[i]);
                if(segment>=distance)return Vector3.Lerp(corners[i-1],corners[i],segment>0f?distance/segment:0f);
                distance-=segment;
            }
            return corners[corners.Length-1];
        }
        private void ClearAngryGnomes()
        {
            foreach(var gnome in m_angryGnomes)
                if(gnome!=null && gnome.IsSpawned && gnome.IsServerInitialized)gnome.NetworkManager.ServerManager.Despawn(gnome.NetworkObject);
            m_angryGnomes.Clear();m_gnomeWaveIndex=0;
        }
    }
}
