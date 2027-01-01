using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Covenant.Streaming
{
    /// <summary>Regional terrain tiles are independent, including mixed-resolution settlement tiles.</summary>
    public sealed class TerrainSeams : MonoBehaviour
    {
        public static void Disconnect(IEnumerable<Terrain> terrains)
        {
            // Disable automatic connection on all tiles before clearing the explicit links.
            foreach(var terrain in terrains)
                if(terrain!=null)terrain.allowAutoConnect=false;
            foreach(var terrain in terrains)
                if(terrain!=null)terrain.SetNeighbors(null,null,null,null);
        }

        // Also cover scenes that do not contain the legacy TerrainSeams component.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            SceneManager.sceneLoaded-=Loaded;
            SceneManager.sceneLoaded+=Loaded;
            Disconnect(Terrain.activeTerrains);
        }

        static void Loaded(Scene scene,LoadSceneMode mode)=>Disconnect(Terrain.activeTerrains);
        void OnEnable()=>Refresh();
        public void Refresh()=>Disconnect(Terrain.activeTerrains);
    }
}
