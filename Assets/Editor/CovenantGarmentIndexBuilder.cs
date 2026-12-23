using System;
using System.IO;
using System.Linq;
using Covenant.Wardrobe;
using UMA.CharacterSystem;
using UnityEditor;
using UnityEngine;

public static class CovenantGarmentIndexBuilder
{
    const string Source = "Assets/FantasyGarment";
    const string Destination = "Assets/Resources/Covenant/GarmentIndex.asset";

    [MenuItem("Covenant/Wardrobe/Build Garment Index")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(Source))
            throw new InvalidOperationException("Import Fantasy Garment before building the index.");
        var entries = AssetDatabase.FindAssets("t:UMAWardrobeRecipe", new[] { Source })
            .Distinct().OrderBy(g => g, StringComparer.Ordinal).Select(g =>
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var recipe = AssetDatabase.LoadAssetAtPath<UMAWardrobeRecipe>(path);
                if (recipe == null) throw new InvalidOperationException("Invalid recipe: " + path);
                return new GarmentIndex.Garment
                {
                    Id = g, Name = recipe.name, AssetPath = path, Recipe = recipe,
                    EquipmentSlot = recipe.wardrobeSlot,
                    CompatibleRaces = recipe.compatibleRaces.ToArray()
                };
            }).ToArray();
        if (entries.Length == 0) throw new InvalidOperationException("No wardrobe recipes found.");
        Directory.CreateDirectory(Path.GetDirectoryName(Destination));
        AssetDatabase.Refresh();
        var index = AssetDatabase.LoadAssetAtPath<GarmentIndex>(Destination);
        if (index == null)
        {
            index = ScriptableObject.CreateInstance<GarmentIndex>();
            AssetDatabase.CreateAsset(index, Destination);
        }
        index.Garments = entries;
        EditorUtility.SetDirty(index);
        AssetDatabase.SaveAssets();
        Debug.Log("Covenant garment index: " + entries.Length + " recipes indexed.");
    }
}
