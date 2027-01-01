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
            var isolated=new HashSet<Terrain>();
            foreach(var terrain in terrains)if(terrain!=null)isolated.Add(terrain);
            // Disable automatic connection and clear explicit links before changing groups.
            foreach(var terrain in isolated)terrain.allowAutoConnect=false;
            foreach(var terrain in isolated)terrain.SetNeighbors(null,null,null,null);

            // Some editor tools build a TerrainMap from spatial placement and grouping ID,
            // even when Auto Connect is off. Give each tile a distinct group as well.
            var used=new HashSet<int>();
            foreach(var terrain in Terrain.activeTerrains)
                if(terrain!=null&&!isolated.Contains(terrain))used.Add(terrain.groupingID);
            int next=1;
            foreach(var terrain in isolated)
            {
                if(used.Add(terrain.groupingID))continue;
                while(!used.Add(next))next++;
                terrain.groupingID=next++;
            }
            foreach(var terrain in isolated)terrain.SetNeighbors(null,null,null,null);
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
