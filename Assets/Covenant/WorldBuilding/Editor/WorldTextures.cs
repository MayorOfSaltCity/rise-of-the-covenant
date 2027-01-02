using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Covenant.Weathering;

namespace Covenant.WorldBuilding
{
    /// <summary>Generates the tileable textures and materials used by the world.</summary>
    public static class WorldTextures
    {
        const int Size = 512;
        public const int PhysicalSize = 1024;
        delegate (Color color, float height) Pattern(float u, float v);

        static string folder;
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static readonly Dictionary<string, TerrainLayer> layers = new Dictionary<string, TerrainLayer>();

        static bool IsHD(Texture texture) => texture != null &&
            AssetDatabase.GetAssetPath(texture).StartsWith("Assets/World/Textures/HD/", StringComparison.Ordinal);
        static bool HasHD(Material material)
        {
            if (material == null) return false;
            foreach (var property in material.GetTexturePropertyNames())
                if (IsHD(material.GetTexture(property))) return true;
            return false;
        }
        static bool HasHD(TerrainLayer layer) => layer != null &&
            (IsHD(layer.diffuseTexture) || IsHD(layer.normalMapTexture) || IsHD(layer.maskMapTexture));

        public static Material Mat(string key) => materials[key];
        public static TerrainLayer Layer(string key) => layers[key];

        public static void Build(string root)
        {
            folder = root + "/Textures";
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory(root + "/Materials");
            Directory.CreateDirectory(root + "/Layers");
            AssetDatabase.Refresh();
            materials.Clear();
            layers.Clear();

            // Masonry
            Surface(root, "ashlar", 4f, .1f, 2.5f, Masonry(8, 5, Hex("8d8272"), Hex("4a4239"), 1));
            Surface(root, "basalt", 4f, .15f, 3f, Masonry(7, 4, Hex("46403d"), Hex("1f1b1a"), 2));
            Surface(root, "sandstone", 4f, .08f, 2f, Masonry(9, 5, Hex("c8a878"), Hex("8d714c"), 3));
            Surface(root, "marble", 5f, .35f, 1f, Masonry(5, 3, Hex("ddd8cc"), Hex("a8a295"), 4));
            Surface(root, "brick", 2.5f, .08f, 2f, Masonry(14, 7, Hex("8e4535"), Hex("b5a392"), 5));
            Surface(root, "ruinstone", 4f, .05f, 3f, Mossy(Masonry(6, 4, Hex("8a8676"), Hex("45463a"), 6)));
            Surface(root, "cobble", 3f, .18f, 3f, Cobble(11, Hex("807668"), Hex("39342d"), 7));
            // Walls and timber
            Surface(root, "plaster", 4f, .05f, .6f, Grain(Hex("c3ad88"), Hex("a48d69"), 8, 8));
            Surface(root, "whitewash", 4f, .08f, .5f, Grain(Hex("e4ded0"), Hex("c4bcaa"), 6, 9));
            Surface(root, "ochre", 4f, .05f, .6f, Grain(Hex("b98a4e"), Hex("936b3a"), 8, 10));
            Surface(root, "timber", 2f, .15f, 1.5f, Planks(8, Hex("5c3f29"), 11));
            Surface(root, "darktimber", 2f, .2f, 1.5f, Planks(8, Hex("35251b"), 12));
            Surface(root, "charred", 2f, .05f, 2f, Planks(6, Hex("1c1917"), 13));
            // Roofs
            Surface(root, "slate", 3f, .25f, 2.5f, Shingles(10, 9, Hex("45474f"), false, 14));
            Surface(root, "blueslate", 3f, .35f, 2.5f, Shingles(10, 9, Hex("2f466b"), false, 15));
            Surface(root, "terracotta", 3f, .2f, 3f, Shingles(8, 12, Hex("b35b38"), true, 16));
            Surface(root, "greentile", 3f, .35f, 3f, Shingles(8, 12, Hex("3f7168"), true, 17));
            Surface(root, "thatch", 2.5f, .02f, 2.5f, Thatch(Hex("a58a4f"), 18));
            // Details
            Surface(root, "bronze", 2f, .6f, .5f, Grain(Hex("9a6b35"), Hex("5d4a2c"), 6, 19), .8f);
            Surface(root, "gilt", 2f, .75f, .3f, Grain(Hex("d7ae4a"), Hex("a67f2c"), 6, 20), .9f);
            Surface(root, "iron", 2f, .45f, .8f, Grain(Hex("3c3c3e"), Hex("232325"), 16, 21), .7f);
            WorldWearPolicy.ConfigureWindowGlass(Surface(root, "glass", 2f, .8f, .2f, Grain(Hex("d7e3e6"), Hex("a6bbc1"), 4, 22)));
            Surface(root, "crops", 4f, .02f, 3f, Furrows(Hex("7a5c38"), Hex("7f9a3a"), 23));
            Surface(root, "cloth_red", 2f, .05f, .7f, Weave(Hex("8c2a24"), 24));
            Surface(root, "cloth_blue", 2f, .05f, .7f, Weave(Hex("2c5d7c"), 25));
            Surface(root, "cloth_ochre", 2f, .05f, .7f, Weave(Hex("b58a35"), 26));
            Glow("fire", Hex("ff8a24"), 2.2f, root);
            Glow("lamp", Hex("ffc56a"), 1.3f, root);

            Banner(root, "banner_ember", Hex("7c1f1c"), Hammers);
            Banner(root, "banner_river", Hex("1f5f5a"), Drop);
            Banner(root, "banner_strait", Hex("243f70"), TwinTides);
            Banner(root, "banner_highland", Hex("4b2a66"), SunStar);
            Banner(root, "banner_free", Hex("9a6425"), Flame);
            Water(root, "sea", new Color(.07f, .25f, .34f, .88f), 14f);
            Water(root, "river", new Color(.14f, .36f, .39f, .8f), 7f);

            BakeLandscapeLayers(root);
            Ground(root, "soil", 6f, Furrows(Hex("6d5033"), Hex("82793c"), 34));
            CreatePavingLayer(root);
            var physicalShader=Resources.Load<Shader>("CovenantBuildingWear");
            if(physicalShader!=null && physicalShader.isSupported)
            {
                BakePhysicalSurfaces(root,physicalShader);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Update the existing world without deleting terrain, changing roads or rebuilding settlements.</summary>
        [MenuItem("Covenant/World/Apply Surface Weathering")]
        public static void ApplySurfaceWeathering()
        {
            const string root = "Assets/World/Generated";
            if (!AssetDatabase.IsValidFolder(root + "/Materials"))
            {
                Debug.LogWarning("Covenant weathering: assemble or import the world first.");
                return;
            }
            Shader shader = Resources.Load<Shader>("CovenantBuildingWear");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogError("Covenant weathering: building weathering shader unavailable.");
                return;
            }
            BakePhysicalSurfaces(root, shader);
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { root + "/Materials" }))
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (!WorldWearPolicy.Configure(mat, shader)) continue;
                EditorUtility.SetDirty(mat);
                count++;
            }
            var paving = AssetDatabase.LoadAssetAtPath<TerrainLayer>(root + "/Layers/paving.terrainlayer");
            if (paving != null)
            {
                // Reuse the original names, preserving texture GUIDs and every terrain reference.
                folder = root + "/Textures";
                BakePavingLayer(paving);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Covenant weathering: {count} building materials and paving updated, without moving the world.");
        }

        // Upgrade the existing material assets by name, preserving GUIDs and mesh references.
        // These are deterministic synthetic PBR maps, not photographic scans; importing verified artist-authored maps remains supported.
        static void BakePhysicalSurfaces(string root, Shader shader)
        {
            folder = root + "/Textures";
            void BakeOne(string path,string key,float metres,float smoothness,float relief,Pattern pattern)
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(path+"/Materials/"+key+".mat");
                if(material==null)throw new InvalidOperationException("Missing authored material "+key);
                if(HasHD(material)) return;
                WorldWearPolicy.Configure(material,shader);
                var (albedo,normal,mask)=BakePhysical(key,pattern,relief,material.GetFloat("_Roughness"),true);
                material.SetTexture("_MainTex",albedo);
                material.SetTextureScale("_MainTex",Vector2.one/metres);
                material.SetTexture("_BumpMap",normal);
                material.SetTextureScale("_BumpMap",Vector2.one/metres);
                material.SetTexture("_SurfaceMask",mask);
                material.SetFloat("_UseSurfaceMask",1);
                EditorUtility.SetDirty(material);
            }
            BakeWallMaterials(root,shader);
            BakeOne(root, "cobble", 3f, .18f, 3f, Cobble(11, Hex("807668"), Hex("39342d"), 7));
            BakePlasterMaterials(root,shader);
            BakeOne(root, "timber", 2f, .15f, 1.5f, Planks(8, Hex("5c3f29"), 11));
            BakeOne(root, "darktimber", 2f, .2f, 1.5f, Planks(8, Hex("35251b"), 12));
            BakeOne(root, "charred", 2f, .05f, 2f, Planks(6, Hex("1c1917"), 13));
            BakeOne(root, "slate", 3f, .25f, 2.5f, Shingles(10, 9, Hex("45474f"), false, 14));
            BakeOne(root, "blueslate", 3f, .35f, 2.5f, Shingles(10, 9, Hex("2f466b"), false, 15));
            BakeOne(root, "terracotta", 3f, .2f, 3f, Shingles(8, 12, Hex("b35b38"), true, 16));
            BakeOne(root, "greentile", 3f, .35f, 3f, Shingles(8, 12, Hex("3f7168"), true, 17));
            BakeOne(root, "thatch", 2.5f, .02f, 2.5f, Thatch(Hex("a58a4f"), 18));
        }

        // Housing stone has its own metre-scale relief, stone roughness and moss growth profile.
        // Keep the original staggered masonry cell centres and UV scale for each material.
        static void BakeWallMaterials(string root,Shader shader)
        {
            folder=root+"/Textures";
            BakeWall(root,shader,"ashlar",8,5,4f,Hex("8d8272"),Hex("4a4239"),1,.031f,.88f,.010f,.83f);
            BakeWall(root,shader,"basalt",7,4,4f,Hex("46403d"),Hex("1f1b1a"),2,.036f,.79f,.008f,.72f);
            BakeWall(root,shader,"sandstone",9,5,4f,Hex("c8a878"),Hex("8d714c"),3,.029f,.92f,.011f,.88f);
            BakeWall(root,shader,"marble",5,3,5f,Hex("ddd8cc"),Hex("a8a295"),4,.023f,.61f,.006f,.39f);
            BakeWall(root,shader,"brick",14,7,2.5f,Hex("8e4535"),Hex("b5a392"),5,.025f,.86f,.009f,.78f);
            BakeWall(root,shader,"ruinstone",6,4,4f,Hex("8a8676"),Hex("45463a"),6,.046f,.94f,.014f,.96f);
        }

        static void BakeWall(string root,Shader shader,string key,int rows,int cols,float metres,
            Color stone,Color mortar,int seed,float bevel,float baseRoughness,float mossDepth,float mossGrowth)
        {
            var material=AssetDatabase.LoadAssetAtPath<Material>(root+"/Materials/"+key+".mat");
            if(material==null) throw new InvalidOperationException("Missing authored wall material "+key);
            if(HasHD(material)) return;
            WorldWearPolicy.Configure(material,shader);
            const int size=PhysicalSize;
            var colors=new Color[size*size];
            var heights=new float[size*size];
            var masks=new Color[size*size];
            var normals=new Color[size*size];
            float mossTotal=0;
            for(int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size,v=(y+.5f)/size;
                int i=y*size+x;
                var (c,_,face)=MasonrySample(u,v,rows,cols,stone,mortar,seed);
                float fine=Hash(x,y,seed+411),grain=Noise(u,v,144,144,seed+412);
                float cluster=Fbm(u,v,7,seed+413);
                float strands=Noise(u,v,88,88,seed+414);
                float joint=1-face;
                // Cushion moss colonises the joints first, then creeps up the rounded shoulders.
                float spread=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.99f,face));
                float cushion=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.29f,.74f,cluster*.7f+strands*.3f));
                float moss=Mathf.Clamp01(mossGrowth*cushion*Mathf.Max(joint,spread*.80f));
                mossTotal+=moss;
                Color rock=Shade(c,.87f+grain*.18f+(fine-.5f)*.19f*face);
                rock=Color.Lerp(rock,Color.white,face*Mathf.Pow(fine,15)*.095f);
                Color dampMortar=Shade(mortar,.59f+grain*.24f);
                Color color=Color.Lerp(dampMortar,rock,face);
                Color green=Color.Lerp(Hex("26331b"),Hex("657944"),strands*.7f+fine*.3f);
                colors[i]=Color.Lerp(color,green,moss);
                // Real relief in metres: recessed mortar; thick rounded stones; tufted moss proud of the joint.
                float mossHeight=mossDepth*moss*(.55f+strands*.65f);
                float h=bevel*face+(grain-.5f)*(.0011f+.0028f*face)
                    +(fine-.5f)*(.00028f+.0011f*face)+mossHeight;
                heights[i]=h;
                float roughness=Mathf.Lerp(.94f,Mathf.Clamp01(baseRoughness+(grain-.5f)*.14f),face);
                roughness=Mathf.Lerp(roughness,.66f+strands*.09f,moss);
                float occlusion=Mathf.Lerp(.59f,1f,face)+moss*.13f;
                masks[i]=new Color(roughness,Mathf.Clamp01(occlusion),
                    Mathf.Clamp01(h/(bevel+mossDepth)),moss);
            }
            float metresPerTexel=metres/size;
            for(int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                int i=y*size+x;
                float dx=(heights[y*size+Wrap(x+1,size)]-heights[y*size+Wrap(x-1,size)])/(2*metresPerTexel);
                float dy=(heights[Wrap(y+1,size)*size+x]-heights[Wrap(y-1,size)*size+x])/(2*metresPerTexel);
                var n=new Vector3(-dx,-dy,1).normalized;
                normals[i]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
            }
            material.SetTexture("_MainTex",Save(key,colors,false,false,size));
            material.SetTextureScale("_MainTex",Vector2.one/metres);
            material.SetTexture("_BumpMap",Save(key+"_n",normals,true,false,size));
            material.SetTextureScale("_BumpMap",Vector2.one/metres);
            material.SetTexture("_SurfaceMask",Save(key+"_pbr",masks,false,false,size,true,true));
            material.SetFloat("_UseSurfaceMask",1);
            material.SetFloat("_WallMasonry",1);
            material.SetFloat("_Metallic",0);
            EditorUtility.SetDirty(material);
            Debug.Log($"COVENANT_WALL_MATERIAL {key}: bevel={bevel*1000:F0}mm moss depth={mossDepth*1000:F0}mm moss coverage={mossTotal/(size*size):P1}");
        }

        [MenuItem("Covenant/World/Rebuild Wall Materials")]
        public static void RebuildWallMaterials()
        {
            const string root="Assets/World/Generated";
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before rebuilding wall materials.");
            Shader shader=Resources.Load<Shader>("CovenantBuildingWear");
            if(shader==null || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Building wear shader must compile before rebuilding wall materials.");
            BakeWallMaterials(root,shader);
            AssetDatabase.SaveAssets();
            Debug.Log("Covenant wall materials rebuilt in place. Pavement, roofs, timber and geometry unchanged.");
        }

        // Worn hand-applied plaster: porous stucco, branching fractures and exposed undercoat.
        static void BakePlasterMaterials(string root,Shader shader)
        {
            folder=root+"/Textures";
            BakePlaster(root,shader,"plaster",Hex("c3ad88"),Hex("a48d69"),8,.0045f,.0032f,.91f,.85f);
            BakePlaster(root,shader,"whitewash",Hex("e4ded0"),Hex("c4bcaa"),9,.0031f,.0020f,.94f,.72f);
            BakePlaster(root,shader,"ochre",Hex("b98a4e"),Hex("936b3a"),10,.0038f,.0027f,.88f,.79f);
        }

        static (float crack,float spall) PlasterDamage(float u,float v,int seed)
        {
            // A warped periodic cell network gives irregular junctions and branching faults,
            // unlike parallel diagonal hairlines. Gate the edges to leave intact expanses.
            const int cells=7;
            float x=u*cells+(Noise(u,v,7,7,seed+501)-.5f)*.56f+(Noise(u,v,43,43,seed+502)-.5f)*.12f;
            float y=v*cells+(Noise(u,v,8,8,seed+503)-.5f)*.56f+(Noise(u,v,41,41,seed+504)-.5f)*.12f;
            int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);
            float nearest=100,second=100;
            Vector2 firstPoint=Vector2.zero,secondPoint=Vector2.zero;
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
            {
                int cx=ix+i,cy=iy+j;
                int wx=Wrap(cx,cells),wy=Wrap(cy,cells);
                var point=new Vector2(cx+.14f+Hash(wx,wy,seed+505)*.72f,
                    cy+.14f+Hash(wx,wy,seed+506)*.72f);
                float d=(point-new Vector2(x,y)).sqrMagnitude;
                if(d<nearest){second=nearest;secondPoint=firstPoint;nearest=d;firstPoint=point;}
                else if(d<second){second=d;secondPoint=point;}
            }
            float edge=(second-nearest)/(2*Mathf.Max(.001f,Vector2.Distance(firstPoint,secondPoint))*cells);
            float local=Noise(u,v,13,13,seed+507);
            float gate=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.33f,.58f,local));
            float width=Mathf.Lerp(.00085f,.0033f,Noise(u,v,24,24,seed+508));
            float crack=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(width*.28f,width,edge)))*gate;

            // Isolated irregular patches and flakes along fault edges reveal the coat beneath.
            float damage=Noise(u,v,8,9,seed+520)*.56f+Noise(u,v,25,22,seed+521)*.30f
                +Noise(u,v,69,69,seed+522)*.14f;
            float island=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.66f,.71f,damage));
            float faultFlake=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.53f,.68f,damage))*
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.007f,.024f,edge)))*gate;
            return (crack,Mathf.Max(island,faultFlake));
        }

        static void BakePlaster(string root,Shader shader,string key,Color light,Color dark,int seed,
            float trowelDepth,float grainDepth,float baseRoughness,float porosity)
        {
            var material=AssetDatabase.LoadAssetAtPath<Material>(root+"/Materials/"+key+".mat");
            if(material==null) throw new InvalidOperationException("Missing authored plaster material "+key);
            if(HasHD(material)) return;
            WorldWearPolicy.Configure(material,shader);
            const int size=PhysicalSize;
            const float metres=4f;
            var colors=new Color[size*size];
            var heights=new float[size*size];
            var normals=new Color[size*size];
            var masks=new Color[size*size];
            Color substrateDark=Color.Lerp(dark,Hex("62594d"),.68f);
            Color substrateLight=Color.Lerp(dark,Hex("a39680"),.44f);
            float peakCrack=0,minAbsorption=1,maxAbsorption=0,peakSpall=0;
            for(int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                int i=y*size+x;
                float u=(x+.5f)/size,v=(y+.5f)/size;
                float coarse=Fbm(u,v,5,seed+510);
                float grain=Noise(u,v,185,185,seed+511);
                float fine=Noise(u,v,367,367,seed+512);
                float stroke=Noise(u,v,5,13,seed+513)*.68f+Noise(u,v,19,31,seed+515)*.32f-.5f;
                var (crack,spall)=PlasterDamage(u,v,seed);
                float pit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,.91f,Noise(u,v,121,121,seed+516)*.7f+fine*.3f));
                float streak=Noise(u,v,14,4,seed+514);
                float absorption=Mathf.Clamp01(porosity*(.22f+.64f*coarse+.32f*streak)+crack*.20f+pit*.12f+spall*.25f);
                minAbsorption=Mathf.Min(minAbsorption,absorption);
                maxAbsorption=Mathf.Max(maxAbsorption,absorption);
                peakCrack=Mathf.Max(peakCrack,crack);
                peakSpall=Mathf.Max(peakSpall,spall);
                float aggregate=Mathf.Pow(grain,1.6f);
                Color c=Color.Lerp(dark,light,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,.89f,coarse)));
                c=Shade(c,(.86f+.23f*grain+(fine-.5f)*.18f)*(1-.58f*crack-.14f*pit));
                Color substrate=Shade(Color.Lerp(substrateDark,substrateLight,grain),.82f+.32f*fine);
                c=Color.Lerp(c,substrate,spall);
                // Broken edges expose pale plaster; their actual shadow is in the normal/AO maps.
                float rim=4*spall*(1-spall);
                colors[i]=Color.Lerp(c,Shade(light,1.04f),rim*.24f);
                float coat=trowelDepth*stroke+grainDepth*(aggregate-.45f+(fine-.5f)*.68f-pit*.72f)-crack*.007f;
                float backing=-.014f+grainDepth*(grain-.5f)*1.15f+(fine-.5f)*.0015f;
                float h=Mathf.Lerp(coat,backing,spall);
                heights[i]=h;
                float rough=Mathf.Clamp01(Mathf.Lerp(baseRoughness+(grain-.5f)*.14f+pit*.06f,.98f,spall));
                masks[i]=new Color(rough,Mathf.Clamp01(1-crack*.53f*(1-spall)-pit*.18f-spall*.24f-rim*.21f),
                    Mathf.Clamp01(.72f+h/.026f),absorption);
            }
            float step=metres/size;
            for(int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                int i=y*size+x;
                float dx=(heights[y*size+Wrap(x+1,size)]-heights[y*size+Wrap(x-1,size)])/(2*step);
                float dy=(heights[Wrap(y+1,size)*size+x]-heights[Wrap(y-1,size)*size+x])/(2*step);
                var n=new Vector3(-dx,-dy,1).normalized;
                normals[i]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
            }
            material.SetTexture("_MainTex",Save(key,colors,false,false,size));
            material.SetTextureScale("_MainTex",Vector2.one/metres);
            material.SetTexture("_BumpMap",Save(key+"_n",normals,true,false,size));
            material.SetTextureScale("_BumpMap",Vector2.one/metres);
            material.SetTexture("_SurfaceMask",Save(key+"_pbr",masks,false,false,size,true,true));
            material.SetFloat("_UseSurfaceMask",1);
            material.SetFloat("_WallPlaster",1);
            material.SetFloat("_Metallic",0);
            material.SetFloat("_MicroStrength",.28f);
            material.SetFloat("_BumpScale",1.25f);
            EditorUtility.SetDirty(material);
            Debug.Log($"COVENANT_PLASTER_MATERIAL {key}: absorption={minAbsorption:F2}..{maxAbsorption:F2} peakCrack={peakCrack:F2} peakSpall={peakSpall:F2}");
        }

        [MenuItem("Covenant/World/Rebuild Plaster Materials")]
        public static void RebuildPlasterMaterials()
        {
            const string root="Assets/World/Generated";
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before rebuilding plaster materials.");
            Shader shader=Resources.Load<Shader>("CovenantBuildingWear");
            if(shader==null || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Building wear shader must compile before rebuilding plaster materials.");
            BakePlasterMaterials(root,shader);
            AssetDatabase.SaveAssets();
            Debug.Log("Covenant plaster materials rebuilt in place. Stone, pavement and geometry unchanged.");
        }

        static (Texture2D albedo,Texture2D normal,Texture2D mask) BakePhysical(string key,Pattern pattern,float relief,float roughness,bool packed)
        {
            int size=PhysicalSize, count=size*size;
            var colors=new Color[count];var height=new float[count];
            var normals=new Color[count];var masks=packed?new Color[count]:null;
            int salt=0;unchecked{foreach(char ch in key)salt=salt*31+ch;}
            bool timber=key.Contains("timber")||key=="charred";
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size,v=(y+.5f)/size;
                var (color,h)=pattern(u,v);
                // Fine grain and coarse erosion are decorrelated from stone/block IDs and remain tileable.
                float fine=Noise(u,v,timber?320:192,timber?24:192,salt+21);
                float grain=Noise(u,v,timber?74:72,timber?8:72,salt+22);
                float pit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.63f,.94f,fine*.7f+grain*.3f));
                float stain=Fbm(u,v,7,salt+23);
                float heightDetail=(fine-.5f)*.045f+(grain-.5f)*.085f-pit*.09f;
                int i=y*size+x;
                height[i]=Mathf.Clamp01(h+heightDetail);
                colors[i]=Shade(color,Mathf.Lerp(.86f,1.13f,stain)*Mathf.Lerp(.91f,1.08f,fine)*(1-pit*.15f));
            }
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                int i=y*size+x;float here=height[i];
                float left=height[y*size+Wrap(x-1,size)],right=height[y*size+Wrap(x+1,size)];
                float bottom=height[Wrap(y-1,size)*size+x],top=height[Wrap(y+1,size)*size+x];
                float strength=relief*size/512f;
                var n=new Vector3(-(right-left)*strength,-(top-bottom)*strength,1).normalized;
                normals[i]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
                if(packed)
                {
                    // Cavity estimate from local raised neighbours, with broad depression from the height field.
                    const int r=5;
                    float horizon=(height[y*size+Wrap(x-r,size)]+height[y*size+Wrap(x+r,size)]
                        +height[Wrap(y-r,size)*size+x]+height[Wrap(y+r,size)*size+x])*.25f;
                    float occlusion=Mathf.Clamp(1-Mathf.Max(0,horizon-here)*.8f-(1-here)*.16f,.45f,1);
                    float surfaceRoughness=Mathf.Clamp01(roughness+(1-here)*.12f+(Mathf.Abs(right-left)+Mathf.Abs(top-bottom))*.22f-.055f);
                    masks[i]=new Color(surfaceRoughness,occlusion,here,1);
                }
            }
            return (Save(key,colors,false,false,size),Save(key+"_n",normals,true,false,size),
                packed?Save(key+"_pbr",masks,false,false,size,true):null);
        }

        // The stone and the joint use the SAME cell boundary that defines the existing cobble layout.
        // Height is in metres; diffuse alpha is smoothness for the existing Built-in Standard terrain
        // shader, not opacity. All samples wrap, including the derivative and micrograin.
        static (Color color, float height, float face) PavingSample(float u, float v, int x, int y)
        {
            var (c, _, face) = CobbleSample(u, v, 11, Hex("877d6e"), Hex("443e36"), 36);
            float joint = 1f - face;
            float stain = Fbm(u,v,4,301);
            float grit = Noise(u,v,192,192,302);
            float fine = Hash(Wrap(x,PhysicalSize),Wrap(y,PhysicalSize),311);
            float moss = joint * Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.72f,Fbm(u,v,9,303)));
            float moisture = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.74f,stain));
            Color dryGrout = Color.Lerp(Hex("3f352b"),Hex("342c24"),moisture);
            Color grout = Color.Lerp(dryGrout,Color.Lerp(Hex("303a20"),Hex("465332"),grit),moss);
            Color stone = Shade(c, .90f + grit*.16f + (fine-.5f)*.20f);
            stone = Color.Lerp(stone, Color.white, face * Mathf.Pow(fine,12f) * .14f);
            Color albedo = Color.Lerp(grout,stone,face);
            // Rough, nonmetallic stone vs moist joints; moss remains matte instead of glossy green paint.
            float stoneSmoothness = .17f + .17f*grit + .065f*fine;
            float jointSmoothness = Mathf.Lerp(.30f,.64f,moisture);
            jointSmoothness = Mathf.Lerp(jointSmoothness,.20f,moss);
            albedo.a = Mathf.Lerp(jointSmoothness,stoneSmoothness,face);
            // 14 mm rounded shoulder into each recessed joint, plus sub-mm surface pitting and grain.
            float height = .014f*face + (grit-.5f)*(.0011f+face*.0012f)
                + (fine-.5f)*(.00016f+face*.00075f) + moss*.0015f;
            return (albedo,height,face);
        }

        static void BakePavingLayer(TerrainLayer layer)
        {
            if(HasHD(layer)) return;
            const int size = PhysicalSize;
            var colors = new Color[size*size];
            var heights = new float[size*size];
            var normals = new Color[size*size];
            int stoneCount=0,jointCount=0;
            float stoneSmoothness=0,jointSmoothness=0;
            for(int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                int i=y*size+x;
                var (color,h,face)=PavingSample((x+.5f)/size,(y+.5f)/size,x,y);
                colors[i]=color; heights[i]=h;
                if(face>.98f) { stoneCount++; stoneSmoothness+=color.a; }
                if(face<.02f) { jointCount++; jointSmoothness+=color.a; }
            }
            if(stoneCount==0 || jointCount==0)
                throw new InvalidOperationException("Paving must contain both stone faces and recessed joints.");
            float texelX=Mathf.Max(.001f,layer.tileSize.x)/size;
            float texelY=Mathf.Max(.001f,layer.tileSize.y)/size;
            for(int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                float dx=(heights[y*size+Wrap(x+1,size)]-heights[y*size+Wrap(x-1,size)])/(2*texelX);
                float dy=(heights[Wrap(y+1,size)*size+x]-heights[Wrap(y-1,size)*size+x])/(2*texelY);
                var n=new Vector3(-dx,-dy,1).normalized;
                normals[y*size+x]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
            }
            layer.diffuseTexture=Save("ground_paving",colors,false,false,size,false,true);
            layer.normalMapTexture=Save("ground_paving_n",normals,true,false,size);
            layer.maskMapTexture=null; // Built-in Standard consumes diffuse alpha for smoothness.
            layer.smoothnessSource=TerrainLayerSmoothnessSource.DiffuseAlphaChannel;
            layer.smoothness=.25f; // fallback for shaders which only support a constant
            layer.metallic=0;
            layer.normalScale=1;
            EditorUtility.SetDirty(layer);
            Debug.Log($"COVENANT_PAVING stone={stoneCount} joints={jointCount} meanSmoothness stone={stoneSmoothness/stoneCount:F3} joints={jointSmoothness/jointCount:F3}");
        }

        static void CreatePavingLayer(string root)
        {
            var existing=AssetDatabase.LoadAssetAtPath<TerrainLayer>(root+"/Layers/paving.terrainlayer");
            if(HasHD(existing)){layers["paving"]=existing;return;}
            var layer=existing != null ? existing : new TerrainLayer { name="paving", tileSize=Vector2.one*3f };
            BakePavingLayer(layer);
            if (existing == null) AssetDatabase.CreateAsset(layer,root+"/Layers/paving.terrainlayer");
            layers["paving"]=layer;
        }

        [MenuItem("Covenant/World/Rebuild Pavement Material")]
        public static void RebuildPavementMaterial()
        {
            const string root="Assets/World/Generated";
            var layer=AssetDatabase.LoadAssetAtPath<TerrainLayer>(root+"/Layers/paving.terrainlayer");
            if(layer==null) throw new InvalidOperationException("Assemble the world first: paving layer missing.");
            folder=root+"/Textures";
            BakePavingLayer(layer);
            int changed=0;
            // Standard terrain requires instanced rendering for its layer normal maps.
            // This sets a renderer option only: no height, splat, collider, mesh or TerrainData writes.
            foreach(var terrain in UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(terrain.terrainData==null || Array.IndexOf(terrain.terrainData.terrainLayers,layer)<0 ||
                    terrain.materialTemplate==null || terrain.materialTemplate.shader.name!="Nature/Terrain/Standard" ||
                    terrain.drawInstanced || !terrain.gameObject.scene.IsValid()) continue;
                Undo.RecordObject(terrain,"Enable pavement normal map rendering");
                terrain.drawInstanced=true;
                PrefabUtility.RecordPrefabInstancePropertyModifications(terrain);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
                changed++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Covenant pavement rebuilt in place. Terrain renderer settings updated: {changed}. Save scene if renderer settings changed.");
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex.Substring(0, 6), out var color);
            return color;
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
            }
        }

        static int Wrap(int i, int period) => (i % period + period) % period;

        static float Noise(float u, float v, int px, int py, int seed)
        {
            float x = u * px, y = v * py;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = Mathf.SmoothStep(0, 1, x - ix), fy = Mathf.SmoothStep(0, 1, y - iy);
            float a = Hash(Wrap(ix, px), Wrap(iy, py), seed), b = Hash(Wrap(ix + 1, px), Wrap(iy, py), seed);
            float c = Hash(Wrap(ix, px), Wrap(iy + 1, py), seed), d = Hash(Wrap(ix + 1, px), Wrap(iy + 1, py), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int period, int seed)
        {
            float sum = 0, amp = .5f;
            for (int o = 0; o < 5; o++, period *= 2, amp *= .5f) sum += Noise(u, v, period, period, seed + o) * amp;
            return sum / .96875f;
        }

        static Color Shade(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, 1);

        static Pattern Grain(Color light, Color dark, int period, int seed) => (u, v) =>
        {
            float n = Fbm(u, v, period, seed), speck = Hash((int)(u * Size), (int)(v * Size), seed + 9);
            return (Shade(Color.Lerp(dark, light, Mathf.InverseLerp(.28f, .72f, n)), .92f + speck * .16f), n + speck * .08f);
        };

        static Pattern Masonry(int rows, int cols, Color stone, Color mortar, int seed) => (u,v) =>
        {
            var (color,height,_)=MasonrySample(u,v,rows,cols,stone,mortar,seed);
            return (color,height);
        };

        static (Color color,float height,float face) MasonrySample(float u,float v,int rows,int cols,Color stone,Color mortar,int seed)
        {
            float y = v * rows;
            int row = Mathf.FloorToInt(y);
            float x = u * cols + (row % 2) * .5f + Hash(Wrap(row, rows), 0, seed) * .2f;
            int col = Mathf.FloorToInt(x);
            float wear = Fbm(u, v, 16, seed + 3);
            float edgeX = Mathf.Min(x - col, 1 - (x - col)) / cols, edgeY = Mathf.Min(y - row, 1 - (y - row)) / rows;
            float edge = Mathf.Min(edgeX, edgeY) + (wear - .5f) * .012f;
            float face = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.004f, .016f, edge));
            float tint = .78f + Hash(Wrap(col, cols), Wrap(row, rows), seed + 1) * .4f;
            var color = Color.Lerp(Shade(mortar, .85f + wear * .3f), Shade(stone, tint * (.75f + wear * .5f)), face);
            return (color, face * .8f + wear * .4f,face);
        }

        static Pattern Mossy(Pattern inner) => (u, v) =>
        {
            var (color, height) = inner(u, v);
            float moss = Mathf.InverseLerp(.52f, .66f, Fbm(u, v, 5, 91));
            return (Color.Lerp(color, Hex("4f5e33"), moss * .85f), height + moss * .15f);
        };

        static Pattern Cobble(int cells, Color stone, Color gap, int seed) => (u,v) =>
        {
            var (color,height,_) = CobbleSample(u,v,cells,stone,gap,seed);
            return (color,height);
        };

        static (Color color,float height,float face) CobbleSample(float u,float v,int cells,Color stone,Color gap,int seed)
        {
            float x = u * cells, y = v * cells, f1 = 9, f2 = 9;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), id = 0;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int cx = Wrap(ix + i, cells), cy = Wrap(iy + j, cells);
                    float dx = ix + i + .15f + Hash(cx, cy, seed) * .7f - x;
                    float dy = iy + j + .15f + Hash(cx, cy, seed + 1) * .7f - y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < f1) { f2 = f1; f1 = d; id = cy * cells + cx; }
                    else if (d < f2) f2 = d;
                }
            float wear = Fbm(u, v, 24, seed + 4);
            float face = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.03f, .2f, f2 - f1));
            var color = Color.Lerp(Shade(gap, .8f + wear * .4f), Shade(stone, .75f + Hash(id, 0, seed + 2) * .4f + (wear - .5f) * .5f), face);
            return (color, face * (1 - f1 * .35f) + wear * .15f, face);
        }

        static Pattern Planks(int count, Color wood, int seed) => (u, v) =>
        {
            float x = u * count;
            int plank = Mathf.FloorToInt(x);
            float grain = Noise(u, v, count * 9, 4, seed) * .6f + Noise(u, v, count * 23, 9, seed + 1) * .4f;
            float groove = Mathf.InverseLerp(0, .07f, Mathf.Min(x - plank, 1 - (x - plank)));
            float tint = .8f + Hash(Wrap(plank, count), 0, seed) * .35f;
            return (Shade(wood, tint * (.65f + grain * .7f) * (.45f + .55f * groove)), groove * .7f + grain * .3f);
        };

        static Pattern Shingles(int rows, int cols, Color tile, bool rounded, int seed) => (u, v) =>
        {
            float y = v * rows;
            int row = Mathf.FloorToInt(y);
            float x = u * cols + (rounded ? 0 : (row % 2) * .5f);
            int col = Mathf.FloorToInt(x);
            float fx = x - col, fy = y - row, wear = Fbm(u, v, 16, seed + 2);
            float lip = 1 - fy;
            float profile = rounded ? Mathf.Sin(fx * Mathf.PI) : Mathf.InverseLerp(0, .06f, Mathf.Min(fx, 1 - fx));
            float shade = (.55f + .45f * Mathf.InverseLerp(0, .25f, fy)) * (.6f + .4f * profile);
            float tint = .8f + Hash(Wrap(col, cols), Wrap(row, rows), seed) * .35f + (wear - .5f) * .4f;
            return (Shade(tile, tint * (.45f + .7f * shade)), lip * .6f + profile * .4f);
        };

        static Pattern Thatch(Color straw, int seed) => (u, v) =>
        {
            float strand = Noise(u, v, 160, 12, seed) * .65f + Noise(u, v, 70, 30, seed + 1) * .35f;
            float layer = Mathf.Repeat(v * 6 + Noise(u, v, 30, 6, seed + 2) * .4f, 1);
            return (Shade(straw, (.4f + strand * .95f) * (.7f + .3f * layer)), strand * .6f + (1 - layer) * .4f);
        };

        static Pattern Furrows(Color soil, Color crop, int seed) => (u, v) =>
        {
            float ridge = Mathf.Sin(u * Mathf.PI * 16) * .5f + .5f, n = Fbm(u, v, 32, seed);
            float plant = Mathf.InverseLerp(.45f, .75f, ridge * .55f + n * .6f);
            return (Shade(Color.Lerp(soil, crop, plant), .7f + n * .6f), ridge * .7f + plant * .3f);
        };

        static Pattern Weave(Color dye, int seed) => (u, v) =>
        {
            float thread = (Mathf.Sin(u * Mathf.PI * 256) * Mathf.Sin(v * Mathf.PI * 256)) * .5f + .5f;
            float fold = Fbm(u, v, 4, seed);
            return (Shade(dye, .65f + fold * .55f + thread * .12f), fold + thread * .1f);
        };

        static float Segment(Vector2 p, float ax, float ay, float bx, float by)
        {
            Vector2 a = new Vector2(ax, ay), ab = new Vector2(bx, by) - a;
            return (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)).magnitude;
        }

        static bool Hammers(Vector2 p) =>
            Segment(p, .28f, .3f, .68f, .68f) < .028f || Segment(p, .72f, .3f, .32f, .68f) < .028f ||
            Segment(p, .6f, .76f, .76f, .6f) < .055f || Segment(p, .4f, .76f, .24f, .6f) < .055f;

        static bool Drop(Vector2 p)
        {
            var q = p - new Vector2(.5f, .43f);
            bool body = q.magnitude < .17f || (q.y > 0 && q.y < .34f && Mathf.Abs(q.x) < .158f * (1 - q.y / .34f) + .004f);
            return body || (Mathf.Abs(p.y - .18f - Mathf.Sin(p.x * 25) * .025f) < .022f && Mathf.Abs(p.x - .5f) < .3f);
        }

        static bool TwinTides(Vector2 p)
        {
            if (Mathf.Abs(p.x - .5f) > .32f) return false;
            float wave = Mathf.Sin(p.x * 20) * .06f;
            return Mathf.Abs(p.y - .6f - wave) < .035f || Mathf.Abs(p.y - .4f + wave) < .035f;
        }

        static bool SunStar(Vector2 p)
        {
            var q = p - new Vector2(.5f, .52f);
            float r = q.magnitude, a = Mathf.Atan2(q.y, q.x);
            return r < .11f || (r < .16f + .17f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 4)), 8) && r > .135f);
        }

        static bool Flame(Vector2 p)
        {
            var q = p - new Vector2(.5f, .42f);
            float sway = Mathf.Sin(q.y * 14) * .05f * Mathf.Clamp01(q.y * 5);
            bool outer = q.magnitude < .18f || (q.y > 0 && q.y < .38f && Mathf.Abs(q.x - sway) < .17f * (1 - q.y / .38f));
            return outer && !((q - new Vector2(0, -.04f)).magnitude < .075f);
        }

        static void Banner(string root, string key, Color field, Func<Vector2, bool> emblem)
        {
            var cloth = Weave(field, 40);
            var gold = Weave(Hex("d9b25a"), 41);
            Pattern pattern = (u, v) =>
            {
                bool border = u < .07f || u > .93f || v < .05f || v > .95f;
                return border || emblem(new Vector2(u, v)) ? gold(u, v) : cloth(u, v);
            };
            var material = Surface(root, key, 1f, .05f, .5f, pattern);
            material.mainTextureScale = Vector2.one;
        }

        static Texture2D Save(string name, Color[] pixels, bool normal, bool clamp, int size=Size, bool linear=false, bool preserveAlpha=false, bool landscapeRelief=false)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, linear || normal);
            texture.SetPixels(pixels);
            var path = folder + "/" + name + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.sRGBTexture = !normal && !linear;
            importer.anisoLevel = size > Size ? 8 : 4;
            if(preserveAlpha)
            {
                importer.alphaSource=TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency=false;
                importer.mipmapEnabled=true;
                importer.textureCompression=TextureImporterCompression.CompressedHQ;
            }
            if(landscapeRelief)
            {
                // Avoid block-compression artifacts in the ground normals and color.
                importer.filterMode=FilterMode.Trilinear;
                importer.mipmapEnabled=true;
                importer.anisoLevel=16;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.convertToNormalmap=false;
                importer.ClearPlatformTextureSettings("Standalone");
            }
            importer.maxTextureSize = size;
            var platform=importer.GetDefaultPlatformTextureSettings();
            platform.maxTextureSize=size;
            if(landscapeRelief)
            {
                platform.format=TextureImporterFormat.Automatic;
                platform.textureCompression=TextureImporterCompression.Uncompressed;
            }
            importer.SetPlatformTextureSettings(platform);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static (Texture2D albedo, Texture2D normal) Bake(string key, Pattern pattern, float relief, bool clamp)
        {
            var color = new Color[Size * Size];
            var height = new float[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var (c, h) = pattern((x + .5f) / Size, (y + .5f) / Size);
                    c.a = 1;
                    color[y * Size + x] = c;
                    height[y * Size + x] = h;
                }
            var normals = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float dx = height[y * Size + Wrap(x + 1, Size)] - height[y * Size + Wrap(x - 1, Size)];
                    float dy = height[Wrap(y + 1, Size) * Size + x] - height[Wrap(y - 1, Size) * Size + x];
                    var n = new Vector3(-dx * relief, -dy * relief, 1).normalized;
                    normals[y * Size + x] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1);
                }
            return (Save(key, color, false, clamp), Save(key + "_n", normals, true, clamp));
        }

        static Material Create(string root, string key)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(root + "/Materials/" + key + ".mat");
            if (existing != null) { materials[key] = existing; return existing; }
            var material = new Material(Shader.Find("Standard")) { name = key, enableInstancing = true };
            AssetDatabase.CreateAsset(material, root + "/Materials/" + key + ".mat");
            materials[key] = material;
            return material;
        }

        static Material Surface(string root, string key, float metres, float smoothness, float relief, Pattern pattern, float metallic = 0)
        {
            var existing=AssetDatabase.LoadAssetAtPath<Material>(root+"/Materials/"+key+".mat");
            if(HasHD(existing)){materials[key]=existing;return existing;}
            var (albedo, normal) = Bake(key, pattern, relief, key.StartsWith("banner"));
            var material = Create(root, key);
            material.mainTexture = albedo;
            material.mainTextureScale = Vector2.one / metres;
            material.SetTexture("_BumpMap", normal);
            material.SetTextureScale("_BumpMap",Vector2.one/metres);
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_Glossiness", smoothness);
            material.SetFloat("_Metallic", metallic);
            WorldWearPolicy.Configure(material, Resources.Load<Shader>("CovenantBuildingWear"));
            return material;
        }

        static void Glow(string key, Color color, float intensity, string root)
        {
            var material = Create(root, key);
            material.color = color;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * intensity);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        static void Water(string root, string key, Color tint, float metres)
        {
            var ripples = Grain(Color.white, new Color(.8f, .86f, .9f), 10, 50);
            var material = Surface(root, key, metres, .86f, 2f, ripples);
            material.color = tint;
            material.SetFloat("_Mode", 3);
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = 3000;
        }

        [MenuItem("Covenant/World/Refresh Ground Textures")]
        public static void RefreshGroundTextures()
        {
            const string root="Assets/World/Generated";
            folder=root+"/Textures";
            BakeLandscapeLayers(root);
            AssetDatabase.SaveAssets();
        }

        // Two rotated periodic noise domains break the visible square lattice without seams.
        static float ReliefNoise(float u,float v,int frequency,int seed)
        {
            int other=Mathf.Max(1,Mathf.RoundToInt(frequency*.65f));
            float a=Noise(u+v,v-u,frequency,frequency,seed);
            float b=Noise(2*u-v,u+2*v,other,other,seed+103);
            return a*.58f+b*.42f;
        }

        static Vector2 ReliefDomain(float u,float v,int seed)
        {
            return new Vector2(u+(Noise(u,v,5,5,seed)-.5f)*.12f,
                v+(Noise(u,v,5,5,seed+1)-.5f)*.12f);
        }

        // A surface sample separates base colour and micro-grain from the broad relief pass.
        delegate (Color color,float microHeight,float macroHeight) LandscapePattern(float u,float v);

        // Heights are defined in metres before computing tangent-space normals.
        // This avoids arbitrary bump strengths that change with texture resolution.
        internal static TerrainLayer BakeLandscapeLayers(string root)
        {
            folder=root+"/Textures";
            Color grassLight=Hex("6f8245"),grassDark=Hex("4c602e");
            Color sandLight=Hex("cdb783"),sandDark=Hex("ad9663");
            Color dirtLight=Hex("917651"),dirtDark=Hex("6b5437");
            Color rockLight=Hex("857b6e"),rockDark=Hex("524a43"),ashLight=Hex("514944"),ashDark=Hex("2a2523");
            Color rootDark=Hex("574735"),rootLight=Hex("82694a"),forestDark=Hex("4f4935"),forestLight=Hex("77734c");

            (Color,float,float) Grass(float u,float v)
            {
                var p=ReliefDomain(u,v,600);
                float swell=ReliefNoise(p.x,p.y,5,601),clumps=ReliefNoise(p.x,p.y,22,602),fine=ReliefNoise(p.x,p.y,115,603);
                float tuft=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.74f,clumps));
                float hollow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.57f,.85f,ReliefNoise(p.x,p.y,11,604)));
                // Soft soil undulation with fine, irregular tufts instead of square raised cells.
                float relief=(swell-.5f)*.025f+tuft*.009f-hollow*.006f;
                Color c=Color.Lerp(grassDark,grassLight,.28f+.44f*swell+.20f*tuft);
                return (Shade(c,.94f+.12f*fine),(fine-.5f)*.0015f,relief);
            }

            (Color,float,float) Sand(float u,float v)
            {
                var p=ReliefDomain(u,v,610);
                float grain=ReliefNoise(p.x,p.y,128,611),broad=ReliefNoise(p.x,p.y,4,612);
                float fleck=ReliefNoise(p.x,p.y,42,613);
                // Compacted road centre: millimetre-scale grain, not a rough cobbled surface.
                return (Shade(Color.Lerp(sandDark,sandLight,.30f+.48f*broad),.96f+.08f*grain),
                    (grain-.5f)*.0008f+(fleck-.5f)*.0007f,(broad-.5f)*.0015f);
            }

            (Color,float,float) Shoulder(float u,float v)
            {
                var p=ReliefDomain(u,v,620);
                float broken=ReliefNoise(p.x,p.y,9,621),stones=ReliefNoise(p.x,p.y,28,622),grain=ReliefNoise(p.x,p.y,120,623);
                float pebble=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.56f,.85f,stones));
                float ruts=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.56f,.83f,ReliefNoise(p.x,p.y,13,624)));
                float relief=(broken-.5f)*.015f+pebble*.004f-ruts*.008f;
                Color c=Color.Lerp(dirtDark,dirtLight,.20f+.60f*broken);
                return (Shade(c,.94f+.12f*grain+.06f*pebble),(grain-.5f)*.0018f,relief);
            }

            (Color,float,float) Forest(float u,float v)
            {
                var p=ReliefDomain(u,v,630);
                float warp=ReliefNoise(p.x,p.y,5,631)-.5f;
                float fineWarp=ReliefNoise(p.x,p.y,18,632)-.5f;
                // Periodic, branching ridge families with variable width and interrupted runs.
                float a=u+2*v+.35f*warp+.075f*fineWarp;
                float b=2*u-v-.33f*warp+.065f*Noise(u,v,21,21,633);
                float da=Mathf.Abs(a-Mathf.Round(a)),db=Mathf.Abs(b-Mathf.Round(b));
                float width=Mathf.Lerp(.018f,.066f,Noise(u,v,11,11,634));
                float primary=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(width*.12f,width,da)))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.55f,Noise(u,v,6,8,635)));
                float branch=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.006f,width*.62f,db)))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,.68f,Noise(u,v,9,7,636)));
                float root=Mathf.Clamp01(Mathf.Max(primary,branch*.72f));
                float mound=ReliefNoise(p.x,p.y,6,637),litter=ReliefNoise(p.x,p.y,39,638),fine=ReliefNoise(p.x,p.y,114,639);
                float relief=(mound-.5f)*.035f+root*.046f;
                Color floor=Shade(Color.Lerp(forestDark,forestLight,.20f+.60f*mound),.92f+.14f*litter);
                Color bark=Shade(Color.Lerp(rootDark,rootLight,ReliefNoise(p.x,p.y,42,640)),.94f+.12f*fine);
                return (Color.Lerp(floor,bark,root*.70f),(litter-.5f)*.006f+(fine-.5f)*.0015f,relief);
            }

            (Color,float,float) Rock(float u,float v)
            {
                var p=ReliefDomain(u,v,650);
                float outcrop=ReliefNoise(p.x,p.y,5,651),grain=ReliefNoise(p.x,p.y,93,652);
                float seam=ReliefNoise(p.x,p.y,16,653);
                float fissure=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.018f,.065f,Mathf.Abs(seam-.47f)));
                Color c=Color.Lerp(rockDark,rockLight,.25f+.53f*outcrop);
                return (Shade(c,.94f+.12f*grain-.10f*fissure),(grain-.5f)*.002f,
                    (outcrop-.5f)*.031f-fissure*.009f);
            }

            (Color,float,float) Ash(float u,float v)
            {
                var p=ReliefDomain(u,v,660);
                float drift=ReliefNoise(p.x,p.y,5,661),soot=ReliefNoise(p.x,p.y,24,662),grain=ReliefNoise(p.x,p.y,112,663);
                Color c=Color.Lerp(ashDark,ashLight,.25f+.52f*drift);
                return (Shade(c,.92f+.12f*grain+.07f*soot),(grain-.5f)*.001f,(drift-.5f)*.009f);
            }

            BakeReliefLayer(root,"rock",4f,Rock,.045f);
            BakeReliefLayer(root,"ash",2f,Ash,.02f);
            BakeReliefLayer(root,"grass",3f,Grass,.06f);
            BakeReliefLayer(root,"sand",2f,Sand,.12f);
            BakeReliefLayer(root,"dirt",2f,Shoulder,.035f);
            return BakeReliefLayer(root,"forest_grass",5f,Forest,.04f);
        }

        // Pass two: rasterise little objects into the texture and physical height field.
        // Stamps are soft-edged and wrap across tile edges; no extra scene meshes or terrain layers.
        static void StampLandscape(Color[] color,float[] height,int size,float metres,
            float u,float v,float rx,float ry,float angle,Color tint,float opacity,float rise)
        {
            float cx=u*size,cy=v*size;
            float px=Mathf.Max(.75f,rx*size/metres),py=Mathf.Max(.75f,ry*size/metres);
            float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
            int bound=Mathf.CeilToInt(Mathf.Max(px,py)+1);
            int ix=Mathf.FloorToInt(cx),iy=Mathf.FloorToInt(cy);
            for(int y=iy-bound;y<=iy+bound;y++)for(int x=ix-bound;x<=ix+bound;x++)
            {
                float dx=x+.5f-cx,dy=y+.5f-cy;
                float a=(c*dx+s*dy)/px,b=(-s*dx+c*dy)/py;
                float radius=a*a+b*b;
                if(radius>=1)continue;
                float mask=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,1f,radius));
                int index=Wrap(y,size)*size+Wrap(x,size);
                color[index]=Color.Lerp(color[index],tint,opacity*mask);
                height[index]+=rise*mask;
            }
        }

        static void ScatterLandscapeDetails(string key,float metres,int size,Color[] color,float[] height)
        {
            // Stable per-surface seed, independent of the current world or editor RNG.
            int seed=7919;
            foreach(char c in key)seed=unchecked(seed*31+c);
            var rng=new System.Random(seed);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            float Angle()=>Range(0,Mathf.PI*2);
            void Stamp(float u,float v,float rx,float ry,Color tint,float opacity,float rise)=>
                StampLandscape(color,height,size,metres,u,v,rx,ry,Angle(),tint,opacity,rise);
            void Tuft(float u,float v,int blades,bool dry)
            {
                Color low=dry?Hex("786943"):Hex("43552d");
                Color high=dry?Hex("a49660"):Hex("849653");
                // A cluster of differently angled narrow blade marks, not a square noise patch.
                for(int blade=0;blade<blades;blade++)
                    Stamp(u+Range(-.032f,.032f)/metres,v+Range(-.032f,.032f)/metres,
                        Range(.0025f,.006f),Range(.012f,.034f),Color.Lerp(low,high,Range(0,1)),
                        Range(.28f,.52f),Range(.001f,.0035f));
            }

            float area=metres*metres;
            int count;
            if(key=="grass"||key=="forest_grass")
            {
                bool forest=key=="forest_grass";
                count=Mathf.RoundToInt(area*(forest?42:110));
                for(int i=0;i<count;i++)
                {
                    float u=Range(0,1),v=Range(0,1);
                    // Cluster the blades into irregular local patches with open ground between them.
                    if(Range(0,1)>.25f+.75f*ReliefNoise(u,v,8,seed))continue;
                    Tuft(u,v,rng.Next(3,8),Range(0,1)<(forest?.32f:.12f));
                }
                if(forest)
                    for(int i=0;i<Mathf.RoundToInt(area*70);i++)
                        Stamp(Range(0,1),Range(0,1),Range(.006f,.018f),Range(.015f,.045f),
                            Color.Lerp(Hex("4e4031"),Hex("9b8050"),Range(0,1)),.38f,Range(.001f,.003f));
                return;
            }
            // Keep sand grains tiny and low, with noticeably larger chips on rough shoulders and rock.
            bool sand=key=="sand",ash=key=="ash",rock=key=="rock";
            count=Mathf.RoundToInt(area*(sand?280:ash?180:rock?65:48));
            Color dark=sand?Hex("a9946b"):ash?Hex("312a26"):rock?Hex("615950"):Hex("6c5740");
            Color light=sand?Hex("d5c39b"):ash?Hex("75695c"):rock?Hex("a29882"):Hex("a28e6e");
            for(int i=0;i<count;i++)
            {
                float u=Range(0,1),v=Range(0,1);
                if(!sand&&!ash&&Range(0,1)>.30f+.7f*ReliefNoise(u,v,6,seed))continue;
                float radius=sand?Range(.0015f,.0045f):ash?Range(.002f,.009f):Range(.008f,.033f);
                Stamp(u,v,radius,radius*Range(.55f,1.25f),
                    Color.Lerp(dark,light,Range(0,1)),sand?.24f:.42f,
                    sand?Range(.00015f,.0006f):ash?Range(.0004f,.0015f):Range(.002f,.009f));
            }
            if(key=="dirt")
                for(int i=0;i<Mathf.RoundToInt(area*5);i++)
                    Tuft(Range(0,1),Range(0,1),rng.Next(2,5),true);
        }

        static TerrainLayer BakeReliefLayer(string root,string key,float metres,LandscapePattern pattern,float smoothness)
        {
            var existing=AssetDatabase.LoadAssetAtPath<TerrainLayer>(root+"/Layers/"+key+".terrainlayer");
            if(HasHD(existing)){layers[key]=existing;return existing;}
            const int size=2048;
            var color=new Color[size*size];
            var micro=new float[size*size];
            var macro=new float[size*size];
            var normal=new Color[size*size];
            // Pass one: natural base surface and fine material grain. Cache the separate broad relief.
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                var sample=pattern((x+.5f)/size,(y+.5f)/size);
                int i=y*size+x;color[i]=sample.color;micro[i]=sample.microHeight;macro[i]=sample.macroHeight;
            }
            ScatterLandscapeDetails(key,metres,size,color,micro);
            // Pass three: compose physical slopes at two scales. Fine stamped objects retain
            // their silhouettes while broad mounds, root ridges and ruts remain smooth.
            float step=metres/size;
            int fineRadius=Mathf.Max(1,Mathf.RoundToInt(.0035f/step));
            int broadRadius=Mathf.Max(1,Mathf.RoundToInt(.020f/step));
            Vector2 Gradient(float[] field,int x,int y,int radius)
            {
                float span=2*radius*step;
                return new Vector2((field[y*size+Wrap(x+radius,size)]-field[y*size+Wrap(x-radius,size)])/span,
                    (field[Wrap(y+radius,size)*size+x]-field[Wrap(y-radius,size)*size+x])/span);
            }
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                var slope=Vector2.ClampMagnitude(Gradient(micro,x,y,fineRadius),.85f)+
                    Vector2.ClampMagnitude(Gradient(macro,x,y,broadRadius),.75f);
                var n=new Vector3(-slope.x,-slope.y,1).normalized;
                normal[y*size+x]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
            }
            string path=root+"/Layers/"+key+".terrainlayer";
            var layer=AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if(layer==null)
            {
                layer=new TerrainLayer{name=key};
                AssetDatabase.CreateAsset(layer,path);
            }
            layer.diffuseTexture=Save("ground_"+key,color,false,false,size,landscapeRelief:true);
            layer.normalMapTexture=Save("ground_"+key+"_n",normal,true,false,size,landscapeRelief:true);
            layer.tileSize=Vector2.one*metres;
            layer.normalScale=.75f;
            layer.smoothness=smoothness;layer.metallic=0;
            layer.smoothnessSource=TerrainLayerSmoothnessSource.Constant;
            layers[key]=layer;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        static void Ground(string root, string key, float metres, Pattern pattern)
        {
            var existing=AssetDatabase.LoadAssetAtPath<TerrainLayer>(root+"/Layers/"+key+".terrainlayer");
            if(HasHD(existing)){layers[key]=existing;return;}
            var (albedo, normal, _) = BakePhysical("ground_" + key, pattern, 1.5f, .9f, false);
            var layer = existing != null ? existing : new TerrainLayer();
            layer.name = key;
            layer.diffuseTexture = albedo;
            layer.normalMapTexture = normal;
            layer.tileSize = Vector2.one * metres;
            layer.smoothness = 0;
            layer.metallic = 0;
            layer.smoothnessSource = TerrainLayerSmoothnessSource.Constant;
            if (existing == null) AssetDatabase.CreateAsset(layer, root + "/Layers/" + key + ".terrainlayer");
            EditorUtility.SetDirty(layer);
            layers[key] = layer;
        }
    }
}
