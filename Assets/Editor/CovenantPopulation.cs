using System.Collections.Generic;
using System.IO;
using System.Linq;
using UMA;
using UMA.CharacterSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Random = System.Random;

/// <summary>Places the story bible's cast and the background population into the GameWorld scene.</summary>
public static class CovenantPopulation
{
    const string ScenePath = "Assets/Scenes/GameWorld.unity";
    const string RootName = "Trivium People";

    const string Hearthspire = "C01 Ember hearth-clans/Hearthspire (Ember city)",
        Forge = "C01 Ember hearth-clans/Forge town", Mine = "C01 Ember hearth-clans/Mining village",
        Council = "C02 River covenant/Confluence council town", Millford = "C02 River covenant/Millford village",
        Levee = "C02 River covenant/Levee village", Estuary = "C02 River covenant/Estuary market",
        Monastery = "C02 River covenant/Waterfall monastery",
        WestPort = "C03 Strait confederacy/Western harbour", EastPort = "C03 Strait confederacy/Eastern harbour",
        Fishing = "C03 Strait confederacy/Fishing village", EastFishing = "C03 Strait confederacy/Eastern fishing village",
        Capital = "C04 Highland dominion/Celestial capital", CourtTown = "C04 Highland dominion/Border court town",
        Cliffs = "C04 Highland dominion/Cliff refuge", Summit = "C04 Highland dominion/Summit observatory",
        Crossroads = "C05 Free hearth communities/Free Hearth crossroads",
        Border = "C05 Free hearth communities/River border refuge", Sanctuary = "C05 Free hearth communities/Border sanctuary",
        Ruins = "C06 First empire ruins/Burned imperial capital";

    struct Person
    {
        public string Id, Name, Civ, Outfit, Settlement, Landmark;
        public bool Female;
        public float Height, Weight, Muscle;
        public int Skin, Hair, Style, Bodies;
    }

    // Height, weight and muscle are UMA DNA values (0.5 is average). Style 0 is bald or shaved.
    static Person P(string id, string name, string civ, bool female, float height, float weight, float muscle,
        int skin, int hair, int style, string outfit, string settlement, string landmark, int bodies = 1) =>
        new Person { Id = id, Name = name, Civ = civ, Female = female, Height = height, Weight = weight, Muscle = muscle,
            Skin = skin, Hair = hair, Style = style, Outfit = outfit, Settlement = settlement, Landmark = landmark, Bodies = bodies };

    const bool F = true, M = false;

    static readonly Person[] Cast =
    {
        P("CH001", "Iren", "C01", F, .52f, .45f, .55f, 2, 1, 2, "ranger", Hearthspire, "City gates"),
        P("CH002", "Marek Flint", "C01", M, .50f, .62f, .40f, 1, 5, 1, "clerk", Hearthspire, "City archive"),
        P("CH003", "Sera Flint", "C01", F, .46f, .50f, .48f, 1, 2, 1, "dress", Hearthspire, "Market arch"),
        P("CH004", "Elias Ash", "C01", M, .60f, .34f, .36f, 0, 5, 3, "robePlain", Hearthspire, "Temple of the First Flame"),
        P("CH005", "Nella Coal", "C01", F, .36f, .56f, .32f, 2, 6, 1, "dressFine", Hearthspire, "Burial grounds"),
        P("CH006", "Tomas Flint", "C01", M, .42f, .38f, .38f, 1, 2, 2, "smith", Hearthspire, "Records office"),
        P("CH007", "Ada Cinder", "C01", F, .40f, .34f, .44f, 3, 0, 3, "peasant", Hearthspire, "BurnedHouse"),
        P("CH008", "Corin Ash", "C01", M, .64f, .55f, .68f, 2, 3, 1, "guard", Hearthspire, "Watchtower"),
        P("CH009", "Liora Reed", "C01", F, .54f, .48f, .46f, 4, 0, 2, "dress", Hearthspire, "Refuge"),
        P("CH010", "Varek Coal", "C01", M, .48f, .72f, .42f, 0, 3, 0, "official", Hearthspire, "Detention yard"),
        P("CH011", "Jessa Flint", "C01", F, .50f, .36f, .60f, 2, 4, 3, "ranger", Hearthspire, "Market arch"),
        P("CH012", "Orin Ash", "C01", M, .57f, .36f, .58f, 3, 1, 2, "ranger", Mine, "Mine head"),
        P("CH013", "Bela Ford", "C02", F, .44f, .68f, .52f, 3, 2, 1, "worker", Border, "Refuge hall"),
        P("CH014", "Neris Reed", "C02", F, .57f, .42f, .40f, 4, 0, 1, "robeGreen", Millford, "Rain shrine"),
        P("CH015", "Mara Ford", "C02", F, .48f, .46f, .50f, 3, 1, 3, "dress", Border, "Unbound Flame sanctuary"),
        P("CH016", "Tarin Reed", "C02", M, .53f, .48f, .50f, 4, 0, 2, "peasant", Council, "Signal tower"),
        P("CH017", "Evin Ford", "C02", M, .58f, .58f, .46f, 3, 5, 3, "robeFine", Council, "Water council hall"),
        P("CH019", "Kess Ford", "C02", F, .42f, .52f, .56f, 2, 3, 2, "worker", Council, "Signal tower"),
        P("CH020", "Dalen Reed", "C02", M, .62f, .46f, .52f, 4, 1, 1, "merchant", Border, "Refuge hall"),
        P("CH021", "Ressa Ford", "C02", F, .55f, .40f, .48f, 3, 4, 0, "official", Council, "Council archive"),
        P("CH023", "Niko Quill", "C02", M, .38f, .42f, .46f, 2, 2, 3, "worker", Border, "Unbound Flame sanctuary"),
        P("CH024", "Malen Hearth", "C05", F, .47f, .60f, .34f, 4, 6, 3, "robeFine", Crossroads, "Assembly hall"),
        P("CH025", "Rian Hearth", "C05", M, .55f, .54f, .55f, 2, 2, 1, "official", Crossroads, "Well"),
        P("CH027", "Tessa Quill", "C05", F, .51f, .57f, .45f, 1, 3, 2, "dress", Crossroads, "Common library"),
        P("CH028", "Council of Five Voices", "C05", F, .50f, .50f, .40f, 2, 5, 1, "robePlain", Crossroads, "Assembly hall", 5),
        P("CH029", "Jorin Hearth", "C05", M, .66f, .42f, .40f, 3, 6, 2, "robeMage", Crossroads, "Tribunal"),
        P("CH030", "Aela Quill", "C05", F, .45f, .38f, .38f, 0, 4, 1, "dressFine", Crossroads, "Memorial"),
        P("CH031", "Soren Ford", "C02", M, .63f, .44f, .64f, 1, 3, 2, "merchant", Council, "Water council hall"),
        P("CH032", "Vessa Keel", "C05", F, .49f, .66f, .42f, 4, 0, 3, "merchant", Crossroads, "Well"),
        P("CH033", "Mira Salt", "C03", F, .59f, .48f, .57f, 3, 1, 2, "merchant", WestPort, "Warehouse"),
        P("CH034", "Lysa Ford", "C02", F, .53f, .35f, .42f, 1, 4, 3, "robePlain", Levee, "Rain shrine"),
        P("CH035", "Davin Hearth", "C05", M, .54f, .50f, .66f, 4, 1, 0, "guard", Crossroads, "Guard hall"),
        P("CH036", "Open Assembly Coalition", "C05", M, .50f, .50f, .50f, 2, 2, 1, "peasant", Crossroads, "Assembly hall", 6),
        P("CH037", "Tavin Keel", "C03", M, .56f, .60f, .62f, 2, 5, 3, "worker", WestPort, "Lighthouse"),
        P("CH038", "Daven Vale", "C04", M, .40f, .40f, .40f, 1, 2, 1, "peasant", CourtTown, "Border court"),
        P("CH039", "Oren Salt", "C03", M, .52f, .66f, .36f, 3, 6, 0, "robeMage", EastPort, "Temple of the Twin Tides"),
        P("CH040", "Kara Vale", "C04", F, .56f, .50f, .66f, 1, 4, 2, "smith", Capital, "Arsenal"),
        P("CH041", "Rovan Vale", "C04", M, .68f, .58f, .72f, 0, 3, 2, "knight", EastFishing, "Passage shrine"),
        P("CH042", "Bren Vale", "C04", M, .58f, .46f, .60f, 2, 1, 3, "knight", Cliffs, "Star Exile shrine"),
        P("CH043", "Selka Vale", "C04", F, .61f, .40f, .44f, 0, 0, 1, "robeFine", Capital, "Provincial court"),
        P("CH044", "Ivara Vale", "C04", F, .64f, .52f, .62f, 2, 3, 3, "guard", Capital, "Coronation ground"),
        P("CH045", "Salen Crown", "C04", M, .46f, .52f, .30f, 0, 6, 3, "robeGreen", Ruins, "Serpent Sovereign"),
        P("CH046", "Perrin Quill", "C04", M, .60f, .32f, .32f, 1, 4, 1, "robePlain", Capital, "Sacred archive"),
        P("CH047", "Edda Vale", "C04", F, .43f, .54f, .40f, 1, 5, 2, "dressFine", Summit, "Celestial observatory"),
        P("CH048", "Federation Delegates", "C01", F, .55f, .50f, .50f, 2, 1, 2, "official", Crossroads, "Assembly hall", 5),
    };

    static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

    static readonly Color[] Skins = { Hex("FFE3D1"), Hex("F2C9A8"), Hex("D9A57E"), Hex("B07A55"), Hex("7A4F38") };
    static readonly Color[] Hairs = { Hex("120D0A"), Hex("3A2416"), Hex("6B4423"), Hex("9C6B30"), Hex("8A2F14"), Hex("8E8A84"), Hex("D8D5CF") };

    // Civilisation palettes from Design/Characters/Character_Casting.md.
    static (Color primary, Color secondary, Color civilian) Palette(string civ)
    {
        switch (civ)
        {
            case "C01": return (Hex("9C2F2A"), Hex("4A382B"), Hex("8A6256"));
            case "C02": return (Hex("2C7A72"), Hex("E4DED0"), Hex("6F8A80"));
            case "C03": return (Hex("33569A"), Hex("C8A878"), Hex("66788F"));
            case "C04": return (Hex("66408C"), Hex("DDD8CC"), Hex("756885"));
            case "C05": return (Hex("B57A2E"), Hex("6D5033"), Hex("A78A62"));
            default: return (Hex("6B3A32"), Hex("3A342E"), Hex("4F4638"));
        }
    }

    static string[] Outfit(string key)
    {
        switch (key)
        {
            case "peasant": return new[] { "ShirtLacedRough", "TrousersBeltPatched", "ShoesSideOverlaySoft" };
            case "worker": return new[] { "ShirtLacedLinen", "TrousersRough", "BootsLacedHardBrown" };
            case "smith": return new[] { "ShirtLacedRough", "TrousersLeather", "SmithApron", "BootsBuckled", "GlovesSturdyLeather" };
            case "miner": return new[] { "ShirtLacedRough", "TrousersLeather", "BootsBuckled", "HatLeather" };
            case "merchant": return new[] { "ShirtLeatherOrnated", "TrousersBeltRed", "BootsBuckled", "HatRoundRedRope" };
            case "official": return new[] { "ShirtButtonDownLinen", "TrousersBeltLinen", "SchoesLaceUpCapBrown" };
            case "clerk": return new[] { "ShirtButtonDownWhite", "TrousersBeltBlue", "SchoesLaceUpBlack" };
            case "robePlain": return new[] { "RobeRawRope", "ShoesSideOverlaySturdy" };
            case "robeFine": return new[] { "RobeWhiteBlackBelt", "ShoesSideOverlaySturdy" };
            case "robeMage": return new[] { "RobeMageSashBlue", "ShoesProtected" };
            case "robeGreen": return new[] { "RobeGreenApplicationBelt", "ShoesSideOverlaySoft" };
            case "dress": return new[] { "DressGreyApron", "ShoesSideOverlaySoft" };
            case "dressFine": return new[] { "DressDarkRedLace", "ShoesSideOverlaySturdy" };
            case "ranger": return new[] { "ShirtLacedRough", "TrousersLeather", "BootsBuckled", "GlovesSturdyLeather" };
            case "guard": return new[] { "Gambeson", "TrousersLeather", "BootsArmored", "GlovesSturdyLeather", "HatSteelDark" };
            case "knight": return new[] { "Gambeson", "TrousersLeather", "BootsArmored", "GlovesSturdyLeather", "HatSteelDark" };
            default: return new[] { "ShirtLacedRough", "TrousersBeltPatched", "BootsBuckled", "HatLeather" };
        }
    }

    static Transform world;
    static RuntimeAnimatorController idle;
    static UMAGenerator generator;
    static readonly Dictionary<string, UMATextRecipe> recipes = new Dictionary<string, UMATextRecipe>();
    static readonly List<Vector3> taken = new List<Vector3>();

    /// <summary>Puts the garments into UMA's library and restores material references UMA content ships without.</summary>
    static void Prepare()
    {
        CovenantGarmentIndexBuilder.Build();
        var index = UMAAssetIndexer.Instance;
        index.AddEverything(false);
        foreach (var type in new[] { typeof(SlotDataAsset), typeof(OverlayDataAsset), typeof(UMAWardrobeRecipe) })
            foreach (var guid in AssetDatabase.FindAssets("t:" + type.Name, new[] { "Assets/FantasyGarment" }))
                index.EvilAddAsset(type, AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(guid), type));
        index.ForceSave();

        var materials = AssetDatabase.FindAssets("t:UMAMaterial").Select(g => AssetDatabase.LoadAssetAtPath<UMAMaterial>(AssetDatabase.GUIDToAssetPath(g)))
            .GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
        UMAMaterial Resolve(string name) => materials.TryGetValue(string.IsNullOrEmpty(name) ? "UMA_Diffuse_Normal_Metallic" : name, out var m) ? m : null;
        var folders = new[] { "Assets/UMA/Content", "Assets/FantasyGarment" };
        foreach (var guid in AssetDatabase.FindAssets("t:SlotDataAsset", folders))
        {
            var slot = AssetDatabase.LoadAssetAtPath<SlotDataAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (slot.material != null || slot.meshData == null) continue;
            slot.material = Resolve(slot.materialName);
            EditorUtility.SetDirty(slot);
        }
        foreach (var guid in AssetDatabase.FindAssets("t:OverlayDataAsset", folders))
        {
            var overlay = AssetDatabase.LoadAssetAtPath<OverlayDataAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (overlay.material != null) continue;
            overlay.material = Resolve(overlay.materialName);
            EditorUtility.SetDirty(overlay);
        }
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Covenant/World/Populate")]
    public static void Populate()
    {
        Prepare();

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (var old in scene.GetRootGameObjects().Where(o => o.name == RootName).ToArray()) Object.DestroyImmediate(old);
        world = scene.GetRootGameObjects().First(o => o.name == "Trivium World").transform;
        idle = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/UMA/Content/Example/Animators/Locomotion.controller");
        recipes.Clear();
        taken.Clear();
        Physics.SyncTransforms();

        var root = new GameObject(RootName);
        root.AddComponent<PopulationStreamer>();
        var library = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UMA/Getting Started/UMA_GLIB.prefab"), root.transform);
        generator = library.GetComponentInChildren<UMAGenerator>();

        var random = new Random(4545);
        var named = new GameObject("Story cast").transform;
        named.SetParent(root.transform);
        foreach (var person in Cast) PlaceCast(person, named, random);
        Background(root.transform, random);
        AddSoldiery(root.transform,new Random(8841));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"Covenant population: {Cast.Length} bible entries, {root.GetComponentsInChildren<PopulationMember>().Length} people.");
    }

    static void PlaceCast(Person person, Transform parent, Random random)
    {
        var settlement = world.Find(person.Settlement);
        var landmark = settlement.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith(person.Landmark));
        if (landmark == null) throw new System.InvalidOperationException($"{person.Id}: no landmark '{person.Landmark}' in {person.Settlement}");
        var renderers = landmark.GetComponentsInChildren<Renderer>();
        var bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
        var front = new Vector3(bounds.center.x, landmark.position.y, bounds.center.z);
        float reach = Mathf.Min(Mathf.Max(bounds.extents.x, bounds.extents.z), 14) + 1.5f;

        for (int i = 0; i < person.Bodies; i++)
        {
            var spot = Clear(front, landmark.eulerAngles.y, reach, random);
            var member = person;
            string label = person.Name;
            if (person.Bodies > 1)
            {
                // Group entries get one visibly different body each, one civilisation palette in turn.
                label = $"{person.Name} {i + 1}";
                member.Female = i % 2 == 0;
                member.Height = .4f + (float)random.NextDouble() * .25f;
                member.Weight = .35f + (float)random.NextDouble() * .3f;
                member.Skin = random.Next(Skins.Length);
                member.Hair = random.Next(Hairs.Length);
                member.Style = random.Next(4);
                if (person.Id != "CH036") member.Civ = "C0" + (i + 1);
            }
            var palette = Palette(member.Civ);
            Create(parent, $"{person.Id} {label}", person.Id, member, palette.primary, palette.secondary, spot, Yaw(front, spot));
        }
    }

    static float Yaw(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

    static bool Floor(Vector3 at, float above, out Vector3 ground)
    {
        ground = at;
        if (!Physics.Raycast(new Vector3(at.x, at.y + above, at.z), Vector3.down, out var hit, above + 30)) return false;
        ground = hit.point;
        return hit.point.y > 18.4f && hit.normal.y > .8f;
    }

    static bool Free(Vector3 at) =>
        !Physics.CheckCapsule(at + Vector3.up * .55f, at + Vector3.up * 1.7f, .35f) && taken.All(t => (t - at).sqrMagnitude > 1.4f);

    static Vector3 Clear(Vector3 centre, float yaw, float reach, Random random)
    {
        for (int i = 0; i < 80; i++)
        {
            float angle = yaw + ((float)random.NextDouble() - .5f) * (40 + i * 5);
            float distance = reach + (float)random.NextDouble() * 3 + i * .1f;
            var at = centre + Quaternion.Euler(0, angle, 0) * Vector3.forward * distance;
            if (!Floor(at, 2.5f, out var ground) || !Free(ground)) continue;
            taken.Add(ground);
            return ground;
        }
        throw new System.InvalidOperationException("No clear ground near " + centre);
    }

    static void Background(Transform root, Random random)
    {
        var places = new (string settlement, string civ, int civilians, int citizens, string work)[]
        {
            (Hearthspire, "C01", 14, 8, "smith"), (Forge, "C01", 5, 2, "smith"), (Mine, "C01", 5, 0, "miner"),
            (Council, "C02", 6, 5, "worker"), (Millford, "C02", 5, 1, "worker"), (Levee, "C02", 5, 1, "worker"),
            (Estuary, "C02", 4, 2, "merchant"), (Monastery, "C02", 0, 4, "robeGreen"),
            (WestPort, "C03", 6, 4, "worker"), (EastPort, "C03", 6, 4, "worker"), (Fishing, "C03", 4, 0, "worker"), (EastFishing, "C03", 4, 0, "worker"),
            (Capital, "C04", 8, 8, "guard"), (CourtTown, "C04", 3, 3, "guard"), (Cliffs, "C04", 3, 0, "peasant"),
            (Crossroads, "C05", 8, 6, "merchant"), (Border, "C05", 4, 1, "peasant"), (Sanctuary, "C05", 4, 1, "peasant"),
        };
        var parent = new GameObject("Background population").transform;
        parent.SetParent(root);
        foreach (var place in places)
        {
            var group = Group(parent, place.settlement);
            var centre = Centre(world.Find(place.settlement));
            var palette = Palette(place.civ);
            for (int i = 0; i < place.civilians + place.citizens; i++)
            {
                bool citizen = i >= place.civilians;
                var person = Stranger(random, place.civ);
                person.Settlement = place.settlement;
                person.Outfit = citizen ? (i % 2 == 0 ? place.work : person.Female ? "dressFine" : "official")
                    : i % 3 == 0 ? place.work : person.Female && i % 2 == 0 ? "dress" : "peasant";
                var primary = citizen ? palette.primary : palette.civilian;
                Scatter(group, citizen ? "Citizen" : "Civilian", person, primary, citizen ? palette.secondary : primary * .7f + Color.black * .3f, centre, 5, 45, random);
            }
        }
        foreach (var (settlement, count) in new[] { (Ruins, 8), (Cliffs, 4), (Mine, 3), (Sanctuary, 3) })
        {
            var group = Group(parent, "Bandits near " + settlement);
            var centre = Centre(world.Find(settlement));
            for (int i = 0; i < count; i++)
            {
                var person = Stranger(random, "C06");
                person.Outfit = "bandit";
                person.Settlement = settlement;
                var palette = Palette("C06");
                Scatter(group, "Bandit", person, palette.primary, palette.secondary, centre, 45, 90, random);
            }
        }
    }

    // Additive upgrade: preserve every existing story/background body and its stable ID.
    [MenuItem("Covenant/World/Add Controlled Settlement Soldiery")]
    public static void AddControlledSettlementSoldiery()
    {
        if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var root=scene.GetRootGameObjects().Single(o=>o.name==RootName);
        world=scene.GetRootGameObjects().Single(o=>o.name=="Trivium World").transform;
        generator=root.GetComponentInChildren<UMAGenerator>(true);
        if(generator==null)throw new System.InvalidOperationException("Missing UMA generator.");
        idle=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/UMA/Content/Example/Animators/Locomotion.controller");
        Prepare();recipes.Clear();taken.Clear();
        taken.AddRange(root.GetComponentsInChildren<PopulationMember>(true).Select(m=>m.transform.position));
        Physics.SyncTransforms();
        AddSoldiery(root.transform,new Random(8841));
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new System.InvalidOperationException("Could not save additive population upgrade.");
    }

    // Batch entry point: add missing personnel first, then validate the resulting authored scene.
    public static void FinalizeWorldPopulation()
    {
        AddControlledSettlementSoldiery();
        CovenantPopulationRoleVerification.Verify();
        Debug.Log("COVENANT_WORLD_POPULATION_FINALIZED");
    }

    static void AddSoldiery(Transform root,Random random)
    {
        var catalog=new PopulationSheetCatalog();
        var parent=root.Find("Background population");
        if(parent==null)throw new System.InvalidOperationException("Background population missing.");
        var added=new List<GameObject>();
        try
        {
            foreach(var path in new[]{Hearthspire,Capital,CourtTown})
            {
                var service=PopulationMilitaryPolicy.ServiceRole(path);
                var existing=root.GetComponentsInChildren<PopulationMember>(true).Where(m=>m.Id!="CH001")
                    .Select(catalog.Resolve).Where(x=>x.Settlement==path&&x.InitialOccupation!=PopulationOccupation.Bandit).ToArray();
                int serving=existing.Count(x=>PopulationMilitaryPolicy.IsService(x.InitialOccupation));
                int civilians=existing.Length-serving;
                int needed=PopulationMilitaryPolicy.AdditionalPersonnel(civilians,serving);
                var group=parent.Find(path.Replace('/',' '));
                if(group==null)throw new System.InvalidOperationException("Missing population group: "+path);
                var locality=world.Find(path);
                if(locality==null)throw new System.InvalidOperationException("Missing settlement: "+path);
                var centre=Centre(locality);
                string civ=path.Substring(0,3);
                var palette=Palette(civ);
                for(int i=0;i<needed;i++)
                {
                    var person=Stranger(random,civ);
                    person.Settlement=path;person.Outfit="guard";
                    int before=group.childCount;
                    // Widen search only when required; never overlap existing people.
                    for(int radius=45;radius<=85&&group.childCount==before;radius+=10)
                        Scatter(group,service==PopulationOccupation.CityWatch?"Watch":"Soldier",person,palette.primary,palette.secondary,centre,5,radius,random);
                    if(group.childCount==before)throw new System.InvalidOperationException("Cannot place requested personnel in "+path);
                    var body=group.GetChild(before).gameObject;
                    added.Add(body);
                    // Preserve all existing stable IDs, even if the author removed a body in the middle of a group.
                    string prefix=service==PopulationOccupation.CityWatch?"Watch ":"Soldier ";
                    int serial=before+1;
                    while(group.Cast<Transform>().Any(t=>t.gameObject!=body&&t.name==prefix+serial))serial++;
                    body.name=prefix+serial;
                    body.GetComponent<PopulationMember>().DisplayName=body.name;
                    if(catalog.Resolve(body.GetComponent<PopulationMember>()).InitialOccupation!=service)
                        throw new System.InvalidOperationException("Generated personnel has incorrect duty: "+body.name);
                }
                Debug.Log($"Covenant soldiery: {path}: {serving+needed} serving / {civilians} civilians ({needed} added).");
            }
        }
        catch
        {
            foreach(var body in added)Object.DestroyImmediate(body);
            throw;
        }
    }

    static Transform Group(Transform parent, string path)
    {
        var group = new GameObject(path.Replace('/', ' ')).transform;
        group.SetParent(parent);
        return group;
    }

    static Vector3 Centre(Transform settlement)
    {
        var buildings = settlement.Cast<Transform>().ToArray();
        var sum = buildings.Aggregate(Vector3.zero, (total, t) => total + t.position);
        return sum / buildings.Length;
    }

    static Person Stranger(Random random, string civ) => new Person
    {
        Civ = civ,
        Female = random.Next(2) == 0,
        Height = .35f + (float)random.NextDouble() * .32f,
        Weight = .3f + (float)random.NextDouble() * .42f,
        Muscle = .3f + (float)random.NextDouble() * .4f,
        Skin = random.Next(Skins.Length),
        Hair = random.Next(Hairs.Length),
        Style = random.Next(4)
    };

    static void Scatter(Transform parent, string label, Person person, Color primary, Color secondary, Vector3 centre, float inner, float outer, Random random)
    {
        for (int i = 0; i < 200; i++)
        {
            var at = centre + Quaternion.Euler(0, random.Next(360), 0) * Vector3.forward * Mathf.Lerp(inner, outer, (float)random.NextDouble());
            float terrain = Terrain.activeTerrains.Where(t => at.x >= t.transform.position.x && at.x < t.transform.position.x + 512 && at.z >= t.transform.position.z && at.z < t.transform.position.z + 512)
                .Select(t => t.SampleHeight(at)).DefaultIfEmpty(-1).First();
            if (terrain < 18.6f) continue;
            at.y = terrain;
            if (!Floor(at, 1.8f, out var ground) || !Free(ground)) continue;
            taken.Add(ground);
            Create(parent, $"{label} {parent.childCount + 1}", "", person, primary, secondary, ground, random.Next(360));
            return;
        }
    }

    static void Create(Transform parent, string name, string id, Person person, Color primary, Color secondary, Vector3 position, float yaw)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent);
        obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var avatar = obj.AddComponent<DynamicCharacterAvatar>();
        avatar.umaGenerator = generator;
        avatar.editorTimeGeneration = false;
        avatar.previewModel = person.Female ? DynamicCharacterAvatar.PreviewModel.Female : DynamicCharacterAvatar.PreviewModel.Male;
        avatar.previewColor = primary;
        avatar.activeRace.name = person.Female ? "HumanFemale" : "HumanMale";
        avatar.raceAnimationControllers.defaultAnimationController = idle;

        ApplyIndexedOutfit(avatar, person.Outfit);
        if (person.Style > 0 && !Outfit(person.Outfit).Any(g => g.StartsWith("Helmet")))
            Wear(avatar, Recipe((person.Female ? "FemaleHair" : "MaleHair") + person.Style, "Assets/UMA/Content/Example"));

        var dna = new UMAPredefinedDNA();
        dna.AddDNA("height", person.Height);
        dna.AddDNA("upperWeight", person.Weight);
        dna.AddDNA("lowerWeight", person.Weight);
        dna.AddDNA("belly", Mathf.Clamp01(.5f + (person.Weight - .5f) * 1.4f));
        dna.AddDNA("upperMuscle", person.Muscle);
        dna.AddDNA("lowerMuscle", person.Muscle);
        avatar.predefinedDNA = dna;
        avatar.keepPredefinedDNA = true;
        avatar.SetColorValue("Skin", Skins[person.Skin]);
        avatar.SetColorValue("Hair", Hairs[person.Hair]);

        var member = obj.AddComponent<PopulationMember>();
        member.Id = id;
        member.DisplayName = name;
        member.Primary = primary;
        member.Secondary = secondary;
        member.OutfitKey = person.Outfit; // employment comes from PopulationCharacterSheets, not garments
        member.SettlementPath = person.Settlement;
        member.Landmark = person.Landmark;
    }

    static string[] IndexedOutfit(DynamicCharacterAvatar avatar, string outfit)
    {
        var index = Covenant.Wardrobe.GarmentIndex.Load();
        if (index == null) throw new System.InvalidOperationException("Build garment index first.");
        var race = avatar.activeRace.name;
        var suffix = race == "HumanFemale" ? "F" : race == "HumanMale" ? "M" :
            throw new System.InvalidOperationException("Unsupported avatar race: " + race);
        return Outfit(outfit).Select(name =>
        {
            var expected = name + suffix + "_Recipe";
            var matches = index.Garments.Where(g => g.Name == expected &&
                g.Recipe != null && g.CompatibleRaces.Contains(race)).ToArray();
            if (matches.Length != 1)
                throw new System.InvalidOperationException("Expected one compatible indexed garment: " + expected);
            return matches[0].Id;
        }).ToArray();
    }

    static void ApplyIndexedOutfit(DynamicCharacterAvatar avatar, string outfit)
    {
        var ids = IndexedOutfit(avatar, outfit);
        Covenant.Wardrobe.GarmentIndex.Load().ApplyPreload(avatar, ids);
        var binding = avatar.GetComponent<Covenant.Wardrobe.GarmentBinding>();
        if (binding == null) binding = avatar.gameObject.AddComponent<Covenant.Wardrobe.GarmentBinding>();
        binding.GarmentIds = ids;
    }

    [MenuItem("Covenant/Wardrobe/Migrate Existing Population")]
    public static void MigrateExistingPopulation()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        CovenantGarmentIndexBuilder.Build();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var people = scene.GetRootGameObjects().SelectMany(root =>
            root.GetComponentsInChildren<PopulationMember>(true)).ToArray();
        if (people.Length == 0) throw new System.InvalidOperationException("No population found.");
        var index = Covenant.Wardrobe.GarmentIndex.Load();
        // Preflight every character before changing any scene object.
        var plan = people.Select(member =>
        {
            var avatar = member.GetComponent<DynamicCharacterAvatar>();
            if (avatar == null) throw new System.InvalidOperationException("Missing avatar: " + member.name);
            return new { avatar, ids = IndexedOutfit(avatar, member.OutfitKey) };
        }).ToArray();
        foreach (var entry in plan)
        {
            var avatar = entry.avatar;
            // Preserve hair and other non-garment recipes. Remove indexed garments by recipe reference.
            var serialized = new SerializedObject(avatar);
            var recipesProperty = serialized.FindProperty("preloadWardrobeRecipes.recipes");
            if (recipesProperty == null || !recipesProperty.isArray)
                throw new System.InvalidOperationException("UMA preload serialization changed.");
            var indexedRecipes = new HashSet<UnityEngine.Object>(index.Garments.Select(g => (UnityEngine.Object)g.Recipe));
            for (int i = recipesProperty.arraySize - 1; i >= 0; i--)
            {
                var element = recipesProperty.GetArrayElementAtIndex(i);
                var cursor = element.Copy();
                var end = element.GetEndProperty();
                bool remove = false;
                while (cursor.Next(true) && !SerializedProperty.EqualContents(cursor, end))
                {
                    if (cursor.propertyType == SerializedPropertyType.ObjectReference &&
                        indexedRecipes.Contains(cursor.objectReferenceValue)) { remove = true; break; }
                }
                if (remove) recipesProperty.DeleteArrayElementAtIndex(i);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            index.ApplyPreload(avatar, entry.ids);
            var binding = avatar.GetComponent<Covenant.Wardrobe.GarmentBinding>();
            if (binding == null) binding = avatar.gameObject.AddComponent<Covenant.Wardrobe.GarmentBinding>();
            binding.GarmentIds = entry.ids;
            EditorUtility.SetDirty(binding);
            EditorUtility.SetDirty(avatar);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new System.InvalidOperationException("Could not save wardrobe migration.");
        Debug.Log("Migrated wardrobe for " + plan.Length + " population members.");
    }

    static void Wear(DynamicCharacterAvatar avatar, UMATextRecipe recipe)
    {
        if (recipe != null) avatar.preloadWardrobeRecipes.recipes.Add(new DynamicCharacterAvatar.WardrobeRecipeListItem(recipe));
    }

    static UMATextRecipe Recipe(string name, string folder)
    {
        if (recipes.TryGetValue(name, out var cached)) return cached;
        var path = AssetDatabase.FindAssets(name, new[] { folder }).Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == name);
        var recipe = path == null ? null : AssetDatabase.LoadAssetAtPath<UMATextRecipe>(path);
        if (recipe == null) Debug.LogWarning("Covenant population: no wardrobe recipe " + name);
        return recipes[name] = recipe;
    }

    // ---- Preview ----

    /// <summary>Renders the cast line-up and a few settlements to Logs/Characters without saving. Needs a graphics device.</summary>
    public static void Capture()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = scene.GetRootGameObjects().First(o => o.name == RootName).transform;
        world = scene.GetRootGameObjects().First(o => o.name == "Trivium World").transform;
        var people = root.GetComponentsInChildren<PopulationMember>();
        Directory.CreateDirectory("Logs/Characters");
        var camera = new GameObject("Preview camera").AddComponent<Camera>();
        camera.farClipPlane = 3000;
        var target = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 };
        var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        camera.targetTexture = target;

        void Shot(string name, Vector3 from, Vector3 at, float fov)
        {
            camera.fieldOfView = fov;
            camera.transform.position = from;
            camera.transform.LookAt(at);
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            File.WriteAllBytes("Logs/Characters/" + name + ".jpg", image.EncodeToJPG(90));
        }

        var street = people.Where(p => (p.transform.position - world.Find(Hearthspire + "/Market arch").position).magnitude < 40).ToArray();
        foreach (var member in street) Generate(member);
        var arch = world.Find(Hearthspire + "/Market arch").position;
        Shot("hearthspire", arch + new Vector3(0, 3.5f, -34), arch + new Vector3(0, 1, -8), 55);

        // The line-up stands far above the world so that nothing is behind it.
        var cast = people.Where(p => p.Id != "").GroupBy(p => p.Id).Select(g => g.First()).OrderBy(p => p.Id).ToArray();
        for (int i = 0; i < cast.Length; i++)
        {
            cast[i].transform.SetPositionAndRotation(new Vector3(i % 15 * 1.15f, 600 - i / 15 * 2.5f, 0), Quaternion.Euler(0, 180, 0));
            Generate(cast[i]);
        }
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.45f, .48f, .52f);
        RenderSettings.fog = false;
        var middle = new Vector3(14 * 1.15f / 2, 598.4f, 0);
        Shot("cast", middle + new Vector3(0, 0, -19), middle, 29);
    }

    /// <summary>Checks every placed character can be generated without saving the scene.</summary>
    public static void ValidatePopulation()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = scene.GetRootGameObjects().First(o => o.name == RootName);
        var people = root.GetComponentsInChildren<PopulationMember>();
        var failed = new List<string>();
        foreach (var member in people)
        {
            if (!Generate(member)) failed.Add(member.name);
            Object.DestroyImmediate(member.gameObject);
        }
        if (failed.Count > 0)
            throw new System.InvalidOperationException($"Covenant population: {failed.Count} of {people.Length} failed: {string.Join(", ", failed)}");
        Debug.Log($"Covenant population: validated {people.Length} people.");
    }

    static bool Generate(PopulationMember member)
    {
        var avatar = member.GetComponent<DynamicCharacterAvatar>();
        member.Hook();
        avatar.context = UMAContextBase.Instance;
        avatar.activeRace.SetRaceData();
        avatar.LoadDefaultWardrobe();
        try { avatar.GenerateNow(); }
        catch (System.Exception e)
        {
            Debug.LogError($"Covenant population: failed {member.name} [{string.Join(",", avatar.WardrobeRecipes.Values.Select(r => r.name))}] {e.Message}");
            return false;
        }
        var clip = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/UMA/Content/Example/Animators/Locomotion.controller")
            .animationClips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("idle"));
        if (clip != null) clip.SampleAnimation(member.gameObject, 0);
        return true;
    }
}
