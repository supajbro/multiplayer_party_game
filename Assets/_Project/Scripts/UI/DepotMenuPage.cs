using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>All page geometry and controls are authored in the saved page prefab.</summary>
    [DisallowMultipleComponent]
    public sealed class DepotMenuPage : MonoBehaviour
    {
        public CanvasGroup Group;
        public Selectable FirstSelected;
    }
}
