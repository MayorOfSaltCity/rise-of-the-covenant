using UnityEngine;
namespace Covenant.Construction
{
    public sealed class RuntimeConstructionMesh : MonoBehaviour
    {
        public Mesh Owned;
        void OnDestroy(){if(Owned!=null)Destroy(Owned);}
    }
}
