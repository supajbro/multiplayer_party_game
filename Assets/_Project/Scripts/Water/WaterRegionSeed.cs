using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Water
{
    // Scene object persists after the launch couch despawns, including for late joins.
    public sealed class WaterRegionSeed : NetworkBehaviour
    {
        public WaterRegionGenerator Region;
        private readonly SyncVar<int> seed = new();

        public override void OnStartServer()
        {
            base.OnStartServer();
            seed.Value = Region.ChooseSeed();
            Region.Generate(seed.Value);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            Region.Generate(seed.Value);
        }
    }
}
