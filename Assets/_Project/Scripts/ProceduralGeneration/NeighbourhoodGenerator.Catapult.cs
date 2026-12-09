using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    public sealed partial class NeighbourhoodGenerator
    {
        [Header("Golden Couch Catapult")]
        [SerializeField] private GoldenCouchCatapultSettings m_catapultSettings;
        private bool m_hasCatapultBlock;
        private OrientedFootprint m_catapultBlock;
        private Vector3 m_catapultPosition;
        private GoldenCouchCatapult m_spawnedCatapult;
        public GoldenCouchCatapult SpawnedCatapult => m_spawnedCatapult;
        public bool IsInCatapultBlock(Vector3 worldPosition) => m_hasCatapultBlock &&
            IsPointInsideFootprint(new Vector2(worldPosition.x,worldPosition.z),m_catapultBlock,0f);
        private bool OverlapsCatapultBlock(OrientedFootprint footprint) => m_hasCatapultBlock && FootprintsOverlap(footprint,m_catapultBlock,0);
        private bool ValidateCatapultPlacement()
        {
            var settings=m_catapultSettings!=null?m_catapultSettings:Resources.Load<GoldenCouchCatapultSettings>("GoldenCouchCatapultSettings");
            if(CurrentRegionId!="suburbs" || settings==null || settings.Prefab==null)return true;
            var prefab=settings.Prefab.GetComponent<GoldenCouchCatapult>();
            return prefab!=null && (!prefab.HasEnabledSpawnSection ||
                (m_hasCatapultBlock && m_spawnedCatapult!=null &&
                 prefab.CanSpawnInZone(GetProgressionZone(m_catapultPosition))));
        }

        private void ReserveAndSpawnCatapult(int seed)
        {
            if(CurrentRegionId!="suburbs")return;
            var settings=m_catapultSettings!=null?m_catapultSettings:Resources.Load<GoldenCouchCatapultSettings>("GoldenCouchCatapultSettings");
            if(settings==null || settings.Prefab==null)return;
            var prefab=settings.Prefab.GetComponent<GoldenCouchCatapult>();
            if(prefab==null || !prefab.HasEnabledSpawnSection)return;
            var candidates=new List<Vector2Int>();
            for(int y=0;y<m_gridHeight;y++)for(int x=0;x<m_gridWidth;x++)
            {
                var zone=CalculateZone(y*(m_blockHeight+1)+1+m_blockHeight/2);
                if(prefab.CanSpawnInZone(zone))candidates.Add(new Vector2Int(x,y));
            }
            var random=new System.Random(DeriveSeed(seed,0x29B17351));Shuffle(candidates,random);
            foreach(var block in candidates)
            {
                int minX=m_minimumLocalX+block.x*(m_blockWidth+1)+1,minY=block.y*(m_blockHeight+1)+1;
                int maxX=minX+m_blockWidth-1,maxY=minY+m_blockHeight-1;
                var cells=new List<GridCoordinate>();
                for(int y=minY;y<=maxY;y++)for(int x=minX;x<=maxX;x++)cells.Add(LocalToGrid(x,y));
                if(!CanPlaceProperty(cells,minX,maxX,minY,maxY))continue;
                Vector3 centre=LocalCoordinatesToWorld((minX+maxX)*.5f,(minY+maxY)*.5f,0);
                Vector3 forward=DirectionVector(m_startDirection),right=DirectionVector(TurnRight(m_startDirection));
                var area=new OrientedFootprint(new Vector2(centre.x,centre.z),new Vector2(right.x,right.z),new Vector2(forward.x,forward.z),
                    new Vector2(m_blockWidth,m_blockHeight)*m_roadTileSize*.5f);
                if(Mathf.Min(area.HalfSize.x,area.HalfSize.y)<8f || !CanPlaceEnvironmentFootprint(area))continue;
                Vector3 local=WorldToMapLocal(centre);
                float height=SampleContinuousTerrainHeight(local.x/m_roadTileSize,local.z/m_roadTileSize,centre);
                centre.y=m_gridOrigin.y+height;
                m_catapultPosition=centre;m_catapultBlock=area;m_hasCatapultBlock=true;
                foreach(var cell in cells)m_propertyCells.Add(cell);
                // The complete residential interior is reserved, not just the model footprint.
                m_environmentFootprints.Add(area);
                var instance=Instantiate(settings.Prefab,centre,Quaternion.LookRotation(-forward,Vector3.up),m_landmarksRoot);
                instance.name="GoldenCouchCatapult";m_spawnedCatapult=instance.GetComponent<GoldenCouchCatapult>();
                if(m_spawnedCatapult!=null)m_spawnedCatapult.SetGenerationSeed(seed);
                GeneratedLandmarkCount++;return;
            }
            Debug.LogError("No residential block in the prefab's enabled spawn sections can contain the Golden Couch Catapult.",this);
        }
        private float BlendCatapultPad(float height,Vector3 point)
        {
            if(!m_hasCatapultBlock)return height;
            Vector2 offset=new Vector2(point.x,point.z)-m_catapultBlock.Centre;
            float x=Mathf.Abs(Vector2.Dot(offset,m_catapultBlock.Right));
            float z=Mathf.Abs(Vector2.Dot(offset,m_catapultBlock.Forward));
            float blend=Mathf.Max(Mathf.InverseLerp(6.5f,m_catapultBlock.HalfSize.x,x),Mathf.InverseLerp(6.5f,m_catapultBlock.HalfSize.y,z));
            return Mathf.Lerp(m_catapultPosition.y-m_gridOrigin.y,height,Mathf.SmoothStep(0,1,blend));
        }
        private void AddCatapultTerrainBoundaries(List<float> coordinates,float minimum,float maximum,bool xAxis)
        {
            if(!m_hasCatapultBlock)return;
            Vector3 local=WorldToMapLocal(m_catapultPosition);float centre=xAxis?local.x:local.z;
            foreach(float offset in new[]{-6.5f,0,6.5f})AddAxisBoundary(coordinates,(centre+offset)/m_roadTileSize,minimum,maximum);
        }
    }
}
